using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using Axiomera.Desktop.Security;

namespace Axiomera.Desktop;

public partial class FileAccessWindow : Window
{
    private readonly SelectedFolderReader _reader;
    private readonly IAuditSink _auditSink;
    private readonly Guid _correlationId;
    private bool _revoked;
    private CancellationTokenSource? _activeRead;

    public ObservableCollection<SelectedFile> Files { get; } = new();

    public event EventHandler? AccessRevoked;

    public FileAccessWindow(
        SelectedFolderReader reader,
        IAuditSink auditSink,
        Guid correlationId)
    {
        InitializeComponent();
        _reader = reader;
        _auditSink = auditSink;
        _correlationId = correlationId;
        DataContext = this;
        RefreshFiles();
    }

    private void RefreshFiles()
    {
        try
        {
            Files.Clear();
            foreach (var file in _reader.ListFiles())
            {
                Files.Add(file);
            }

            StatusTextBlock.Text = $"{Files.Count}件のテキストファイル";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusTextBlock.Text = $"一覧を取得できません: {exception.Message}";
        }
    }

    private async void FileListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (FileListBox.SelectedItem is not SelectedFile file)
        {
            return;
        }

        _activeRead?.Cancel();
        var cancellation = new CancellationTokenSource();
        _activeRead = cancellation;

        try
        {
            await ReadFileAsync(file, cancellation.Token);
        }
        finally
        {
            if (ReferenceEquals(_activeRead, cancellation))
            {
                _activeRead = null;
            }

            cancellation.Dispose();
        }
    }

    private async Task ReadFileAsync(SelectedFile file, CancellationToken cancellationToken)
    {
        PreviewTextBox.Text = "読み込み中...";
        try
        {
            await WriteAuditAsync(AuditEventKind.OperationStarted, "started");
            var content = await _reader.ReadTextFileAsync(file.Name, cancellationToken);
            PreviewTextBox.Text = content;
            StatusTextBlock.Text = $"{file.Name} · 読み込み完了";
            await WriteAuditAsync(AuditEventKind.OperationCompleted, "completed");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await WriteAuditAsync(AuditEventKind.OperationCancelled, "cancelled");
        }
        catch (UnauthorizedAccessException exception)
        {
            PreviewTextBox.Text = "読み取り権限がありません。";
            StatusTextBlock.Text = exception.Message;
            await WriteAuditAsync(AuditEventKind.OperationDenied, "denied");
        }
        catch (Exception exception) when (exception is IOException or DecoderFallbackException)
        {
            PreviewTextBox.Text = "このファイルを読み取れませんでした。";
            StatusTextBlock.Text = exception.Message;
            await WriteAuditAsync(AuditEventKind.OperationFailed, "failed");
        }
    }

    private async void RevokeButton_Click(object sender, RoutedEventArgs e)
    {
        await RevokeAccessAsync();
        Close();
    }

    protected override async void OnClosed(EventArgs e)
    {
        await RevokeAccessAsync();
        base.OnClosed(e);
    }

    private async Task RevokeAccessAsync()
    {
        if (_revoked)
        {
            return;
        }

        _revoked = true;
        _activeRead?.Cancel();
        _reader.Revoke();
        await WriteAuditAsync(AuditEventKind.PermissionRevoked, "revoked");
        AccessRevoked?.Invoke(this, EventArgs.Empty);
    }

    private async Task WriteAuditAsync(AuditEventKind eventKind, string result)
    {
        var record = new AuditRecord(
            DateTimeOffset.UtcNow,
            eventKind,
            PermissionKind.SelectedFolderRead,
            result,
            _correlationId);

        try
        {
            await _auditSink.WriteAsync(record, CancellationToken.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusTextBlock.Text = "監査ログを書き込めませんでした。";
        }
    }
}
