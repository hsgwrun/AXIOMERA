using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using Axiomera.Desktop.Security;
using Chitose.Core;
using Axiomera.Runtime;
using Axiomera.Runtime.Events;
using Axiomera.Runtime.Memory;
using Axiomera.Runtime.Proactive;
using Axiomera.Runtime.Tools;

namespace Axiomera.Desktop;

public partial class MainWindow : Window
{
    private const string DefaultEndpoint = "http://127.0.0.1:1234/v1";
    private readonly PermissionService _permissionService = new();
    private readonly IAuditSink _auditSink = new JsonLinesAuditSink(GetAuditPath());
    private readonly EmergencyStopController _emergencyStop = new();
    private readonly InMemoryEventBus _eventBus = new();
    private readonly JsonlMemoryStore _memoryStore = new(GetMemoryPath());
    private readonly MemoryApprovalService _memoryApprovalService;
    private readonly ProactiveProposalService _proactiveProposalService;
    private readonly ToolExecutor _toolExecutor;
    private AgentRuntime? _agentRuntime;
    private SelectedFolderReader? _selectedFolderReader;
    private FileAccessWindow? _fileAccessWindow;
    private readonly HttpClient _httpClient = new(LocalModelClient.CreateHttpMessageHandler())
    {
        Timeout = TimeSpan.FromMinutes(3)
    };
    private LocalModelClient? _modelClient;
    private CancellationTokenSource? _activeRequest;
    private AppSettings _settings = new();

    public ObservableCollection<ChatMessage> Messages { get; } = new();

    public MainWindow()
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
        RestoreSettings();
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
        PermissionKind permission,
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

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        ConnectButton.IsEnabled = false;
        ConnectionStatusTextBlock.Text = "ローカルAIに接続中...";
        ConnectionStatusTextBlock.Foreground = System.Windows.Media.Brushes.LightSkyBlue;

        try
        {
            var endpoint = LocalEndpointParser.Parse(EndpointTextBox.Text);
            var client = new LocalModelClient(_httpClient, endpoint);
            var models = await client.ListModelsAsync(CancellationToken.None);
            if (models.Count == 0)
            {
                throw new InvalidDataException("The local server has no available models.");
            }

            ModelComboBox.ItemsSource = models;
            var preferredModel = _settings.Model;
            ModelComboBox.SelectedItem = preferredModel is not null && models.Contains(preferredModel)
                ? preferredModel
                : models[0];
            ModelComboBox.IsEnabled = true;
            _modelClient = client;
            _agentRuntime = new AgentRuntime(
                new ChitoseAgent(
                    new LocalModelProviderAdapter(client, (string)ModelComboBox.SelectedItem!),
                    _memoryStore,
                    PersonaProfile.Default),
                _eventBus);
            ConnectionStatusTextBlock.Text = $"接続済み · {models.Count}モデル";
            ConnectionStatusTextBlock.Foreground = System.Windows.Media.Brushes.LightGreen;
            SaveSettings();
        }
        catch (Exception exception) when (
            exception is HttpRequestException or TaskCanceledException or InvalidDataException or UriFormatException)
        {
            _modelClient = null;
            ModelComboBox.IsEnabled = false;
            ConnectionStatusTextBlock.Text = $"接続できません · {exception.Message}";
            ConnectionStatusTextBlock.Foreground = System.Windows.Media.Brushes.Salmon;
        }
        finally
        {
            ConnectButton.IsEnabled = true;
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

    private async Task SendMessageAsync()
    {
        var prompt = MessageInputTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return;
        }

        if (_modelClient is null || ModelComboBox.SelectedItem is not string model)
        {
            ConnectionStatusTextBlock.Text = "先にローカルAIへ接続してください";
            return;
        }

        Messages.Add(new ChatMessage("あなた", "user", prompt));
        MessageInputTextBox.Clear();
        MessagesScrollViewer.ScrollToEnd();

        var cancellation = new CancellationTokenSource();
        _activeRequest = cancellation;
        SendButton.IsEnabled = false;
        ConnectButton.IsEnabled = false;
        StopButton.IsEnabled = true;
        ConnectionStatusTextBlock.Text = "応答を生成中...";

        try
        {
            var conversation = Messages
                .Select(message => new ConversationMessage(message.Role, message.Content))
                .ToArray();
            var runtime = _agentRuntime ?? throw new InvalidOperationException("千歳Coreが初期化されていません。");
            var reply = await runtime.ReplyAsync(conversation, cancellation.Token);
            Messages.Add(new ChatMessage("千歳冬音", "assistant", reply));
            ConnectionStatusTextBlock.Text = "接続済み";
        }
        catch (OperationCanceledException)
        {
            Messages.Add(new ChatMessage("AXIOMERA", "assistant", "応答を停止しました。"));
            ConnectionStatusTextBlock.Text = "応答を停止しました";
        }
        catch (Exception exception) when (
            exception is HttpRequestException or TaskCanceledException or InvalidDataException or JsonException)
        {
            Messages.Add(new ChatMessage("AXIOMERA", "assistant", $"ローカルAIの応答に失敗しました: {exception.Message}"));
            ConnectionStatusTextBlock.Text = "ローカルAIの応答に失敗しました";
        }
        finally
        {
            cancellation.Dispose();
            _activeRequest = null;
            SendButton.IsEnabled = true;
            ConnectButton.IsEnabled = true;
            StopButton.IsEnabled = false;
            MessagesScrollViewer.ScrollToEnd();
            SaveSettings();
        }
    }

    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        _activeRequest?.Cancel();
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
        _activeRequest?.Cancel();
        _emergencyStop.Stop();
        _selectedFolderReader?.Revoke();
        _fileAccessWindow?.Close();
        _httpClient.Dispose();
        _emergencyStop.Dispose();
        base.OnClosed(e);
    }

    private void RestoreSettings()
    {
        try
        {
            var path = GetSettingsPath();
            if (File.Exists(path))
            {
                _settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            _settings = new AppSettings();
        }

        EndpointTextBox.Text = string.IsNullOrWhiteSpace(_settings.Endpoint)
            ? DefaultEndpoint
            : _settings.Endpoint;
    }

    private void SaveSettings()
    {
        try
        {
            var endpoint = EndpointTextBox.Text.Trim();
            var settings = new AppSettings
            {
                Endpoint = string.IsNullOrWhiteSpace(endpoint) ? DefaultEndpoint : endpoint,
                Model = ModelComboBox.SelectedItem as string
            };

            var path = GetSettingsPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(settings));
            _settings = settings;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ConnectionStatusTextBlock.Text += " · 設定を保存できませんでした";
        }
    }

    private static string GetSettingsPath()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AXIOMERA");
        return Path.Combine(directory, "settings.json");
    }

}
