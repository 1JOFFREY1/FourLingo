namespace FourLingo.Application.Admin;

/// <summary>
/// Error codes of <c>docs/API_ADMIN.md</c> §11 that are not shared with the
/// learner-facing content contract. <c>validation_error</c>,
/// <c>course_not_found</c>, <c>lesson_not_found</c> and
/// <c>exercise_not_found</c> stay in <see cref="Content.ContentErrorCodes"/>.
/// </summary>
public static class AdminErrorCodes
{
    public const string Forbidden = "forbidden";

    public const string ModuleNotFound = "module_not_found";

    public const string TopicTagNotFound = "topic_tag_not_found";

    public const string UserNotFound = "user_not_found";

    public const string RoleInvalid = "role_invalid";

    public const string TagCodeTaken = "tag_code_taken";

    public const string OrderConflict = "order_conflict";

    public const string ContentInUse = "content_in_use";

    public const string LastAdmin = "last_admin";
}
