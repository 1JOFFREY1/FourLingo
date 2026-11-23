namespace FourLingo.Web;

public static class CefrLevel
{
    private static readonly string[] Codes = ["A1", "A2", "B1", "B2", "C1"];

    /// <summary>Соответствие level → CEFR: docs/API_AUTH.md §4.8, docs/API_CONTENT.md §3.1.</summary>
    public static string Code(int level) =>
        level >= 1 && level <= Codes.Length ? Codes[level - 1] : $"Уровень {level}";
}
