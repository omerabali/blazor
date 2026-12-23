using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace KuaforRandevu.Components.Shared;

/// <summary>EditForm içinde 30 dakikalık adımlarla saat seçtiren açılır liste (09:00–19:00).</summary>
public sealed class TimeSelect : InputBase<TimeOnly>
{
    [Parameter] public TimeOnly From { get; set; } = new(9, 0);
    [Parameter] public TimeOnly To { get; set; } = new(19, 0);
    [Parameter] public int StepMinutes { get; set; } = 30;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "select");
        builder.AddMultipleAttributes(1, AdditionalAttributes);
        builder.AddAttribute(2, "class", CssClass);
        builder.AddAttribute(3, "value", CurrentValueAsString);
        builder.AddAttribute(4, "onchange", EventCallback.Factory.CreateBinder<string?>(
            this, value => CurrentValueAsString = value, CurrentValueAsString));
        builder.SetUpdatesAttributeName("value");

        var count = (int)((To - From).TotalMinutes / StepMinutes);
        for (var index = 0; index <= count; index++)
        {
            var time = From.AddMinutes(index * StepMinutes);
            var text = FormatValueAsString(time);
            builder.OpenElement(5, "option");
            builder.AddAttribute(6, "value", text);
            builder.AddContent(7, text);
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    protected override string FormatValueAsString(TimeOnly value) =>
        value.ToString("HH:mm", CultureInfo.InvariantCulture);

    protected override bool TryParseValueFromString(string? value, out TimeOnly result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
        {
            validationErrorMessage = null;
            return true;
        }

        validationErrorMessage = "Geçerli bir saat seçin.";
        return false;
    }
}
