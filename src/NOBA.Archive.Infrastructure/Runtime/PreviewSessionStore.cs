using NOBA.Archive.Core.Abstractions;
using NOBA.Archive.Core.Primitives;

namespace NOBA.Archive.Infrastructure.Runtime;

/// <summary>Owns private, short-lived directories used to open one archive entry in its associated app.</summary>
public sealed class PreviewSessionStore
{
    private const string MarkerName = ".noba-preview-session";
    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);
    private readonly string _configuredRoot;
    private readonly IExtractionPlatform _platform;

    public PreviewSessionStore(IAppDataPathProvider paths, IExtractionPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(platform);
        _configuredRoot = Path.Combine(paths.AppDataRoot, "previews");
        _platform = platform;
        SweepExpiredSessions();
    }

    public async Task<string> CreateSessionAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_configuredRoot);
        var root = ResolveRootPath();
        var session = Path.Combine(root, $"session-{Guid.NewGuid():N}");
        Directory.CreateDirectory(session);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(session, MarkerName), "1", cancellationToken)
                .ConfigureAwait(false);
            return session;
        }
        catch
        {
            TryDeleteSession(session);
            throw;
        }
    }

    public string? ResolveFile(string session, ArchivePath entry, bool exactlyOneEntryWritten)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(session);
        if (!exactlyOneEntryWritten)
        {
            return null;
        }

        var fullSession = Path.GetFullPath(session);
        var root = ResolveRootPath();
        if (!IsInside(fullSession, root)
            || !File.Exists(Path.Combine(fullSession, MarkerName)))
        {
            return null;
        }

        var path = Path.GetFullPath(Path.Combine(
            fullSession,
            entry.Value.Replace('/', Path.DirectorySeparatorChar)));
        return IsInside(path, fullSession) && File.Exists(path) ? path : null;
    }

    public void DeleteSession(string session)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(session);
        TryDeleteSession(Path.GetFullPath(session));
    }

    private string ResolveRootPath()
    {
        var root = Path.GetFullPath(_configuredRoot);
        if (!Directory.Exists(root))
        {
            return root;
        }

        var resolved = _platform.GetFinalPathForDirectoryOrNull(root);
        if (resolved is not null)
        {
            return Path.GetFullPath(resolved);
        }

        if (_platform.SupportsHandleVerification)
        {
            throw new IOException("Could not resolve the preview directory to its final path.");
        }

        return root;
    }

    private void SweepExpiredSessions()
    {
        try
        {
            var root = ResolveRootPath();
            if (!Directory.Exists(root)) return;
            foreach (var directory in Directory.EnumerateDirectories(root, "session-*", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    var info = new DirectoryInfo(directory);
                    if ((info.Attributes & FileAttributes.ReparsePoint) != 0
                        || !File.Exists(Path.Combine(directory, MarkerName)))
                        continue;
                    if (DateTime.UtcNow - info.LastWriteTimeUtc > Retention)
                        Directory.Delete(directory, recursive: true);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void TryDeleteSession(string session)
    {
        try
        {
            var root = ResolveRootPath();
            var info = new DirectoryInfo(session);
            if (IsInside(session, root)
                && !string.IsNullOrEmpty(info.Name)
                && info.Name.StartsWith("session-", StringComparison.Ordinal)
                && (info.Attributes & FileAttributes.ReparsePoint) == 0
                && File.Exists(Path.Combine(session, MarkerName)))
            {
                Directory.Delete(session, recursive: true);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static bool IsInside(string path, string root)
    {
        var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
