namespace FourLingo.Infrastructure.Ai;

/// <summary>
/// Process-wide safety cap for the shared demo OpenRouter key. The free tier has
/// a small daily request limit, so one learner must not be able to drain it in a
/// single session. The counter is in-memory and resets with the process; it is a
/// demo guard, not a billing or distributed rate limiter.
/// </summary>
public sealed class OpenAiRequestBudget(
    TimeProvider timeProvider,
    OpenAiCompatibleOptions options)
{
    private readonly object _gate = new();
    private DateOnly _day = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
    private int _used;

    public bool TryAcquire()
    {
        lock (_gate)
        {
            var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
            if (today != _day)
            {
                _day = today;
                _used = 0;
            }

            if (_used >= options.DailyRequestLimit)
            {
                return false;
            }

            _used++;
            return true;
        }
    }
}
