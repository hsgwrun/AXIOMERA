using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace Axiomera.Desktop;

internal enum ModelDiagnosticKind
{
    None, ConnectionRefused, Timeout, HttpError, MalformedResponse, EmptyModelList,
    ModelNotFound, InvalidEndpoint, Cancelled, Unknown
}

internal sealed record ModelDiagnostic(ModelDiagnosticKind Kind, string Summary, int? HttpStatusCode = null);

internal static class ModelDiagnostics
{
    public static ModelDiagnostic Classify(Exception exception, bool modelListWasEmpty = false,
        bool modelWasNotFound = false, bool callerCancelled = false)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (callerCancelled)
            return new(ModelDiagnosticKind.Cancelled, "操作はキャンセルされました。");
        if (exception is TaskCanceledException)
            return new(ModelDiagnosticKind.Timeout, "接続または応答がタイムアウトしました。");
        if (exception is OperationCanceledException)
            return new(ModelDiagnosticKind.Cancelled, "操作はキャンセルされました。");
        if (modelWasNotFound)
            return new(ModelDiagnosticKind.ModelNotFound, "選択したモデルIDがサーバーにありません。");
        if (modelListWasEmpty)
            return new(ModelDiagnosticKind.EmptyModelList, "サーバーから利用可能なモデルが返されませんでした。");
        if (exception is UriFormatException)
            return new(ModelDiagnosticKind.InvalidEndpoint, "接続先URLが無効、または許可されていない接続先です。");
        if (exception is JsonException or InvalidDataException)
            return new(ModelDiagnosticKind.MalformedResponse, "サーバー応答のJSON形式またはデータ構造が不正です。");
        if (exception is HttpRequestException requestException)
        {
            if (requestException.Message == "The selected local model was not found." ||
                requestException.StatusCode == HttpStatusCode.NotFound)
                return new(ModelDiagnosticKind.ModelNotFound, "選択したモデルIDがサーバーにありません。",
                    requestException.StatusCode is HttpStatusCode missingStatus ? (int)missingStatus : null);
            if (requestException.StatusCode is HttpStatusCode status)
                return new(ModelDiagnosticKind.HttpError, $"サーバーがHTTPエラーを返しました ({(int)status})。", (int)status);
            if (requestException.InnerException is System.Net.Sockets.SocketException socketException &&
                socketException.SocketErrorCode == System.Net.Sockets.SocketError.ConnectionRefused)
                return new(ModelDiagnosticKind.ConnectionRefused, "ローカルAIサーバーへの接続が拒否されました。");
            return new(ModelDiagnosticKind.Unknown, "ローカルAIサーバーへ接続できませんでした。");
        }
        if (exception is TimeoutException)
            return new(ModelDiagnosticKind.Timeout, "接続または応答がタイムアウトしました。");
        return new(ModelDiagnosticKind.Unknown, "原因を分類できないエラーが発生しました。");
    }

    public static string CreateSafeReport(Uri endpoint, string? selectedModel, ModelDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(diagnostic);
        var safeEndpoint = new UriBuilder(endpoint)
        {
            UserName = string.Empty, Password = string.Empty, Query = string.Empty, Fragment = string.Empty
        }.Uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        var model = string.IsNullOrWhiteSpace(selectedModel) ? "(未選択)" : selectedModel.Trim();
        return string.Join(Environment.NewLine,
            "AXIOMERA local model diagnostics",
            $"Endpoint: {safeEndpoint}",
            $"Model: {model}",
            $"Category: {diagnostic.Kind}",
            $"Summary: {diagnostic.Summary}",
            $"HTTP status: {diagnostic.HttpStatusCode?.ToString() ?? "(none)"}",
            "Conversation content and credentials are not included.");
    }
}
