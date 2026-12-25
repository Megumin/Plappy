using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>The one button of a view that matters: a glowing pill with a heart that beats while the mouse is on it.</summary>
internal static class BigButton
{
    /// <summary>
    /// True when it was clicked. A width of 0 fits the label, a negative one takes what is left of the line. It is the last item afterwards, so a
    /// tooltip can follow.
    /// </summary>
    public static bool Draw(string id, string label, FontAwesomeIcon icon, bool enabled = true, float width = 0)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        // The pill stays this far inside its item, so the window's edge doesn't cut the glow off.
        var room = 6 * scale;
        var height = MathF.Round(ImGui.GetFrameHeight() * 1.4f);
        var gap = 7 * scale;
        var glyph = Paint.IconSize(icon).X;
        var content = glyph + gap + ImGui.CalcTextSize(label).X;
        // The heart's place, and as much on the other side.
        var natural = content + 2 * (height + room);
        bool clicked;
        using (Ui.Disabled(!enabled))
            clicked = ImGui.InvisibleButton(id, new Vector2(width < 0 ? Math.Max(1, ImGui.GetContentRegionAvail().X) : Math.Max(natural, width), height + 2 * room));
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

        var lit = Motion.To(Motion.Id(item, 1), hovered ? 1 : 0, .07f);
        Paint.Glow(draw, min, max, Paint.Fade(Paint.Mix(Paint.Pink, Paint.Violet, .4f), .14f + .36f * lit), rounding, room + 5 * scale * lit);
        var shade = pressed ? new Vector4(0, 0, 0, 1) : Vector4.One;
        var by = pressed ? .16f : .10f * lit;
        Paint.GradientRect(draw, min, max, Paint.Mix(Paint.Pink, shade, by), Paint.Mix(Paint.Violet, shade, by), rounding);
        // Light from above.
        Paint.GradientRect(draw, min + new Vector2(scale), new Vector2(max.X - scale, centre.Y), new Vector4(1, 1, 1, .22f), new Vector4(1, 1, 1, .02f), rounding, down: true, ImDrawFlags.RoundCornersTop);
        draw.AddRect(min, max, ImGui.GetColorU32(new Vector4(1, 1, 1, .18f + .14f * lit)), rounding, ImDrawFlags.None, 1);
        Content(palette.OnAccent);
        var beat = Motion.Beat(Motion.Id(item, 2), hovered ? 1.3f : 0) * lit;
        Hearts.Draw(draw, new Vector2(max.X - rounding - 2 * scale, centre.Y), rounding * (.85f + .25f * beat), Paint.Fade(palette.OnAccent, .35f + .5f * lit));
        return clicked;

        void Content(Vector4 colour)
        {
            var left = centre.X - content / 2;
            Paint.Icon(draw, icon, new Vector2(left + glyph / 2, centre.Y), colour);
            draw.AddText(new Vector2(left + glyph + gap, centre.Y - ImGui.GetTextLineHeight() / 2), ImGui.GetColorU32(colour), label);
        }
    }
}
