namespace FourLingo.Application.Progress;

/// <summary>
/// User level thresholds of <c>docs/API_PROGRESS.md</c> §4:
/// <c>threshold(level) = 50 * level * (level - 1)</c>.
/// The level is derived from total XP and is never stored.
/// </summary>
public static class LevelCalculator
{
    /// <summary>Cumulative XP needed to reach <paramref name="level"/>.</summary>
    public static int ThresholdFor(int level)
    {
        if (level < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(level),
                level,
                "Level starts at 1.");
        }

        var threshold = Threshold(level);
        if (threshold > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(level),
                level,
                "The threshold does not fit into Int32.");
        }

        return (int)threshold;
    }

    /// <summary>Highest level whose threshold is reached by <paramref name="totalXp"/>.</summary>
    public static int LevelFor(int totalXp)
    {
        if (totalXp < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(totalXp),
                totalXp,
                "Total XP cannot be negative.");
        }

        // Integer arithmetic only: the step is one level, and the search stays
        // short because thresholds grow quadratically.
        int level = 1;
        while (Threshold(level + 1) <= totalXp)
        {
            level++;
        }

        return level;
    }

    /// <summary>Cumulative XP of the level after the current one.</summary>
    public static int NextLevelXp(int totalXp)
    {
        var level = LevelFor(totalXp);
        var nextThreshold = Threshold(level + 1);

        // The title is int-based; astronomically large totals are clamped
        // rather than failed, because the input itself is valid.
        return nextThreshold > int.MaxValue ? int.MaxValue : (int)nextThreshold;
    }

    /// <summary>
    /// Progress inside the current level, in percent, rounded down.
    /// Always 0..99: reaching 100% means the level has already changed.
    /// </summary>
    public static int LevelProgressPercent(int totalXp)
    {
        var level = LevelFor(totalXp);
        var currentThreshold = Threshold(level);
        var nextThreshold = Threshold(level + 1);

        // Long math keeps the multiplication exact; the cast is a truncation,
        // so the result is rounded down.
        return (int)((totalXp - currentThreshold) * 100 / (nextThreshold - currentThreshold));
    }

    /// <summary>
    /// Threshold in <see cref="long"/>: values beyond <see cref="int"/> range are
    /// compared without overflowing, so <see cref="LevelFor"/> stays correct for
    /// any input it accepts.
    /// </summary>
    private static long Threshold(long level) => 50L * level * (level - 1);
}
