namespace FourLingo.UI;

public enum ButtonVariant
{
    Primary,
    Secondary,
    Ghost,
    Danger
}

/// <summary>Единая шкала размеров для кнопок и полей: высота контролов совпадает.</summary>
public enum ControlSize
{
    Small,
    Medium,
    Large
}

/// <summary>Состояние модуля на карте курса.</summary>
public enum LessonStatus
{
    Default,
    Completed,
    Available,
    Locked
}

public enum BadgeVariant
{
    Neutral,
    Brand,
    Success,
    Warning,
    Danger,
    Info
}

public enum AlertVariant
{
    Info,
    Success,
    Warning,
    Danger
}
