using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NOBA.Archive.App.Services;
using NOBA.Archive.Application.Handlers;
using NOBA.Archive.Application.Operations;
using NOBA.Archive.Backends.SevenZip;
using NOBA.Archive.Core.Abstractions;
using NOBA.Archive.Core.Formats;
using NOBA.Archive.Engine;
using NOBA.Archive.Infrastructure.Runtime;
using NOBA.Archive.TestKit.Fixtures;
using Xunit;

namespace NOBA.Archive.App.Tests;

public sealed class EngineWorkspaceConcurrencyTests
{
    [Fact]
    public async Task Native_7z_and_rar_outcomes_are_parked_under_their_own_operation_ids()
    {
        var nativeLibrary = SevenZipLibraryLocator.Locate();
        if (nativeLibrary is null)
        {
            Assert.Skip("The 7-Zip native library is required for the EngineWorkspace concurrency gate.");
            return;
        }

        using var sandbox = new TempDirectory("APP-WS-NATIVE-CONCURRENCY");
        var sevenZip = SevenZipFixtures.WritePlainSevenZip(sandbox.Combine("plain.7z"));
        var rar = RarFixtures.WritePlainRar(sandbox.Combine("plain.rar"));
        var source = WriteSource(sandbox.Combine("created-source.txt"), 42);

        var services = new ServiceCollection();
        services.AddLogging(static builder => builder.SetMinimumLevel(LogLevel.Critical));
        services.AddNobaArchiveEngine(options =>
        {
            options.Headless = true;
            options.DefaultConflictPolicy = ConflictPolicy.Fail;
            options.AppDataRoot = sandbox.Combine("app-data");
            options.NativeLibraryPath = nativeLibrary.Path;
            options.MaxConcurrentOperations = 8;
        });

        await using var provider = services.BuildServiceProvider();
        var workspace = new EngineWorkspace(
            provider.GetRequiredService<IArchiveProviderRegistry>(),
            provider.GetRequiredService<ListArchiveHandler>(),
            provider.GetRequiredService<SearchArchiveHandler>(),
            provider.GetRequiredService<ExtractArchiveHandler>(),
            provider.GetRequiredService<TestArchiveHandler>(),
            provider.GetRequiredService<CreateArchiveHandler>(),
            provider.GetRequiredService<ManageArchiveHandler>(),
            provider.GetRequiredService<IOperationQueue>(),
            provider.GetRequiredService<PreviewSessionStore>());

        var tests = Enumerable.Range(0, 8)
            .Select(index =>
            {
                var archive = index % 2 == 0 ? sevenZip : rar;
                return (Id: workspace.StartTest(archive), Archive: archive);
            })
            .ToArray();
        var extracts = Enumerable.Range(0, 8)
            .Select(index =>
            {
                var isSevenZip = index % 2 == 0;
                var archive = isSevenZip ? sevenZip : rar;
                var id = workspace.StartExtract(
                    archive,
                    sandbox.Combine($"native-extract-{index}"),
                    selectedEntries: null,
                    conflictPolicy: ConflictPolicy.Fail);
                return (Id: id, ExpectedEntries: isSevenZip ? 4 : 2);
            })
            .ToArray();
        var creates = Enumerable.Range(0, 4)
            .Select(index =>
            {
                var id = workspace.StartCreate(
                    sandbox.Combine($"native-created-{index}.7z"),
                    [source],
                    CompressionOptions.ForProfile(ArchiveFormat.SevenZip, CompressionProfile.Fast),
                    overwrite: false);
                return (Id: id, ExpectedEntries: 1L);
            })
            .ToArray();
        var manages = Enumerable.Range(0, 4)
            .Select(index =>
            {
                var archive = SevenZipFixtures.WritePlainSevenZip(sandbox.Combine($"native-manage-{index}.7z"));
                var id = workspace.StartManage(
                    archive,
                    entriesToRemove: ["a.txt"],
                    entriesToRename: [],
                    sourcesToAdd: [],
                    options: CompressionOptions.ForProfile(ArchiveFormat.SevenZip, CompressionProfile.Fast));
                return (Id: id, Archive: archive);
            })
            .ToArray();

        var cancellationToken = TestContext.Current.CancellationToken;
        var tested = await Task.WhenAll(tests.Select(async operation =>
            (operation.Archive, Result: await workspace.WaitForTestAsync(operation.Id, cancellationToken))));
        var extracted = await Task.WhenAll(extracts.Select(async operation =>
            (operation.ExpectedEntries, Result: await workspace.WaitForExtractAsync(operation.Id, cancellationToken))));
        var created = await Task.WhenAll(creates.Select(async operation =>
            (operation.ExpectedEntries, Result: await workspace.WaitForCreateAsync(operation.Id, cancellationToken))));
        var managed = await Task.WhenAll(manages.Select(async operation =>
            (operation.Archive, Result: await workspace.WaitForManageAsync(operation.Id, cancellationToken))));

        Assert.All(tested, operation =>
        {
            Assert.NotNull(operation.Result);
            Assert.Equal(ArchiveTestStatus.Valid, operation.Result.Status);
            Assert.True(operation.Result.EntriesTested > 0, operation.Archive);
        });
        Assert.All(extracted, operation =>
        {
            Assert.NotNull(operation.Result);
            Assert.Equal(operation.ExpectedEntries, operation.Result.EntriesWritten);
        });
        Assert.All(created, operation =>
        {
            Assert.NotNull(operation.Result);
            Assert.Equal(operation.ExpectedEntries, operation.Result.EntriesAdded);
        });
        Assert.All(managed, operation =>
        {
            Assert.NotNull(operation.Result);
            Assert.Equal(1L, operation.Result.EntriesRemoved);
            Assert.Equal(3L, operation.Result.EntriesKept);
        });
    }

