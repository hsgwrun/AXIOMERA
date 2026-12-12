using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using Axiomera.Desktop.Security;
using Axiomera.Desktop.Presentation;
using Chitose.Core;
using Axiomera.Runtime;
using Axiomera.Runtime.Events;
using Axiomera.Runtime.Emotion;
using Axiomera.Runtime.Memory;
using Axiomera.Runtime.Proactive;
using Axiomera.Runtime.Tools;

namespace Axiomera.Desktop;

public partial class ConversationWindow : Window
{
    private const string DefaultEndpoint = "http://127.0.0.1:1234/v1";
    private readonly PermissionService _permissionService = new();
    private readonly JsonLinesAuditSink _auditSink = new(GetAuditPath());
    private readonly EmergencyStopController _emergencyStop = new();
    private readonly InMemoryEventBus _eventBus = new();
    private readonly JsonlMemoryStore _memoryStore = new(GetMemoryPath());
    private readonly MemoryApprovalService _memoryApprovalService;
    private readonly ProactiveProposalService _proactiveProposalService;
    private readonly ToolExecutor _toolExecutor;
    private readonly EmotionBackgroundService _emotionService;
    private SelectedFolderReader? _selectedFolderReader;
    private FileAccessWindow? _fileAccessWindow;
    private readonly HttpClient _httpClient = new(LocalModelClient.CreateHttpMessageHandler())
    {
        Timeout = TimeSpan.FromMinutes(3)
    };
    private LocalModelClient? _modelClient;
    private CancellationTokenSource? _activeRequest;
    private AppSettings _settings = new();
    private readonly AtomicSettingsStore _settingsStore = new(GetSettingsPath());
    private readonly ICharacterRenderer _characterRenderer = new PlaceholderCharacterRenderer();
    private ModelDiagnostic _lastDiagnostic = new(ModelDiagnosticKind.None, "診断はまだ実行されていません。");
    private Uri? _lastValidatedEndpoint;
    private bool _endpointChangedSinceConnection;
    private bool _shutdownInProgress;
    private bool _allowCloseAfterShutdown;

    public ObservableCollection<ChatMessage> Messages { get; } = new();

    public ConversationWindow()
    {
        InitializeComponent();
        DataContext = this;
        _memoryApprovalService = new MemoryApprovalService(_memoryStore);
        _proactiveProposalService = new ProactiveProposalService(_eventBus);
        _toolExecutor = new ToolExecutor(
            Array.Empty<ITool>(),
            _permissionService,
            new DenyConfirmationGate(),
            _emergencyStop,
            _auditSink,
            _eventBus);
        _emotionService = EmotionServiceFactory.Create(
            _eventBus,
            GetMoodPath(),
            new DisabledEnvironmentPermissions(),
            new Dictionary<string, Func<CancellationToken, Task<string?>>>(StringComparer.OrdinalIgnoreCase),
            EmotionOptions.Default);
        Loaded += ConversationWindow_Loaded;
        Closing += ConversationWindow_Closing;
        UpdateCharacterPresentation(CharacterPresentationState.Idle);
    }

    private async void FileAccessButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "読み取りを許可するフォルダを選択",
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var folderPath = dialog.FolderName;
        var confirmation = MessageBox.Show(
            this,
            $"次のフォルダ内にある対応テキストファイルを、AXIOMERAで読み取れるようにします。\n\n{folderPath}\n\n書き込みや削除はできません。許可しますか？",
            "フォルダ読み取り権限の確認",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning);

        if (confirmation != MessageBoxResult.OK)
        {
            return;
        }

