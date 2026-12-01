using NOBA.Archive.Core.Formats;

namespace NOBA.Archive.Application.Handlers;

public enum ArchiveEntryChange
{
    Added,
    Removed,
    Modified,
    Unchanged,
}

/// <summary>One path's metadata on both sides of an archive comparison.</summary>
public sealed record ArchiveComparisonItem(
    string Path,
    ArchiveEntryChange Change,
    long? LeftSize,
    long? RightSize,
    DateTimeOffset? LeftModified,
    DateTimeOffset? RightModified);

public sealed record ArchiveComparisonOutcome(
    string LeftArchivePath,
    string RightArchivePath,
    IReadOnlyList<ArchiveComparisonItem> Items)
{
    public int AddedCount => Items.Count(static item => item.Change == ArchiveEntryChange.Added);

    public int RemovedCount => Items.Count(static item => item.Change == ArchiveEntryChange.Removed);

    public int ModifiedCount => Items.Count(static item => item.Change == ArchiveEntryChange.Modified);

    public int UnchangedCount => Items.Count(static item => item.Change == ArchiveEntryChange.Unchanged);
}

public sealed record CompareArchivesRequest
{
    public required string LeftArchivePath { get; init; }

    public required string RightArchivePath { get; init; }

    public int? LeftLegacyNameCodePage { get; init; }

    public int? RightLegacyNameCodePage { get; init; }
}

/// <summary>Lists two archives and compares entries by path, kind, size, date, and checksums when present.</summary>
public sealed class ArchiveComparisonHandler
{
    private readonly ListArchiveHandler _list;

    public ArchiveComparisonHandler(ListArchiveHandler list)
    {
        ArgumentNullException.ThrowIfNull(list);
        _list = list;
    }

    public async Task<ArchiveComparisonOutcome> HandleAsync(
        CompareArchivesRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.LeftArchivePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.RightArchivePath);

        var leftTask = _list.HandleAsync(new ListRequest
        {
            ArchivePath = request.LeftArchivePath,
            LegacyNameCodePage = request.LeftLegacyNameCodePage,
        }, cancellationToken);
        var rightTask = _list.HandleAsync(new ListRequest
        {
            ArchivePath = request.RightArchivePath,
            LegacyNameCodePage = request.RightLegacyNameCodePage,
        }, cancellationToken);
        var left = await leftTask.ConfigureAwait(false);
        var right = await rightTask.ConfigureAwait(false);

        return Compare(
            request.LeftArchivePath,
            request.RightArchivePath,
            left.Entries,
            right.Entries);
    }

    /// <summary>Pure comparison logic, also used by tests that do not need archive providers.</summary>
    public static ArchiveComparisonOutcome Compare(
        string leftArchivePath,
        string rightArchivePath,
        IReadOnlyList<ArchiveEntry> leftEntries,
        IReadOnlyList<ArchiveEntry> rightEntries)
    {
        ArgumentNullException.ThrowIfNull(leftEntries);
        ArgumentNullException.ThrowIfNull(rightEntries);

        var leftByPath = leftEntries.GroupBy(static entry => entry.DisplayPath, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.ToArray(), StringComparer.Ordinal);
        var rightByPath = rightEntries.GroupBy(static entry => entry.DisplayPath, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.ToArray(), StringComparer.Ordinal);
        var paths = leftByPath.Keys.Concat(rightByPath.Keys).Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        var items = new List<ArchiveComparisonItem>();

        foreach (var path in paths)
        {
            leftByPath.TryGetValue(path, out var leftGroup);
            rightByPath.TryGetValue(path, out var rightGroup);
            leftGroup ??= [];
            rightGroup ??= [];
            var rightUsed = new bool[rightGroup.Length];
            var leftRemaining = new List<ArchiveEntry>();

            // Match unchanged duplicates first, so an archive with repeated path records is compared
            // as a multiset instead of overwriting an entry in a dictionary.
            foreach (var left in leftGroup)
            {
                var match = -1;
                for (var index = 0; index < rightGroup.Length; index++)
                {
                    if (!rightUsed[index] && EquivalentMetadata(left, rightGroup[index]))
                    {
                        match = index;
                        break;
                    }
                }
                if (match < 0)
                {
                    leftRemaining.Add(left);
                    continue;
                }

                rightUsed[match] = true;
                items.Add(ToItem(path, ArchiveEntryChange.Unchanged, left, rightGroup[match]));
            }

            var rightRemaining = rightGroup.Where((_, index) => !rightUsed[index]).ToList();
            var paired = Math.Min(leftRemaining.Count, rightRemaining.Count);
            for (var index = 0; index < paired; index++)
            {
                items.Add(ToItem(path, ArchiveEntryChange.Modified, leftRemaining[index], rightRemaining[index]));
            }

            for (var index = paired; index < leftRemaining.Count; index++)
            {
                items.Add(ToItem(path, ArchiveEntryChange.Removed, leftRemaining[index], null));
            }

            for (var index = paired; index < rightRemaining.Count; index++)
            {
                items.Add(ToItem(path, ArchiveEntryChange.Added, null, rightRemaining[index]));
            }
        }

        return new ArchiveComparisonOutcome(leftArchivePath, rightArchivePath, items);
    }

    private static bool EquivalentMetadata(ArchiveEntry left, ArchiveEntry right) =>
        left.Kind == right.Kind
        && left.UncompressedSize.Bytes == right.UncompressedSize.Bytes
        && left.Modified == right.Modified
        && left.LinkTarget == right.LinkTarget
        && (left.Crc32 is null || right.Crc32 is null || left.Crc32 == right.Crc32);

    private static ArchiveComparisonItem ToItem(
        string path,
        ArchiveEntryChange change,
        ArchiveEntry? left,
        ArchiveEntry? right) =>
        new(
            path,
            change,
            left?.UncompressedSize.Bytes,
            right?.UncompressedSize.Bytes,
            left?.Modified,
            right?.Modified);
}
