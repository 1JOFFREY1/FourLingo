namespace FourLingo.Application.Srs;

/// <summary>
/// Simplified SM-2 schedule of <c>docs/API_PERSONALIZATION.md</c> §4.3. Pure
/// functions: no database, no clock, no side effects. The contract is explicit
/// that SRS is counted from the moment of review, not from the local calendar
/// day, so <c>UserDayClock</c> must not be used here.
/// </summary>
public static class SrsCalculator
{
    public const decimal MinEase = 1.3m;

    public const decimal MaxEase = 2.8m;

    public const decimal InitialEase = 2.5m;

    private const decimal AgainPenalty = 0.20m;

    private const decimal HardPenalty = 0.15m;

    private const decimal EasyBonus = 0.15m;

    public static SrsCalculation Calculate(
        SrsGrade grade,
        decimal ease,
        int intervalDays,
        int repetitions)
    {
        if (intervalDays < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(intervalDays),
                intervalDays,
                "Interval must be at least one day.");
        }

        if (repetitions < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(repetitions),
                repetitions,
                "Repetitions cannot be negative.");
        }

        var previousInterval = intervalDays;
        int newRepetitions;
        int computedInterval;
        decimal newEase;

        switch (grade)
        {
            case SrsGrade.Again:
                newRepetitions = 0;
                computedInterval = 1;
                newEase = Math.Max(MinEase, ease - AgainPenalty);
                break;

            case SrsGrade.Hard:
                newRepetitions = repetitions + 1;
                computedInterval = RoundToDays(previousInterval * 1.2m);
                newEase = Math.Max(MinEase, ease - HardPenalty);
                break;

            case SrsGrade.Good:
                newRepetitions = repetitions + 1;
                computedInterval = RepetitionInterval(
                    newRepetitions,
                    previousInterval,
                    ease);
                newEase = ease;
                break;

            case SrsGrade.Easy:
                newRepetitions = repetitions + 1;
                computedInterval = RepetitionInterval(
                    newRepetitions,
                    previousInterval,
                    ease * 1.3m);
                newEase = Math.Min(MaxEase, ease + EasyBonus);
                break;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(grade),
                    grade,
                    "Unknown SRS grade.");
        }

        // §4.3: the interval only shrinks on `again`. For the other grades the
        // stored interval is a floor, which also covers the repetitions == 1|2
        // branches returning a small fixed value for a long-running card.
        var interval = grade == SrsGrade.Again
            ? computedInterval
            : Math.Max(previousInterval, computedInterval);

        return new SrsCalculation(newRepetitions, interval, newEase);
    }

    /// <summary>
    /// The <c>good</c>/<c>easy</c> branch: the first two successful repetitions
    /// use fixed intervals, later ones grow by the (possibly bonus-multiplied)
    /// ease. <paramref name="multiplier"/> is ignored on the fixed branches,
    /// exactly as the §4.3 table specifies.
    /// </summary>
    private static int RepetitionInterval(
        int repetitions,
        int previousInterval,
        decimal multiplier) => repetitions switch
        {
            1 => 1,
            2 => 6,
            _ => RoundToDays(previousInterval * multiplier)
        };

    private static int RoundToDays(decimal value) =>
        Math.Max(1, (int)Math.Round(value, MidpointRounding.AwayFromZero));
}