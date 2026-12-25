using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>The name of a section that isn't a card, and a line between two parts of one that is.</summary>
internal static class Heading
{
    /// <summary>A small heart, the name in the heading font, and a line that fades out towards the end.</summary>
    public static void Draw(string text)
    {
        var scale = Theme.Current.Metrics.Scale;
        var draw = ImGui.GetWindowDrawList();
        var at = ImGui.GetCursorScreenPos();
        var wide = Math.Max(1, ImGui.GetContentRegionAvail().X);
        using var font = Fonts.Title();
        var height = ImGui.GetTextLineHeight();
        var middle = MathF.Round(at.Y + height / 2);
        var left = at.X + 19 * scale;
        Hearts.Draw(draw, new Vector2(at.X + 8 * scale, middle + scale), 12 * scale, Paint.Pink);
        Paint.GradientText(draw, new Vector2(left, at.Y), text, Paint.Pink, Paint.Violet);
        left += ImGui.CalcTextSize(text).X + 9 * scale;
        if (left < at.X + wide)
            Paint.GradientRect(draw, new Vector2(left, middle), new Vector2(at.X + wide, middle + MathF.Max(1, scale)), Paint.Fade(Paint.Violet, .45f), Paint.Fade(Paint.Violet, 0), 0);
        ImGui.Dummy(new Vector2(1, height));
    }

    /// <summary>A thin line as wide as the space left, also in a card, where ImGui's own goes on to the window's edge.</summary>
    public static void Rule()
    {
        var scale = Theme.Current.Metrics.Scale;
        var at = ImGui.GetCursorScreenPos();
        var wide = Math.Max(1, ImGui.GetContentRegionAvail().X);
        ImGui.Dummy(new Vector2(1, 5 * scale));
        var y = MathF.Round(at.Y + 2 * scale);
        Paint.GradientRect(ImGui.GetWindowDrawList(), new Vector2(at.X, y), new Vector2(at.X + wide, y + MathF.Max(1, scale)), Paint.Fade(Paint.Pink, .35f), Paint.Fade(Paint.Violet, .08f), 0);
    }
}
