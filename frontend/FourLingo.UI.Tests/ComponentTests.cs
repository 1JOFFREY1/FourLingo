using Bunit;
using FourLingo.UI;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace FourLingo.UI.Tests;

public sealed class ComponentTests : BunitContext
{
    [Fact]
    public void LoadingButton_DisablesAndAnnouncesBusyState()
    {
        var cut = Render<Button>(parameters => parameters
            .Add(component => component.IsLoading, true)
            .Add(component => component.ChildContent, builder => builder.AddContent(0, "Сохраняем")));

        var button = cut.Find("button");
        Assert.True(button.HasAttribute("disabled"));
        Assert.Equal("true", button.GetAttribute("aria-busy"));
        Assert.Contains("fl-spinner", cut.Markup);
    }

    [Fact]
    public void TextField_ErrorIsLinkedToItsInput()
    {
        var cut = Render<TextField>(parameters => parameters
            .Add(component => component.Label, "Email")
            .Add(component => component.ErrorText, "Проверьте адрес"));

        var input = cut.Find("input");
        var messageId = input.GetAttribute("aria-describedby");

        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.False(string.IsNullOrWhiteSpace(messageId));
        Assert.Equal("alert", cut.Find($"#{messageId}").GetAttribute("role"));
    }

    [Fact]
    public void PasswordInput_PreservesPasswordTypeAndAutocomplete()
    {
        var cut = Render<PasswordInput>(parameters => parameters
            .Add(component => component.Label, "Пароль")
            .AddUnmatched("autocomplete", "new-password"));

        Assert.Equal("password", cut.Find("input").GetAttribute("type"));
        Assert.Equal("new-password", cut.Find("input").GetAttribute("autocomplete"));
    }

    [Fact]
    public void ProgressBar_ClampsValueToItsMaximum()
    {
        var cut = Render<ProgressBar>(parameters => parameters
            .Add(component => component.Label, "Дневная цель")
            .Add(component => component.Value, 120)
            .Add(component => component.Max, 100));

        Assert.Equal("100", cut.Find("[role=progressbar]").GetAttribute("aria-valuenow"));
        Assert.Contains("width: 100%", cut.Markup);
    }

    [Fact]
    public void DangerAlert_UsesAssertiveAnnouncement()
    {
        var cut = Render<Alert>(parameters => parameters
            .Add(component => component.Variant, AlertVariant.Danger)
            .Add(component => component.Message, "Не удалось сохранить"));

        Assert.Equal("alert", cut.Find(".fl-alert").GetAttribute("role"));
        Assert.Equal("assertive", cut.Find(".fl-alert").GetAttribute("aria-live"));
    }

    [Fact]
    public void EmptyState_ExposesStatusAndDescription()
    {
        var cut = Render<EmptyState>(parameters => parameters
            .Add(component => component.Title, "Нет уроков")
            .Add(component => component.Description, "Новые уроки появятся позже."));

        Assert.Equal("status", cut.Find(".fl-empty-state").GetAttribute("role"));
        Assert.Contains("Новые уроки появятся позже.", cut.Markup);
    }

    [Fact]
    public void EmptyState_PrefersIconContentOverTextIcon()
    {
        var cut = Render<EmptyState>(parameters => parameters
            .Add(component => component.Title, "Нет уроков")
            .Add(component => component.Icon, "Aa")
            .Add(component => component.IconContent, builder => builder.AddMarkupContent(0, "<svg data-test=\"icon\"></svg>")));

        Assert.NotNull(cut.Find(".fl-empty-state__icon svg[data-test=icon]"));
        Assert.DoesNotContain("Aa", cut.Find(".fl-empty-state__icon").TextContent);
    }

    [Fact]
    public void Avatar_HandlesEmptyAndSingleLetterNames()
    {
        var empty = Render<Avatar>();
        Assert.Equal("Аватар", empty.Find(".fl-avatar").GetAttribute("aria-label"));
        Assert.Equal(string.Empty, empty.Find(".fl-avatar").TextContent.Trim());

        var single = Render<Avatar>(parameters => parameters.Add(component => component.Name, "А"));
        Assert.Equal("А", single.Find(".fl-avatar").TextContent.Trim());
    }

    [Fact]
    public void Avatar_ImageDoesNotRequireName()
    {
        var cut = Render<Avatar>(parameters => parameters.Add(component => component.ImageUrl, "/avatar.png"));

        Assert.Equal("/avatar.png", cut.Find("img").GetAttribute("src"));
        Assert.Equal("Аватар", cut.Find(".fl-avatar").GetAttribute("aria-label"));
    }

