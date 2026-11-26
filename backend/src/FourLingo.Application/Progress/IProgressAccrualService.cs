namespace FourLingo.Application.Progress;

/// <summary>
/// Accrues XP, streak and achievements for a completed lesson attempt. Called by
/// the content layer inside the transaction that completes the attempt.
/// </summary>
public interface IProgressAccrualService
{
    Task<ProgressAccrualResult> AccrueForCompletedAttemptAsync(
        ProgressAccrualRequest request,
        CancellationToken cancellationToken = default);
}
