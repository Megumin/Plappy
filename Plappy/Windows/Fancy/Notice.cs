using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>A note or a problem as a soft tinted box, as high as its text is when wrapped. It is the last item afterwards, so a tooltip can follow.</summary>
internal static class Notice
{
    public static void Draw(Severity severity, string text)
    {
        var palette = Theme.Current.Palette;
        var (colour, icon) = severity switch
        {
            Severity.Success => (palette.Success, FontAwesomeIcon.CheckCircle),
            Severity.Warning => (palette.Warning, FontAwesomeIcon.ExclamationTriangle),
            Severity.Error => (palette.Error, FontAwesomeIcon.TimesCircle),
            _ => (Paint.Violet, FontAwesomeIcon.InfoCircle),
        };
        Draw(colour, icon, text);
    }

    public static void Draw(Vector4 colour, FontAwesomeIcon icon, string text)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var pad = new Vector2(10, 6) * scale;
        // The icons differ in width: the text begins at the same place beside all of them.
        var beside = 24 * scale;
        var wide = Math.Max(1, ImGui.GetContentRegionAvail().X);
        var wrap = Math.Max(1, wide - 2 * pad.X - beside);
        var size = new Vector2(wide, ImGui.CalcTextSize(text, false, wrap).Y + 2 * pad.Y);
        var min = ImGui.GetCursorScreenPos();
        ImGui.Dummy(size);
        var draw = ImGui.GetWindowDrawList();
        var rounding = 9 * scale;
        Paint.GradientRect(draw, min, min + size, Paint.Fade(colour, .20f), Paint.Fade(colour, .07f), rounding);
        draw.AddRect(min, min + size, ImGui.GetColorU32(Paint.Fade(colour, .28f)), rounding, ImDrawFlags.None, 1);
        Paint.Icon(draw, icon, min + pad + new Vector2(8 * scale, ImGui.GetTextLineHeight() / 2), colour);
        draw.AddText(ImGui.GetFont(), ImGui.GetFontSize(), min + pad + new Vector2(beside, 0), ImGui.GetColorU32(Paint.Mix(palette.Text, colour, .15f)), text, wrap);
    }
}
