using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NOBA.Archive.App.Services;
using NOBA.Archive.Core.Abstractions;
using NOBA.Archive.Core.Formats;
using NOBA.Archive.Engine;
using NOBA.Archive.TestKit.Fixtures;
using Xunit;

namespace NOBA.Archive.App.Tests;

public sealed class EngineWorkspaceMarkOfTheWebTests
{
    private const string InternetZone = "[ZoneTransfer]\r\nZoneId=3\r\n";

    [Fact]
    public async Task Extraction_started_by_the_workspace_propagates_the_source_archive_zone()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Mark of the Web uses the Windows Zone.Identifier alternate data stream.");
            return;
        }

        using var sandbox = new TempDirectory("APP-WS-MOTW");
        var archive = ArchiveFactory.WriteZip(sandbox.Combine("downloaded.zip"), ("report.docx", "content"));

        var services = new ServiceCollection();
        services.AddLogging(static builder => builder.SetMinimumLevel(LogLevel.Critical));
        services.AddNobaArchiveEngine(options =>
        {
            options.Headless = true;
            options.DefaultConflictPolicy = ConflictPolicy.Fail;
            options.AppDataRoot = sandbox.Combine("app-data");
            options.MaxConcurrentOperations = 1;
        });

        await using var provider = services.BuildServiceProvider();
        var platform = provider.GetRequiredService<IExtractionPlatform>();
        Assert.True(platform.SupportsMarkOfTheWeb);
        platform.WriteZoneIdentifier(archive, InternetZone);

        var workspace = new EngineWorkspace(
            provider.GetRequiredService<IArchiveProviderRegistry>(),
            provider.GetRequiredService<NOBA.Archive.Application.Handlers.ListArchiveHandler>(),
            provider.GetRequiredService<NOBA.Archive.Application.Handlers.SearchArchiveHandler>(),
            provider.GetRequiredService<NOBA.Archive.Application.Handlers.ExtractArchiveHandler>(),
            provider.GetRequiredService<NOBA.Archive.Application.Handlers.TestArchiveHandler>(),
            provider.GetRequiredService<NOBA.Archive.Application.Handlers.CreateArchiveHandler>(),
            provider.GetRequiredService<NOBA.Archive.Application.Handlers.ManageArchiveHandler>(),
            provider.GetRequiredService<NOBA.Archive.Core.Abstractions.IOperationQueue>(),
            provider.GetRequiredService<NOBA.Archive.Infrastructure.Runtime.PreviewSessionStore>());

        var destination = sandbox.Combine("extracted");
        var operationId = workspace.StartExtract(
            archive,
            destination,
            selectedEntries: null,
            conflictPolicy: ConflictPolicy.Fail);
        var outcome = await workspace.WaitForExtractAsync(operationId, TestContext.Current.CancellationToken);

        Assert.NotNull(outcome);
        Assert.Equal(1, outcome.EntriesWritten);
        Assert.Equal(InternetZone, platform.ReadZoneIdentifier(Path.Combine(destination, "report.docx")));
    }
}
