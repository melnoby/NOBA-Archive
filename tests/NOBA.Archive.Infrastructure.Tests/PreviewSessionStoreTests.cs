using NOBA.Archive.Core.Primitives;
using NOBA.Archive.Infrastructure.FileSystem;
using NOBA.Archive.Infrastructure.Runtime;
using Xunit;

namespace NOBA.Archive.Infrastructure.Tests;

public sealed class PreviewSessionStoreTests
{
    [Fact]
    public async Task Creates_a_private_session_and_resolves_only_the_written_entry()
    {
        var root = Path.Combine(Path.GetTempPath(), "noba-preview-store-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var store = new PreviewSessionStore(new AppDataPathProvider(root), new PortableExtractionPlatform());
            var session = await store.CreateSessionAsync(TestContext.Current.CancellationToken);
            var file = Path.Combine(session, "sample.txt");
            await File.WriteAllTextAsync(file, "safe fixture", TestContext.Current.CancellationToken);
            Assert.True(ArchivePath.TryCreate("sample.txt", out var entry, out _));

            Assert.Equal(Path.GetFullPath(file), store.ResolveFile(session, entry, exactlyOneEntryWritten: true));
            Assert.Null(store.ResolveFile(session, entry, exactlyOneEntryWritten: false));

            store.DeleteSession(session);
            Assert.False(Directory.Exists(session));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Startup_sweep_removes_only_marked_sessions_older_than_seven_days()
    {
        var root = Path.Combine(Path.GetTempPath(), "noba-preview-sweep-" + Guid.NewGuid().ToString("N"));
        var previews = Path.Combine(root, "previews");
        var expired = Path.Combine(previews, "session-expired");
        var unmarked = Path.Combine(previews, "session-unmarked");
        Directory.CreateDirectory(expired);
        Directory.CreateDirectory(unmarked);
        File.WriteAllText(Path.Combine(expired, ".noba-preview-session"), "1");
        File.WriteAllText(Path.Combine(expired, "sample.txt"), "expired fixture");
        File.WriteAllText(Path.Combine(unmarked, "keep.txt"), "not owned by preview store");
        Directory.SetLastWriteTimeUtc(expired, DateTime.UtcNow.AddDays(-8));

        try
        {
            _ = new PreviewSessionStore(new AppDataPathProvider(root), new PortableExtractionPlatform());

            Assert.False(Directory.Exists(expired));
            Assert.True(File.Exists(Path.Combine(unmarked, "keep.txt")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
