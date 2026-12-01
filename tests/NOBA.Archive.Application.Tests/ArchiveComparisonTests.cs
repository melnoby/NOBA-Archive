using NOBA.Archive.Application.Handlers;
using NOBA.Archive.Core.Formats;
using NOBA.Archive.Core.Primitives;
using Xunit;

namespace NOBA.Archive.Application.Tests;

public sealed class ArchiveComparisonTests
{
    [Fact]
    public void Classifies_added_removed_modified_and_unchanged_entries()
    {
        var date = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var left = new[]
        {
            Entry("same.txt", 12, date, 1),
            Entry("change.txt", 12, date, 2),
            Entry("gone.txt", 3, date, 3),
        };
        var right = new[]
        {
            Entry("same.txt", 12, date, 1),
            Entry("change.txt", 12, date, 99),
            Entry("new.txt", 4, date, 4),
        };

        var result = ArchiveComparisonHandler.Compare("left.zip", "right.zip", left, right);

        Assert.Equal(1, result.AddedCount);
        Assert.Equal(1, result.RemovedCount);
        Assert.Equal(1, result.ModifiedCount);
        Assert.Equal(1, result.UnchangedCount);
        Assert.Equal(ArchiveEntryChange.Modified, Assert.Single(result.Items, item => item.Path == "change.txt").Change);
    }

    [Fact]
    public void Compares_duplicate_paths_as_a_multiset()
    {
        var date = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var left = new[] { Entry("duplicate.txt", 8, date, 1), Entry("duplicate.txt", 8, date, 2) };
        var right = new[] { Entry("duplicate.txt", 8, date, 1), Entry("duplicate.txt", 9, date, 3) };

        var result = ArchiveComparisonHandler.Compare("left.zip", "right.zip", left, right);

        Assert.Equal(1, result.UnchangedCount);
        Assert.Equal(1, result.ModifiedCount);
        Assert.Equal(2, result.Items.Count);
    }

    private static ArchiveEntry Entry(string name, long bytes, DateTimeOffset date, uint crc)
    {
        Assert.True(ArchivePath.TryCreate(name, out var path, out _));
        return ArchiveEntry.ForAcceptedPath(name, path, EntryKind.File) with
        {
            UncompressedSize = ByteSize.FromBytes(bytes),
            Modified = date,
            Crc32 = crc,
        };
    }
}