        try
        {
            _fileAccessWindow?.Close();
            _fileAccessWindow = null;

            var reader = SelectedFolderReader.Grant(_permissionService, folderPath);
            _selectedFolderReader = reader;
            var correlationId = Guid.NewGuid();

            await WriteAuditAsync(
                AuditEventKind.PermissionGranted,
                PermissionKind.SelectedFolderRead,
                "granted",
                correlationId);

            var window = new FileAccessWindow(reader, _auditSink, correlationId)
            {
                Owner = this
            };
            window.AccessRevoked += (_, _) =>
            {
                if (ReferenceEquals(_selectedFolderReader, reader))
                {
                    _selectedFolderReader = null;
                    FilePermissionStatusTextBlock.Text = "未許可";
                }
            };

            _fileAccessWindow = window;
            FilePermissionStatusTextBlock.Text = "読み取り許可";
            window.Show();
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _selectedFolderReader = null;
            FilePermissionStatusTextBlock.Text = "未許可";
            MessageBox.Show(
                this,
                $"フォルダを許可できませんでした。\n{exception.Message}",
                "フォルダを開けません",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async Task WriteAuditAsync(
        AuditEventKind eventKind,
        PermissionKind? permission,
        string result,
        Guid correlationId)
    {
        var record = new AuditRecord(
            DateTimeOffset.UtcNow,
            eventKind,
            permission,
            result,
            correlationId);

        try
        {
            await _auditSink.WriteAsync(record, CancellationToken.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            FilePermissionStatusTextBlock.Text = "監査ログ書込エラー";
        }
    }

    private static string GetMemoryPath()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AXIOMERA",
            "Chitose");
        return Path.Combine(directory, "memories.jsonl");
    }

    private static string GetAuditPath()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AXIOMERA");
        return Path.Combine(directory, "audit.jsonl");
    }

