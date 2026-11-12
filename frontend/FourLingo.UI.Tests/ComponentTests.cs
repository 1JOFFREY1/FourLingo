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
}