    [Fact]
    public void TextField_WithoutMessagesDoesNotRenderEmptyParagraph()
    {
        var cut = Render<TextField>(parameters => parameters.Add(component => component.Label, "Email"));

        Assert.Empty(cut.FindAll(".fl-text-field__message"));
        Assert.Null(cut.Find("input").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void IdleButton_DoesNotAnnounceBusyState()
    {
        var cut = Render<Button>(parameters => parameters
            .Add(component => component.ChildContent, builder => builder.AddContent(0, "Сохранить")));

        Assert.False(cut.Find("button").HasAttribute("aria-busy"));
    }

    [Fact]
    public void ProgressBar_UsesTheSameRoundedPercentForTextAndWidth()
    {
        var cut = Render<ProgressBar>(parameters => parameters
            .Add(component => component.Label, "Дневная цель")
            .Add(component => component.Value, 99.6)
            .Add(component => component.ShowValue, true));

        var fill = cut.Find(".fl-progress__fill");
        Assert.Contains("width: 99.6%", fill.GetAttribute("style"));
        Assert.Equal("99.6%", cut.Find(".fl-progress__value").TextContent);
        Assert.Equal("99.6%", cut.Find("[role=progressbar]").GetAttribute("aria-valuetext"));
    }

    [Fact]
    public void ProgressBar_ZeroMaxDoesNotDivideByZero()
    {
        var cut = Render<ProgressBar>(parameters => parameters
            .Add(component => component.Label, "Урок")
            .Add(component => component.Value, 0)
            .Add(component => component.Max, 0)
            .Add(component => component.ShowValue, true));

        Assert.Equal("0%", cut.Find(".fl-progress__value").TextContent);
        Assert.Contains("width: 0%", cut.Find(".fl-progress__fill").GetAttribute("style"));
        Assert.Equal("0%", cut.Find("[role=progressbar]").GetAttribute("aria-valuetext"));
    }

    [Fact]
    public void Dialog_LinksDescriptionAndClosesOnBackdropClick()
    {
        var closed = false;
        var cut = Render<Dialog>(parameters => parameters
            .Add(component => component.Title, "Удалить прогресс")
            .Add(component => component.Description, "Действие необратимо.")
            .Add(component => component.OnClose, () => closed = true));

        var dialog = cut.Find("section.fl-dialog");
        var descriptionId = dialog.GetAttribute("aria-describedby");

        Assert.False(string.IsNullOrWhiteSpace(descriptionId));
        Assert.Equal("Действие необратимо.", cut.Find($"#{descriptionId}").TextContent);

        cut.Find(".fl-dialog-backdrop").Click();
        Assert.True(closed);
    }

    [Fact]
    public void Dialog_WithoutDescriptionDoesNotReferenceMissingElement()
    {
        var cut = Render<Dialog>(parameters => parameters
            .Add(component => component.Title, "Настройки"));

        Assert.False(cut.Find("section.fl-dialog").HasAttribute("aria-describedby"));
    }

    [Fact]
    public void Card_AppliesToneClass()
    {
        var cut = Render<Card>(parameters => parameters
            .Add(component => component.Title, "Животные")
            .Add(component => component.Tone, CardTone.Success));

        Assert.Contains("fl-card--success", cut.Find(".fl-card").ClassList);
    }

    [Fact]
    public void Toast_IsAnnouncedByItsOwnPoliteRegion()
    {
        var cut = Render<Toast>(parameters => parameters
            .Add(component => component.IsVisible, true)
            .Add(component => component.AutoHideAfter, 0)
            .Add(component => component.Title, "Сохранено")
            .Add(component => component.Message, "Прогресс обновлён."));

        var region = cut.Find(".fl-toast-region");
        Assert.Equal("status", region.GetAttribute("role"));
        Assert.Equal("polite", region.GetAttribute("aria-live"));

        var alert = cut.Find(".fl-alert");
        Assert.False(alert.HasAttribute("role"));
        Assert.False(alert.HasAttribute("aria-live"));
    }

    [Fact]
    public void InputAndTextarea_ForwardCommonAttributes()
    {
        var input = Render<Input>(parameters => parameters
            .Add(component => component.Label, "Email")
            .AddUnmatched("autocomplete", "email"));

        Assert.Equal("email", input.Find("input").GetAttribute("autocomplete"));

        var textarea = Render<Textarea>(parameters => parameters
            .Add(component => component.Label, "Ответ")
            .Add(component => component.Rows, 5));

        Assert.Equal("5", textarea.Find("textarea").GetAttribute("rows"));
    }
}
