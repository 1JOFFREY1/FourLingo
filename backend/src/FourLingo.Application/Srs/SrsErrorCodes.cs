namespace FourLingo.Application.Srs;

/// <summary>
/// Error codes of <c>docs/API_PERSONALIZATION.md</c> §7. The shared
/// <c>validation_error</c> is not duplicated here: the <c>limit</c> range uses
/// the common model-state code from <c>ContentErrorCodes</c>.
/// </summary>
public static class SrsErrorCodes
{
    public const string CardNotFound = "srs_card_not_found";

    public const string GradeInvalid = "srs_grade_invalid";
}