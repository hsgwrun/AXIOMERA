using Axiomera.Runtime.Tools;

namespace Axiomera.Desktop.Security;

public enum PermissionKind
{
    SelectedFolderRead,
    ScreenCapture,
    KeyboardMouse,
    ProcessExecution
}

public sealed record PermissionGrant(
    Guid Id,
    PermissionKind Permission,
    string Scope,
    DateTimeOffset GrantedAt);

/// <summary>
/// In-memory, default-deny permission registry. Callers must authorize every operation.
/// Scope matching is exact; callers should pass canonicalized scopes.
/// </summary>
public sealed class PermissionService : IToolPermissionGate
{
    private readonly object _sync = new();
    private readonly Dictionary<Guid, PermissionGrant> _grants = new();

    public PermissionGrant Grant(PermissionKind permission, string scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);

        var grant = new PermissionGrant(
            Guid.NewGuid(),
            permission,
            scope,
            DateTimeOffset.UtcNow);

        lock (_sync)
        {
            _grants.Add(grant.Id, grant);
        }

        return grant;
    }

    bool IToolPermissionGate.IsGranted(string permission, string scope)
    {
        return Enum.TryParse<PermissionKind>(permission, ignoreCase: true, out var parsed) &&
               IsGranted(parsed, scope);
    }

    public bool IsGranted(PermissionKind permission, string scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);

        lock (_sync)
        {
            return _grants.Values.Any(grant =>
                grant.Permission == permission &&
                string.Equals(grant.Scope, scope, StringComparison.Ordinal));
        }
    }

    public bool Revoke(Guid grantId)
    {
        lock (_sync)
        {
            return _grants.Remove(grantId);
        }
    }

    public void RevokeAll()
    {
        lock (_sync)
        {
            _grants.Clear();
        }
    }
}
