using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>A small pill that is on or off, and a pair of them as one switch.</summary>
internal static class Chip
{
    /// <summary>
    /// True when it was clicked. A size of 0 fits the label and the line. On, it is filled from one colour to the other. With an icon and no
    /// label it is an icon button.
    /// </summary>
    public static bool Draw(string id, string label, bool on, bool enabled = true, Vector2 size = default, Vector4? from = null, Vector4? to = null, FontAwesomeIcon? icon = null)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var text = ImGui.CalcTextSize(label);
        var glyph = icon is { } shown ? Paint.IconSize(shown).X : 0;
        var content = text.X + glyph + (glyph > 0 && label.Length > 0 ? 6 * scale : 0);
        size = new Vector2(size.X > 0 ? size.X : content + 22 * scale, size.Y > 0 ? size.Y : ImGui.GetFrameHeight());
        bool clicked;
        using (Ui.Disabled(!enabled))
            clicked = ImGui.InvisibleButton(id, size);
        var item = ImGuiP.GetItemID();
        var hovered = enabled && ImGui.IsItemHovered();
        var full = Motion.To(Motion.Id(item, 1), on ? 1 : 0, .05f);
        var lit = Motion.To(Motion.Id(item, 2), hovered ? 1 : 0, .05f);
        var (first, last) = (from ?? Paint.Pink, to ?? Paint.Violet);
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var rounding = Math.Min(size.Y / 2, 12 * scale);
        var alpha = enabled ? 1 : .3f;

        var draw = ImGui.GetWindowDrawList();
        if (full > 0 && enabled)
            Paint.Glow(draw, min, max, Paint.Fade(first, .20f * full), rounding, 5 * scale);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Paint.Fade(Paint.Mix(palette.Control, first, .10f + .14f * lit), alpha)), rounding);
        if (full > 0)
            Paint.GradientRect(draw, min, max, Paint.Fade(first, full * alpha), Paint.Fade(last, full * alpha), rounding);
        draw.AddRect(min, max, ImGui.GetColorU32(new Vector4(1, 1, 1, (.08f + .14f * Math.Max(lit, full)) * alpha)), rounding, ImDrawFlags.None, 1);

        var ink = enabled ? Paint.Mix(palette.Text, Paint.Ink(Paint.Mix(first, last, .5f)), full) : palette.Disabled;
        var left = Math.Max(min.X + 4 * scale, (min.X + max.X - content) / 2);
        if (icon is { } drawn)
            Paint.Icon(draw, drawn, new Vector2(left + glyph / 2, (min.Y + max.Y) / 2), ink);
        if (label.Length > 0)
            Paint.CutText(draw, new Vector2(MathF.Round(left + content - text.X), MathF.Round((min.Y + max.Y - text.Y) / 2)), Math.Max(1, max.X - 4 * scale - left - content + text.X), label, ink, ink);
        return clicked;
    }

    /// <summary>The width one that fits its label takes.</summary>
    public static float Width(string label, FontAwesomeIcon? icon = null) =>
        ImGui.CalcTextSize(label).X + 22 * Theme.Current.Metrics.Scale + (icon is { } shown ? Paint.IconSize(shown).X + 6 * Theme.Current.Metrics.Scale : 0);

    /// <summary>Two choices side by side as wide as the item width, with a pill that slides to the one that is on. True when it flipped.</summary>
    public static bool Switch(string id, ref bool second, string one, string other, Vector4 oneColour, Vector4 otherColour, bool enabled = true)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var size = new Vector2(MathF.Floor(Math.Max(1, ImGui.CalcItemWidth())), ImGui.GetFrameHeight());
        bool clicked;
        using (Ui.Disabled(!enabled))
            clicked = ImGui.InvisibleButton(id, size);
        if (clicked)
            second = !second;
        var item = ImGuiP.GetItemID();
        var lit = Motion.To(Motion.Id(item, 1), enabled && ImGui.IsItemHovered() ? 1 : 0, .05f);
        var alpha = enabled ? 1 : .3f;
        var at = Math.Clamp(Motion.Spring(Motion.Id(item, 2), second ? 1 : 0), -.02f, 1.02f);
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var (rounding, half) = (size.Y / 2, size.X / 2);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(palette.Frame), rounding);
        draw.AddRect(min, max, ImGui.GetColorU32(new Vector4(1, 1, 1, .08f + .1f * lit)), rounding, ImDrawFlags.None, 1);
        var colour = Paint.Mix(oneColour, otherColour, at);
        var left = min.X + half * at;
        var (from, to) = (new Vector2(left, min.Y) + new Vector2(2 * scale), new Vector2(left + half, max.Y) - new Vector2(2 * scale));
        if (enabled)
            Paint.Glow(draw, from, to, Paint.Fade(colour, .25f + .2f * lit), rounding, 4 * scale);
        Paint.GradientRect(draw, from, to, Paint.Fade(Paint.Mix(colour, Vector4.One, .14f), alpha), Paint.Fade(colour, alpha), rounding, down: true);
        Text(one, min.X + half / 2, 1 - at);
        Text(other, max.X - half / 2, at);
        return clicked;

        void Text(string label, float centre, float on) => draw.AddText(new Vector2(MathF.Round(centre - ImGui.CalcTextSize(label).X / 2), MathF.Round((min.Y + max.Y - ImGui.GetTextLineHeight()) / 2)),
            ImGui.GetColorU32(enabled ? Paint.Mix(palette.Muted, Paint.Ink(colour), on) : palette.Disabled), label);
    }
}