    [Fact]
    public async Task Concurrent_operations_return_the_outcome_parked_under_their_own_id()
    {
        using var sandbox = new TempDirectory("APP-WS-CONCURRENCY");
        var smallArchive = WriteArchive(sandbox.Combine("small.zip"), 2);
        var largeArchive = WriteArchive(sandbox.Combine("large.zip"), 5);
        var sourceFiles = Enumerable.Range(0, 5)
            .Select(index => WriteSource(sandbox.Combine($"source-{index}.txt"), index))
            .ToArray();

        var services = new ServiceCollection();
        services.AddLogging(static builder => builder.SetMinimumLevel(LogLevel.Critical));
        services.AddNobaArchiveEngine(options =>
        {
            options.Headless = true;
            options.DefaultConflictPolicy = ConflictPolicy.Fail;
            options.AppDataRoot = sandbox.Combine("app-data");
            options.MaxConcurrentOperations = 8;
        });

        await using var provider = services.BuildServiceProvider();
        var workspace = new EngineWorkspace(
            provider.GetRequiredService<IArchiveProviderRegistry>(),
            provider.GetRequiredService<ListArchiveHandler>(),
            provider.GetRequiredService<SearchArchiveHandler>(),
            provider.GetRequiredService<ExtractArchiveHandler>(),
            provider.GetRequiredService<TestArchiveHandler>(),
            provider.GetRequiredService<CreateArchiveHandler>(),
            provider.GetRequiredService<ManageArchiveHandler>(),
            provider.GetRequiredService<IOperationQueue>(),
            provider.GetRequiredService<PreviewSessionStore>());

        const int operationsPerKind = 8;
        var tests = Enumerable.Range(0, operationsPerKind)
            .Select(index =>
            {
                var large = index % 2 != 0;
                return (Id: workspace.StartTest(large ? largeArchive : smallArchive), ExpectedEntries: large ? 5L : 2L);
            })
            .ToArray();

        var extracts = Enumerable.Range(0, operationsPerKind)
            .Select(index =>
            {
                var large = index % 2 != 0;
                var id = workspace.StartExtract(
                    large ? largeArchive : smallArchive,
                    sandbox.Combine($"extract-{index}"),
                    selectedEntries: null,
                    conflictPolicy: ConflictPolicy.Fail);
                return (Id: id, ExpectedEntries: large ? 5 : 2);
            })
            .ToArray();

        var creates = Enumerable.Range(0, operationsPerKind)
            .Select(index =>
            {
                var large = index % 2 != 0;
                var count = large ? 5 : 2;
                var id = workspace.StartCreate(
                    sandbox.Combine($"created-{index}.zip"),
                    sourceFiles.Take(count).ToArray(),
                    CompressionOptions.ForProfile(ArchiveFormat.Zip, CompressionProfile.Fast),
                    overwrite: false);
                return (Id: id, ExpectedEntries: (long)count);
            })
            .ToArray();

        var manages = Enumerable.Range(0, operationsPerKind)
            .Select(index =>
            {
                var large = index % 2 != 0;
                var count = large ? 5 : 2;
                var archive = WriteArchive(sandbox.Combine($"manage-{index}.zip"), count);
                var removals = Enumerable.Range(0, large ? 4 : 1)
                    .Select(entry => $"entry-{entry}.txt")
                    .ToArray();
                var id = workspace.StartManage(
                    archive,
                    removals,
                    entriesToRename: [],
                    sourcesToAdd: [],
                    options: CompressionOptions.ForProfile(ArchiveFormat.Zip, CompressionProfile.Balanced));
                return (Id: id, ExpectedRemoved: (long)removals.Length);
            })
            .ToArray();

        var cancellationToken = TestContext.Current.CancellationToken;
        var tested = await Task.WhenAll(tests.Select(async operation =>
            (operation.ExpectedEntries, Result: await workspace.WaitForTestAsync(operation.Id, cancellationToken))));
        var extracted = await Task.WhenAll(extracts.Select(async operation =>
            (operation.ExpectedEntries, Result: await workspace.WaitForExtractAsync(operation.Id, cancellationToken))));
        var created = await Task.WhenAll(creates.Select(async operation =>
            (operation.ExpectedEntries, Result: await workspace.WaitForCreateAsync(operation.Id, cancellationToken))));
        var managed = await Task.WhenAll(manages.Select(async operation =>
            (operation.ExpectedRemoved, Result: await workspace.WaitForManageAsync(operation.Id, cancellationToken))));

        Assert.All(tested, operation =>
        {
            Assert.NotNull(operation.Result);
            Assert.Equal(ArchiveTestStatus.Valid, operation.Result.Status);
            Assert.Equal(operation.ExpectedEntries, operation.Result.EntriesTested);
        });
        Assert.All(extracted, operation =>
        {
            Assert.NotNull(operation.Result);
            Assert.Equal(operation.ExpectedEntries, operation.Result.EntriesWritten);
        });
        Assert.All(created, operation =>
        {
            Assert.NotNull(operation.Result);
            Assert.Equal(operation.ExpectedEntries, operation.Result.EntriesAdded);
        });
        Assert.All(managed, operation =>
        {
            Assert.NotNull(operation.Result);
            Assert.Equal(operation.ExpectedRemoved, operation.Result.EntriesRemoved);
            Assert.Equal(1L, operation.Result.EntriesKept);
        });
    }

    private static string WriteArchive(string path, int entries) => ArchiveFactory.WriteZip(
        path,
        [.. Enumerable.Range(0, entries).Select(index => ($"entry-{index}.txt", $"content-{index}"))]);

    private static string WriteSource(string path, int index)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, $"source-{index}");
        return path;
    }
}
