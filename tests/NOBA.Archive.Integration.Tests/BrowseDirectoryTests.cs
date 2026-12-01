using NOBA.Archive.Application.Handlers;
using NOBA.Archive.TestKit.Fixtures;
using Xunit;

namespace NOBA.Archive.Integration.Tests;

public sealed class BrowseDirectoryTests
{
    [Fact]
    public async Task Streams_one_directory_at_a_time_and_resolves_selected_folder_files()
    {
        var cancellationToken = TestContext.Token;
        using var sandbox = new TempDirectory("BRW-001");
        var source = sandbox.Combine("source");
        Directory.CreateDirectory(Path.Combine(source, "docs", "deep"));
        await File.WriteAllTextAsync(Path.Combine(source, "docs", "readme.txt"), "readme", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(source, "docs", "deep", "nested.txt"), "nested", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(source, "root.txt"), "root", cancellationToken);

        var archive = sandbox.Combine("browse.zip");
        await using var engine = new EngineFixture();
        await engine.CreateAsync(archive, [source], cancellationToken: cancellationToken);
        var handler = engine.Get<ListArchiveHandler>();

        var root = await handler.BrowseDirectoryAsync(new BrowseDirectoryRequest
        {
            ArchivePath = archive,
        }, cancellationToken);
        var sourceFolder = Assert.Single(root.Items);
        Assert.Equal("source", sourceFolder.Name);
        Assert.True(sourceFolder.IsFolder);
        Assert.Equal(3, sourceFolder.FileCount);

        var sourceView = await handler.BrowseDirectoryAsync(new BrowseDirectoryRequest
        {
            ArchivePath = archive,
            ForceFormat = root.Format,
            DirectoryPath = "source",
        }, cancellationToken);
        Assert.Equal(["docs", "root.txt"], sourceView.Items.Select(static item => item.Name));
        Assert.Equal(2, Assert.Single(sourceView.Items, static item => item.Name == "docs").FileCount);

        var selectedFolder = await handler.ResolveSelectedPathsAsync(
            new BrowseDirectoryRequest { ArchivePath = archive, ForceFormat = root.Format },
            [new BrowseSelectionPath("source/docs", IsFolder: true)],
            cancellationToken);
        Assert.Equal(["source/docs/deep/nested.txt", "source/docs/readme.txt"], selectedFolder);

        var selectedFile = await handler.ResolveSelectedPathsAsync(
            new BrowseDirectoryRequest { ArchivePath = archive, ForceFormat = root.Format },
            [new BrowseSelectionPath("source/root.txt", IsFolder: false)],
            cancellationToken);
        Assert.Equal(["source/root.txt"], selectedFile);

        await handler.CloseBrowseSessionAsync(cancellationToken);
        var reopened = await handler.BrowseDirectoryAsync(new BrowseDirectoryRequest
        {
            ArchivePath = archive,
        }, cancellationToken);
        Assert.Equal(root.Items.Select(static item => item.Name), reopened.Items.Select(static item => item.Name));
    }
}
