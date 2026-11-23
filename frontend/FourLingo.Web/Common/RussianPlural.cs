namespace FourLingo.Web;

public static class RussianPlural
{
    /// <summary>«1 урок», «2 урока», «5 уроков».</summary>
    public static string Format(int count, string one, string few, string many)
    {
        var lastTwo = Math.Abs(count) % 100;
        var last = lastTwo % 10;

        if (lastTwo is >= 11 and <= 14)
        {
            return $"{count} {many}";
        }

        return last switch
        {
            1 => $"{count} {one}",
            2 or 3 or 4 => $"{count} {few}",
            _ => $"{count} {many}"
        };
    }
}
