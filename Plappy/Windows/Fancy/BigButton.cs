using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;

namespace Plappy.Windows.Fancy;

internal enum Tone
{
    /// <summary>Pink to violet with a heart: the one button of a view that matters.</summary>
    Love,

    /// <summary>For ending something.</summary>
    Rose,
}

/// <summary>A glowing pill. The one for what matters most has a heart that beats while the mouse is on it.</summary>
internal static class BigButton
{
    /// <summary>
    /// True when it was clicked. A width of 0 fits the label, a negative one takes what is left of the line. A small one goes in a row with
    /// others and has no heart. It is the last item afterwards, so a tooltip can follow.
    /// </summary>
    public static bool Draw(string id, string label, FontAwesomeIcon icon, bool enabled = true, float width = 0, Tone tone = Tone.Love, bool small = false)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var room = Room(small);
        var gap = 7 * scale;
        var glyph = Paint.IconSize(icon).X;
        var content = glyph + gap + ImGui.CalcTextSize(label).X;
        var natural = Width(label, icon, tone, small);
        bool clicked;
        using (Ui.Disabled(!enabled))
            clicked = ImGui.InvisibleButton(id, new Vector2(width < 0 ? Math.Max(1, ImGui.GetContentRegionAvail().X) : Math.Max(natural, width), Height(small)));
        var item = ImGuiP.GetItemID();
        var hovered = enabled && ImGui.IsItemHovered();
        var pressed = hovered && ImGui.IsItemActive();

        var draw = ImGui.GetWindowDrawList();
        var inset = new Vector2(pressed ? room + scale : room);
        var min = ImGui.GetItemRectMin() + inset;
        var max = ImGui.GetItemRectMax() - inset;
        var rounding = (max.Y - min.Y) / 2;
        var centre = (min + max) / 2;
        if (!enabled)
        {
            draw.AddRectFilled(min, max, ImGui.GetColorU32(Paint.Fade(palette.Control, .55f)), rounding);
            Content(palette.Disabled);
            return false;
        }

        var (from, to, ink) = tone == Tone.Rose ? (Paint.Rose, Paint.DeepRose, Vector4.One) : (Paint.Pink, Paint.Violet, palette.OnAccent);
        var lit = Motion.To(Motion.Id(item, 1), hovered ? 1 : 0, .07f);
        var glow = tone == Tone.Love && !small ? .14f : 0;
        Paint.Glow(draw, min, max, Paint.Fade(Paint.Mix(from, to, .4f), glow + .36f * lit), rounding, room + 5 * scale * lit);
        var shade = pressed ? new Vector4(0, 0, 0, 1) : Vector4.One;
        var by = pressed ? .16f : .10f * lit;
        Paint.GradientRect(draw, min, max, Paint.Mix(from, shade, by), Paint.Mix(to, shade, by), rounding);
        // Light from above.
        Paint.GradientRect(draw, min + new Vector2(scale), new Vector2(max.X - scale, centre.Y), new Vector4(1, 1, 1, .22f), new Vector4(1, 1, 1, .02f), rounding, down: true, ImDrawFlags.RoundCornersTop);
        draw.AddRect(min, max, ImGui.GetColorU32(new Vector4(1, 1, 1, .18f + .14f * lit)), rounding, ImDrawFlags.None, 1);
        Content(ink);
        if (tone == Tone.Love && !small)
        {
            var beat = Motion.Beat(Motion.Id(item, 2), hovered ? 1.3f : 0) * lit;
            Hearts.Draw(draw, new Vector2(max.X - rounding - 2 * scale, centre.Y), rounding * (.85f + .25f * beat), Paint.Fade(ink, .35f + .5f * lit));
        }
        return clicked;

        void Content(Vector4 colour)
        {
            var left = centre.X - content / 2;
            Paint.Icon(draw, icon, new Vector2(left + glyph / 2, centre.Y), colour);
            draw.AddText(new Vector2(left + glyph + gap, centre.Y - ImGui.GetTextLineHeight() / 2), ImGui.GetColorU32(colour), label);
        }
    }

    /// <summary>The width one that fits its label takes.</summary>
    public static float Width(string label, FontAwesomeIcon icon, Tone tone = Tone.Love, bool small = false)
    {
        // The heart's place, and as much on the other side.
        var side = tone == Tone.Love && !small ? Height(small) : 12 * Theme.Current.Metrics.Scale + Room(small);
        return Paint.IconSize(icon).X + 7 * Theme.Current.Metrics.Scale + ImGui.CalcTextSize(label).X + 2 * side;
    }

    /// <summary>The height, with the room round it for the glow.</summary>
    public static float Height(bool small = false) => MathF.Round(ImGui.GetFrameHeight() * (small ? 1.15f : 1.4f)) + 2 * Room(small);

    // The pill stays this far inside its item, so the window's edge doesn't cut the glow off.
    private static float Room(bool small) => (small ? 3 : 6) * Theme.Current.Metrics.Scale;
}
