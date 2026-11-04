using System;
using System.Collections.Generic;
using System.Linq;

namespace Axiomera.Desktop;

internal sealed class AppSettings
{
    public string Endpoint { get; init; } = "http://127.0.0.1:1234/v1";
    public string? Model { get; init; }
    public IReadOnlyList<string> FavoriteModels { get; init; } = Array.Empty<string>();

    public AppSettings Normalize()
    {
        var endpoint = string.IsNullOrWhiteSpace(Endpoint) ? "http://127.0.0.1:1234/v1" : Endpoint.Trim();
        var model = string.IsNullOrWhiteSpace(Model) ? null : Model.Trim();
        var favorites = (FavoriteModels ?? Array.Empty<string>())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return new AppSettings { Endpoint = endpoint, Model = model, FavoriteModels = favorites };
    }
}
