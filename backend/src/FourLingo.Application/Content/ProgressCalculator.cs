namespace FourLingo.Application.Content;

public static class ProgressCalculator
{
    /// <summary>
    /// Computes integer progress as <c>completed / total * 100</c>, rounded down.
    /// An empty collection of items is reported as 0% rather than 100%.
    /// </summary>
    public static int Percent(int completedCount, int totalCount)
    {
        if (totalCount <= 0 || completedCount <= 0)
        {
            return 0;
        }

        if (completedCount >= totalCount)
        {
            return 100;
        }

        return (int)((long)completedCount * 100 / totalCount);
    }
}
