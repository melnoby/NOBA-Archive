using NOBA.Archive.Application.Handlers;
using NOBA.Archive.TestKit.Fixtures;
using Xunit;

namespace NOBA.Archive.Integration.Tests;

/// <summary>End-to-end comparison of two independently built versions through the production list handler.</summary>
public sealed class ArchiveComparisonTests
{
    [Fact]
    public async Task Compares_two_real_archive_versions_without_extracting_them()
    {
        var cancellationToken = TestContext.Token;
        using var sandbox = new TempDirectory("CMP-001");
        var source = sandbox.Combine("source");
        Directory.CreateDirectory(source);
        await File.WriteAllTextAsync(Path.Combine(source, "same.txt"), "same", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(source, "changed.txt"), "old", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(source, "removed.txt"), "remove", cancellationToken);
        var fixedTime = new DateTime(2024, 1, 2, 3, 4, 6, DateTimeKind.Utc);
        foreach (var path in Directory.EnumerateFiles(source))
        {
            File.SetLastWriteTimeUtc(path, fixedTime);
        }

        await using var engine = new EngineFixture();
        var first = sandbox.Combine("first.zip");
        var second = sandbox.Combine("second.zip");
        await engine.CreateAsync(first, [source], cancellationToken: cancellationToken);

        await File.WriteAllTextAsync(Path.Combine(source, "changed.txt"), "new", cancellationToken);
        File.SetLastWriteTimeUtc(Path.Combine(source, "changed.txt"), fixedTime);
        File.Delete(Path.Combine(source, "removed.txt"));
        await File.WriteAllTextAsync(Path.Combine(source, "added.txt"), "added", cancellationToken);
        File.SetLastWriteTimeUtc(Path.Combine(source, "added.txt"), fixedTime);
        await engine.CreateAsync(second, [source], cancellationToken: cancellationToken);

        var handler = new ArchiveComparisonHandler(engine.Get<ListArchiveHandler>());
        var result = await handler.HandleAsync(new CompareArchivesRequest
        {
            LeftArchivePath = first,
            RightArchivePath = second,
        }, cancellationToken);

        Assert.Equal(1, result.AddedCount);
        Assert.Equal(1, result.RemovedCount);
        Assert.Equal(1, result.ModifiedCount);
        Assert.Equal(1, result.UnchangedCount);
        Assert.Equal("source/added.txt", Assert.Single(result.Items, item => item.Change == ArchiveEntryChange.Added).Path);
        Assert.Equal("source/removed.txt", Assert.Single(result.Items, item => item.Change == ArchiveEntryChange.Removed).Path);
        Assert.Equal("source/changed.txt", Assert.Single(result.Items, item => item.Change == ArchiveEntryChange.Modified).Path);
        Assert.Equal("source/same.txt", Assert.Single(result.Items, item => item.Change == ArchiveEntryChange.Unchanged).Path);
        Assert.Equal(["source"], Directory.EnumerateDirectories(sandbox.Path)
            .Select(Path.GetFileName)
            .Order(StringComparer.Ordinal));
    }
}
