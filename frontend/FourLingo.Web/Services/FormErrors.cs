namespace FourLingo.Web.Services;

/// <summary>Ошибки полей формы: из клиентской проверки и из ProblemDetails сервера.</summary>
public sealed class FormErrors
{
    private readonly Dictionary<string, string> _messages = new(StringComparer.OrdinalIgnoreCase);

    public string? this[string field] => _messages.GetValueOrDefault(field);

    public bool HasErrors => _messages.Count > 0;

    public void Clear() => _messages.Clear();

    public void Set(string field, string message) => _messages[field] = message;

    public void Apply(ApiException exception)
    {
        foreach (var (field, messages) in exception.Errors)
        {
            if (messages.Length > 0)
            {
                _messages[field] = string.Join(" ", messages);
            }
        }
    }
}
