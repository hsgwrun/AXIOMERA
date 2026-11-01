using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;

namespace Axiomera.Desktop;

public partial class MainWindow : Window
{
    private const string DefaultEndpoint = "http://127.0.0.1:1234/v1";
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
        RestoreSettings();
    }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        ConnectButton.IsEnabled = false;
        ConnectionStatusTextBlock.Text = "ローカルAIに接続中...";
        ConnectionStatusTextBlock.Foreground = System.Windows.Media.Brushes.LightSkyBlue;

        try
        {
            var endpoint = ParseLocalEndpoint(EndpointTextBox.Text);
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
            var conversation = Messages.ToArray();
            var reply = await _modelClient.ReplyAsync(model, conversation, cancellation.Token);
            Messages.Add(new ChatMessage("AXIOMERA", "assistant", reply));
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
        _httpClient.Dispose();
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

    private static Uri ParseLocalEndpoint(string value)
    {
        var normalized = value.Trim().TrimEnd('/') + "/";
        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var endpoint) ||
            (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps) ||
            !endpoint.IsLoopback ||
            endpoint.Query.Length > 0 ||
            endpoint.Fragment.Length > 0)
        {
            throw new UriFormatException("localhost上のHTTP/HTTPSエンドポイントを指定してください。");
        }

        return endpoint;
    }
}
