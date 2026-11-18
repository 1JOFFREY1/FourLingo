namespace FourLingo.Application.Content;

public interface IContentAttemptService
{
    Task<ContentResult<StartAttemptResponse>> StartAttemptAsync(
        Guid userId,
        Guid lessonId,
        CancellationToken cancellationToken = default);

    Task<ContentResult<SubmitAnswerResponse>> SubmitAnswerAsync(
        Guid userId,
        Guid attemptId,
        SubmitAnswerRequest request,
        CancellationToken cancellationToken = default);

    Task<ContentResult<CompleteAttemptResponse>> CompleteAttemptAsync(
        Guid userId,
        Guid attemptId,
        CancellationToken cancellationToken = default);
}