    private static string GetMoodPath()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AXIOMERA",
            "Chitose");
        return Path.Combine(directory, "mood.json");
    }

    private sealed class DisabledEnvironmentPermissions : IEnvironmentPermissionGate
    {
        public bool IsEnabled(string sourceId) => false;
    }

    private async void ConversationWindow_Loaded(object sender, RoutedEventArgs e)
    {
        await RestoreSettingsAsync();
        try
        {
            await _emotionService.StartAsync(_emergencyStop.Token);
            ConnectionStatusTextBlock.Text += " · 感情サービス稼働";
        }
        catch (OperationCanceledException) when (_emergencyStop.IsStopped)
        {
            ConnectionStatusTextBlock.Text += " · 感情サービス停止";
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException)
        {
            ConnectionStatusTextBlock.Text += " · 感情サービス初期化失敗";
            await WriteAuditAsync(
                AuditEventKind.OperationFailed,
                permission: null,
                result: "emotion-service-start-failed",
                Guid.NewGuid());
        }
    }

    private async void ConversationWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowCloseAfterShutdown)
            return;

        e.Cancel = true;
        if (_shutdownInProgress)
            return;

        _shutdownInProgress = true;
        UpdateCharacterPresentation(CharacterPresentationState.Paused);
        IsEnabled = false;

        try
        {
            // Flush the latest UI values before Emergency Stop cancels background operations.
            await SaveSettingsAsync(CancellationToken.None);
            _emergencyStop.Stop();
            _activeRequest?.Cancel();
            _permissionService.RevokeAll();
            _selectedFolderReader?.Revoke();
            _fileAccessWindow?.Close();

            await _emotionService.DisposeAsync();
        }
        catch (Exception exception) when (
            exception is OperationCanceledException or ObjectDisposedException or IOException)
        {
            // Shutdown must still proceed; failures are reflected in the audit trail below.
        }
        finally
        {
            _allowCloseAfterShutdown = true;
            Close();
        }
    }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_emergencyStop.IsStopped)
        {
            ConnectionStatusTextBlock.Text = "全処理停止中です。再開してから接続してください";
            return;
        }

        ConnectButton.IsEnabled = false;
        ConnectionStatusTextBlock.Text = "ローカルAIに接続中...";
        ConnectionStatusTextBlock.Foreground = System.Windows.Media.Brushes.LightSkyBlue;

        try
        {
            var endpoint = LocalEndpointParser.Parse(EndpointTextBox.Text);
            var client = new LocalModelClient(_httpClient, endpoint);
            using var connectCancellation = CancellationTokenSource.CreateLinkedTokenSource(_emergencyStop.Token);
            var models = await client.ListModelsAsync(connectCancellation.Token);
            var preferredModel = ModelComboBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(preferredModel))
                preferredModel = _settings.Model;

            var editableModels = models.ToList();
            if (!string.IsNullOrWhiteSpace(preferredModel) &&
                !editableModels.Contains(preferredModel, StringComparer.Ordinal))
                editableModels.Insert(0, preferredModel);

            ModelComboBox.ItemsSource = editableModels;
            ModelComboBox.IsEnabled = true;
            ModelComboBox.Text = !string.IsNullOrWhiteSpace(preferredModel)
                ? preferredModel
                : models.FirstOrDefault() ?? string.Empty;

            _modelClient = client;
            _lastValidatedEndpoint = endpoint;
            _endpointChangedSinceConnection = false;
            _lastDiagnostic = models.Count == 0
                ? new ModelDiagnostic(ModelDiagnosticKind.EmptyModelList, "接続成功。ただしモデル一覧は空です。モデルIDを手入力できます。")
                : new ModelDiagnostic(ModelDiagnosticKind.None, $"接続成功：{models.Count}件のモデルを検出しました。");
            UpdateDiagnosticDisplay();
            ConnectionStatusTextBlock.Text = models.Count == 0
                ? "接続済み · モデルIDを手入力してください"
                : $"接続済み · {models.Count}モデル";
            ConnectionStatusTextBlock.Foreground = System.Windows.Media.Brushes.LightGreen;
            await SaveSettingsAsync();
        }
        catch (OperationCanceledException) when (_emergencyStop.IsStopped)
        {
            _modelClient = null;
            ModelComboBox.IsEnabled = false;
            ConnectionStatusTextBlock.Text = "全処理停止中";
        }
        catch (HttpRequestException exception) when (exception.Message == "The selected local model was not found.")
        {
            InvalidateModelConnection();
            _lastDiagnostic = ModelDiagnostics.Classify(exception, modelWasNotFound: true);
            UpdateDiagnosticDisplay();
            ConnectionStatusTextBlock.Text = "選択したモデルIDが見つかりません";
            ConnectionStatusTextBlock.Foreground = System.Windows.Media.Brushes.Salmon;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or TaskCanceledException or InvalidDataException or UriFormatException or IOException)
        {
            InvalidateModelConnection();
            _lastDiagnostic = ModelDiagnostics.Classify(exception, callerCancelled: _emergencyStop.IsStopped);
            UpdateDiagnosticDisplay();
            ConnectionStatusTextBlock.Text = "接続テストに失敗しました";
            ConnectionStatusTextBlock.Foreground = System.Windows.Media.Brushes.Salmon;
        }
        finally
        {
            ConnectButton.IsEnabled = !_emergencyStop.IsStopped;
            ResumeButton.IsEnabled = _emergencyStop.IsStopped;
        }
    }

    private void EndpointTextBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (_lastValidatedEndpoint is null)
            return;

        string normalized;
        try
        {
            normalized = LocalEndpointParser.Parse(EndpointTextBox.Text).AbsoluteUri;
        }
        catch (UriFormatException)
        {
            normalized = string.Empty;
        }

        if (!string.Equals(normalized, _lastValidatedEndpoint.AbsoluteUri, StringComparison.Ordinal))
        {
            _modelClient = null;
            _lastValidatedEndpoint = null;
            _endpointChangedSinceConnection = true;
            ModelComboBox.IsEnabled = false;
            SendButton.IsEnabled = false;
            ConnectionStatusTextBlock.Text = "接続先が変更されました。再接続してください";
        }
    }

    private void InvalidateModelConnection()
    {
        _modelClient = null;
        _lastValidatedEndpoint = null;
        _endpointChangedSinceConnection = true;
        ModelComboBox.IsEnabled = false;
        SendButton.IsEnabled = false;
    }
    private async void RefreshModelsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_emergencyStop.IsStopped)
        {
            ConnectionStatusTextBlock.Text = "全処理停止中です。再開してから更新してください";
            return;
        }

        RefreshModelsButton.IsEnabled = false;
        try
        {
            var client = _modelClient;
            if (client is null)
            {
                ConnectButton_Click(this, new RoutedEventArgs());
                return;
            }

            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_emergencyStop.Token);
            var models = await client.ListModelsAsync(cancellation.Token);
            var selected = ModelComboBox.Text?.Trim();
            var items = models.ToList();
            if (!string.IsNullOrWhiteSpace(selected) && !items.Contains(selected, StringComparer.Ordinal))
                items.Insert(0, selected);

            ModelComboBox.ItemsSource = items;
            ModelComboBox.Text = selected ?? items.FirstOrDefault() ?? string.Empty;
            _lastDiagnostic = models.Count == 0
                ? new ModelDiagnostic(ModelDiagnosticKind.EmptyModelList, "モデル一覧は空です。モデルIDを手入力できます。")
                : new ModelDiagnostic(ModelDiagnosticKind.None, $"モデル一覧を更新しました：{models.Count}件。");
            UpdateDiagnosticDisplay();
            await SaveSettingsAsync();
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidDataException or IOException)
        {
            _lastDiagnostic = ModelDiagnostics.Classify(exception, callerCancelled: _emergencyStop.IsStopped);
            UpdateDiagnosticDisplay();
            ConnectionStatusTextBlock.Text = "モデル一覧を更新できませんでした";
        }
        finally
        {
            RefreshModelsButton.IsEnabled = !_emergencyStop.IsStopped;
        }
    }

    private async void SendButton_Click(object sender, RoutedEventArgs e)
    {
        await SendMessageAsync();
    }

    private async void MessageInputTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            await SendMessageAsync();
        }
    }

    private void ScrollMessagesToEndAfterLayout()
    {
        if (_shutdownInProgress || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
            return;

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (_shutdownInProgress || !IsLoaded || !MessagesScrollViewer.IsLoaded)
                return;

            MessagesScrollViewer.ScrollToEnd();
        }));
    }

    private async Task SendMessageAsync()
    {
        var prompt = MessageInputTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(prompt))
            return;

        if (_modelClient is null || _endpointChangedSinceConnection || string.IsNullOrWhiteSpace(ModelComboBox.Text))
        {
            ConnectionStatusTextBlock.Text = "先にローカルAIへ接続してください";
            return;
        }

        if (_emergencyStop.IsStopped)
        {
            ConnectionStatusTextBlock.Text = "全処理停止中です。再開してから送信してください";
            return;
        }

        var client = _modelClient;
        var modelId = ModelComboBox.Text.Trim();
        Messages.Add(new ChatMessage("あなた", "user", prompt));
        MessageInputTextBox.Clear();
        ScrollMessagesToEndAfterLayout();

        using var cancellation = new CancellationTokenSource();
        _activeRequest = cancellation;
        SendButton.IsEnabled = false;
        ConnectButton.IsEnabled = false;
        RefreshModelsButton.IsEnabled = false;
        StopButton.IsEnabled = true;
        ResumeButton.IsEnabled = false;
        ConnectionStatusTextBlock.Text = "応答を生成中...";
        UpdateCharacterPresentation(CharacterPresentationState.Thinking, "考え中...");

        try
        {
            var conversation = Messages
                .Select(message => new ConversationMessage(message.Role, message.Content))
                .ToArray();
            var runtime = new AgentRuntime(
                new ChitoseAgent(
                    new LocalModelProviderAdapter(client, () => modelId),
                    _memoryStore,
                    PersonaProfile.Default),
                _eventBus);
            using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                cancellation.Token,
                _emergencyStop.Token);
            var reply = await runtime.ReplyAsync(conversation, linkedCancellation.Token);
            Messages.Add(new ChatMessage("千歳冬音", "assistant", reply));
            UpdateCharacterPresentation(CharacterPresentationState.Speaking, reply.Length > 80 ? reply[..80] : reply);
            ConnectionStatusTextBlock.Text = "接続済み";
            _lastDiagnostic = new ModelDiagnostic(ModelDiagnosticKind.None, "モデル応答に成功しました。");
        }
        catch (HttpRequestException exception) when (
            (exception.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.BadRequest) &&
            exception.Message == "The selected local model was not found.")
        {
            _lastDiagnostic = ModelDiagnostics.Classify(exception, modelWasNotFound: true);
            Messages.Add(new ChatMessage("千歳冬音", "assistant", "選択したモデルIDがサーバーにありません。IDを確認してください。"));
            UpdateCharacterPresentation(CharacterPresentationState.Error, "モデルが見つかりません");
            ConnectionStatusTextBlock.Text = "モデルが見つかりません";
        }
        catch (OperationCanceledException)
        {
            Messages.Add(new ChatMessage("千歳冬音", "assistant", "応答を停止しました。"));
            UpdateCharacterPresentation(CharacterPresentationState.Paused, "応答を停止しました");
            ConnectionStatusTextBlock.Text = "応答を停止しました";
            _lastDiagnostic = ModelDiagnostics.Classify(new OperationCanceledException(), callerCancelled: true);
        }
        catch (Exception exception) when (
            exception is HttpRequestException or TaskCanceledException or InvalidDataException or IOException or UnauthorizedAccessException or InvalidOperationException or JsonException)
        {
            _lastDiagnostic = ModelDiagnostics.Classify(exception);
            Messages.Add(new ChatMessage("千歳冬音", "assistant", "ローカルAIの応答に失敗しました。診断レポートを確認してください。"));
            UpdateCharacterPresentation(CharacterPresentationState.Error, "応答エラー");
            ConnectionStatusTextBlock.Text = "ローカルAIの応答に失敗しました";
        }
        catch (Exception)
        {
            _lastDiagnostic = new ModelDiagnostic(ModelDiagnosticKind.Unknown, "予期しない応答処理エラーが発生しました。詳細は診断レポートを確認してください。");
            Messages.Add(new ChatMessage("千歳冬音", "assistant", "応答処理中に予期しないエラーが発生しました。アプリは継続して使用できます。"));
            UpdateCharacterPresentation(CharacterPresentationState.Error, "応答処理エラー");
            ConnectionStatusTextBlock.Text = "応答処理で予期しないエラーが発生しました";
        }
        finally
        {
            _activeRequest = null;
            if (_emergencyStop.IsStopped)
                UpdateCharacterPresentation(CharacterPresentationState.Paused, "全処理停止中");
            else if (_lastDiagnostic.Kind != ModelDiagnosticKind.ModelNotFound &&
                     _lastDiagnostic.Kind != ModelDiagnosticKind.Unknown)
                UpdateCharacterPresentation(CharacterPresentationState.Idle);
            UpdateDiagnosticDisplay();
            SendButton.IsEnabled = !_emergencyStop.IsStopped && _modelClient is not null && !_endpointChangedSinceConnection;
            ConnectButton.IsEnabled = !_emergencyStop.IsStopped;
            RefreshModelsButton.IsEnabled = !_emergencyStop.IsStopped;
            StopButton.IsEnabled = !_emergencyStop.IsStopped;
            ResumeButton.IsEnabled = _emergencyStop.IsStopped;
            ScrollMessagesToEndAfterLayout();
            await SaveSettingsAsync();
        }
    }

    private async void StopButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
        await SaveSettingsAsync();
            _emergencyStop.Stop();
            await _emotionService.PauseAsync();
            UpdateCharacterPresentation(CharacterPresentationState.Paused, "全処理停止中");
            _activeRequest?.Cancel();
            SendButton.IsEnabled = false;
            ConnectButton.IsEnabled = false;
            StopButton.IsEnabled = false;
            ResumeButton.IsEnabled = false;
            ConnectionStatusTextBlock.Text = "全処理停止中";
            ConnectionStatusTextBlock.Foreground = System.Windows.Media.Brushes.Salmon;

            await WriteAuditAsync(
                AuditEventKind.EmergencyStopActivated,
                permission: null,
                result: "activated",
                Guid.NewGuid());
        }
        catch (ObjectDisposedException)
        {
            // The window is already closing; no further UI action is required.
        }
    }

    private async void ResumeButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_emergencyStop.IsStopped)
            return;

        await _emotionService.ResumeAsync();
        _emergencyStop.Reset();
        UpdateCharacterPresentation(CharacterPresentationState.Idle);
        SendButton.IsEnabled = _modelClient is not null;
        ConnectButton.IsEnabled = true;
        StopButton.IsEnabled = true;
        ResumeButton.IsEnabled = false;
        ConnectionStatusTextBlock.Text = "停止解除済み · ローカルAIに再接続できます";
        ConnectionStatusTextBlock.Foreground = System.Windows.Media.Brushes.LightGreen;
    }

    private void DragHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        _characterRenderer.Dispose();
        _httpClient.Dispose();
        _emergencyStop.Dispose();
        base.OnClosed(e);
    }

    private async Task RestoreSettingsAsync()
    {
        try
        {
            _settings = await _settingsStore.LoadAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            _settings = new AppSettings();
            _lastDiagnostic = new ModelDiagnostic(ModelDiagnosticKind.Unknown, "保存済み設定を読み込めませんでした。既定値を使用します。");
            UpdateDiagnosticDisplay();
        }

        EndpointTextBox.Text = string.IsNullOrWhiteSpace(_settings.Endpoint) ? DefaultEndpoint : _settings.Endpoint;
        ModelComboBox.ItemsSource = _settings.FavoriteModels;
        ModelComboBox.Text = _settings.Model ?? string.Empty;
        ModelComboBox.IsEnabled = true;
        UpdateFavoriteDisplay();
    }

    private async void SettingsField_LostFocus(object sender, RoutedEventArgs e)
    {
        await SaveSettingsAsync();
    }

    private async Task SaveSettingsAsync(CancellationToken? cancellationToken = null)
    {
        var endpoint = EndpointTextBox.Text.Trim();
        var selectedModel = ModelComboBox.Text?.Trim();
        var settings = new AppSettings
        {
            Endpoint = string.IsNullOrWhiteSpace(endpoint) ? DefaultEndpoint : endpoint,
            Model = string.IsNullOrWhiteSpace(selectedModel) ? null : selectedModel,
            FavoriteModels = _settings.FavoriteModels
        }.Normalize();

        try
        {
            await _settingsStore.SaveAsync(settings, cancellationToken ?? _emergencyStop.Token);
            _settings = settings;
            UpdateFavoriteDisplay();
        }
        catch (OperationCanceledException) when (_emergencyStop.IsStopped)
        {
            // Emergency Stop intentionally prevents starting a settings write.
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ConnectionStatusTextBlock.Text = "設定を保存できませんでした";
        }
    }

    private async void ApplyPresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (PresetComboBox.SelectedItem is not System.Windows.Controls.ComboBoxItem item)
            return;

        var preset = item.Content?.ToString();
        if (preset == "gpt-oss:20b")
            ModelComboBox.Text = "gpt-oss:20b";
        else if (preset?.StartsWith("Gemma 4 E4B", StringComparison.Ordinal) == true)
            ModelComboBox.Text = string.Empty;

        await SaveSettingsAsync();
    }

    private async void ToggleFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = ModelComboBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(selected))
        {
            ConnectionStatusTextBlock.Text = "お気に入りにするモデルIDを入力してください";
            return;
        }

        var favorites = _settings.FavoriteModels.ToList();
        if (!favorites.Remove(selected))
            favorites.Add(selected);

        _settings = new AppSettings
        {
            Endpoint = EndpointTextBox.Text.Trim(),
            Model = selected,
            FavoriteModels = favorites
        }.Normalize();
        await SaveSettingsAsync();
    }

    private void UpdateFavoriteDisplay()
    {
        FavoriteModelsTextBlock.Text = _settings.FavoriteModels.Count == 0
            ? "お気に入り：なし"
            : "お気に入り：" + string.Join(" · ", _settings.FavoriteModels);
    }

    private void UpdateDiagnosticDisplay()
    {
        DiagnosticTextBlock.Text = $"診断：{_lastDiagnostic.Kind} · {_lastDiagnostic.Summary}";
    }

    private void CopyDiagnosticsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var endpoint = _lastValidatedEndpoint ?? LocalEndpointParser.Parse(EndpointTextBox.Text);
            var report = ModelDiagnostics.CreateSafeReport(endpoint, ModelComboBox.Text, _lastDiagnostic);
            System.Windows.Clipboard.SetText(report);
            ConnectionStatusTextBlock.Text = "診断レポートをコピーしました（会話内容は含まれません）";
        }
        catch (UriFormatException)
        {
            ConnectionStatusTextBlock.Text = "接続先URLを確認してから診断レポートを作成してください";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            ConnectionStatusTextBlock.Text = "クリップボードへコピーできませんでした";
        }
    }

    private void UpdateCharacterPresentation(CharacterPresentationState state, string? subtitle = null)
    {
        var presentation = new CharacterPresentation(state, new CharacterExpression(), subtitle);
        _characterRenderer.Update(presentation);
        CharacterStateTextBlock.Text = state switch
        {
            CharacterPresentationState.Idle => "待機中",
            CharacterPresentationState.Thinking => "思考中",
            CharacterPresentationState.Speaking => "応答中",
            CharacterPresentationState.Listening => "入力待ち",
            CharacterPresentationState.Error => "エラー",
            CharacterPresentationState.Notification => "通知",
            CharacterPresentationState.Paused => "停止中",
            _ => "待機中"
        };
        CharacterStateTextBlock.ToolTip = _characterRenderer is PlaceholderCharacterRenderer placeholder
            ? placeholder.Current.Subtitle
            : subtitle;
    }

    private static string GetSettingsPath()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AXIOMERA");
        return Path.Combine(directory, "settings.json");
    }

}
