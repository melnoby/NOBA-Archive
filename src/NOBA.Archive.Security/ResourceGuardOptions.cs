using NOBA.Archive.Core.Primitives;

namespace NOBA.Archive.Security;

/// <summary>
/// Archive-bomb thresholds. The current app uses code-level defaults and fails closed when an active
/// limit trips; it does not expose these as user settings or provide an override prompt. Memory-budget
/// Memory estimates are applied to recognized native LZMA, LZMA2, and PPMd methods; nested-depth remains inactive because no
/// feature auto-opens nested archives (L43).
/// </summary>
public sealed record ResourceGuardOptions
{
    public double MaxEntryExpansionRatio { get; init; } = 1000d;

    public double MaxTotalExpansionRatio { get; init; } = 500d;

    public long MaxEntryCount { get; init; } = 1_000_000;

    public ByteSize MaxTotalExpandedSize { get; init; } = ByteSize.FromGibibytes(2048);

    /// <summary>Threshold for native decoder memory estimates and any native memory-use callback.</summary>
    public double MaxMemoryFraction { get; init; } = 0.25d;

    public int MaxNestedArchiveDepth { get; init; } = 2;

    /// <summary>Below this, ratios are meaningless - a 12-byte file expanding to 4 KB is not a bomb.</summary>
    public ByteSize RatioFloor { get; init; } = ByteSize.FromKibibytes(64);

    public static ResourceGuardOptions Default { get; } = new();
}
