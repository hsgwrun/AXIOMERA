using System.IO;
using System.Text;

namespace Axiomera.Desktop.Security;

public sealed record SelectedFile(string Name, long SizeBytes, DateTimeOffset LastModified);

/// <summary>
/// Read-only access to text files directly inside one user-selected directory.
/// The permission grant is checked again before every list/read operation.
/// </summary>
public sealed class SelectedFolderReader
{
    public const long MaximumFileSizeBytes = 1_048_576;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".json", ".csv", ".xml", ".yaml", ".yml",
        ".log", ".ini", ".toml", ".cs", ".xaml"
    };

    private readonly PermissionService _permissions;
    private readonly PermissionGrant _grant;
    private readonly string _rootPath;

    private SelectedFolderReader(
        PermissionService permissions,
        PermissionGrant grant,
        string rootPath)
    {
        _permissions = permissions;
        _grant = grant;
        _rootPath = rootPath;
    }

    /// <summary>
    /// Creates a read-only grant for the directory explicitly selected by the user.
    /// </summary>
    public static SelectedFolderReader Grant(
        PermissionService permissions,
        string selectedFolderPath)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedFolderPath);

        var rootPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(selectedFolderPath));
        if (!Directory.Exists(rootPath))
        {
            throw new DirectoryNotFoundException("The selected folder does not exist.");
        }

        if ((File.GetAttributes(rootPath) & FileAttributes.ReparsePoint) != 0)
        {
            throw new UnauthorizedAccessException("Junctions and symbolic-link folders are not supported.");
        }

        var grant = permissions.Grant(PermissionKind.SelectedFolderRead, rootPath);
        return new SelectedFolderReader(permissions, grant, rootPath);
    }

    public IReadOnlyList<SelectedFile> ListFiles()
    {
        EnsureGranted();

        return Directory.EnumerateFiles(_rootPath, "*", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .Where(file => IsSupportedTextFile(file) && !IsReparsePoint(file))
            .Where(file => file.Length <= MaximumFileSizeBytes)
            .Select(file => new SelectedFile(file.Name, file.Length, file.LastWriteTimeUtc))
            .OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<string> ReadTextFileAsync(
        string fileName,
        CancellationToken cancellationToken)
    {
        EnsureGranted();
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        if (!string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("Only files directly inside the selected folder can be read.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, fileName));
        var rootPrefix = Path.EndsInDirectorySeparator(_rootPath)
            ? _rootPath
            : _rootPath + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("The requested file is outside the selected folder.");
        }

        var file = new FileInfo(fullPath);
        if (!file.Exists || !IsSupportedTextFile(file) || IsReparsePoint(file))
        {
            throw new UnauthorizedAccessException("The requested file is unavailable or not an allowed text file.");
        }

        if (file.Length > MaximumFileSizeBytes)
        {
            throw new InvalidDataException($"Files larger than {MaximumFileSizeBytes} bytes cannot be read.");
        }

        await using var stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            useAsync: true);

        // Re-check after opening: FileShare.Read prevents replacement while the handle is in use.
        if ((File.GetAttributes(fullPath) & FileAttributes.ReparsePoint) != 0)
        {
            throw new UnauthorizedAccessException("Symbolic links and junctions cannot be read.");
        }

        if (stream.Length > MaximumFileSizeBytes)
        {
            throw new InvalidDataException($"Files larger than {MaximumFileSizeBytes} bytes cannot be read.");
        }

        using var reader = new StreamReader(
            stream,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: true);

        return await reader.ReadToEndAsync(cancellationToken);
    }

    public bool Revoke() => _permissions.Revoke(_grant.Id);

    private void EnsureGranted()
    {
        if (!_permissions.IsGranted(PermissionKind.SelectedFolderRead, _rootPath))
        {
            throw new UnauthorizedAccessException("Read access to the selected folder has been revoked.");
        }
    }

    private static bool IsSupportedTextFile(FileInfo file) =>
        AllowedExtensions.Contains(file.Extension);

    private static bool IsReparsePoint(FileInfo file) =>
        (file.Attributes & FileAttributes.ReparsePoint) != 0;
}
