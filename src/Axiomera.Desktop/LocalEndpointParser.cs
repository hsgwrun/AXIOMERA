using System;

namespace Axiomera.Desktop;

internal static class LocalEndpointParser
{
    public static Uri Parse(string value)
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
