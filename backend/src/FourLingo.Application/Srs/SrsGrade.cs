namespace FourLingo.Application.Srs;

/// <summary>
/// Review grade of §4.3. Numeric values are the SM-2 qualities documented in
/// the contract (<c>again = 0, hard = 3, good = 4, easy = 5</c>), so the
/// calculator can keep the rule readable without a second mapping.
/// </summary>
public enum SrsGrade
{
    Again = 0,
    Hard = 3,
    Good = 4,
    Easy = 5
}

/// <summary>
/// Parses the wire value of <c>grade</c> (§4.5). Anything outside
/// <c>again|hard|good|easy</c> is rejected by the controller with
/// <c>srs_grade_invalid</c>.
/// </summary>
public static class SrsGradeParser
{
    public static bool TryParse(string? value, out SrsGrade grade)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "again":
                grade = SrsGrade.Again;
                return true;
            case "hard":
                grade = SrsGrade.Hard;
                return true;
            case "good":
                grade = SrsGrade.Good;
                return true;
            case "easy":
                grade = SrsGrade.Easy;
                return true;
            default:
                grade = default;
                return false;
        }
    }
}