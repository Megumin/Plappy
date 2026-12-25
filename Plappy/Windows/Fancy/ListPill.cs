using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>A row of a list to pick from, as a pill as wide as what is left of the line. The picked one has the gradient.</summary>
internal static class ListPill
{
    // The pill stays this far inside its item, so the list's edge doesn't cut the glow off.
    private const float Room = 3;

    /// <summary>True when it was clicked.</summary>
    public static bool Draw(string id, string label, FontAwesomeIcon icon, bool on)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var clicked = ImGui.InvisibleButton(id, new Vector2(Math.Max(1, ImGui.GetContentRegionAvail().X), ImGui.GetFrameHeight()));
        var item = ImGuiP.GetItemID();
        var full = Motion.To(Motion.Id(item, 1), on ? 1 : 0, .05f);
        var lit = Motion.To(Motion.Id(item, 2), ImGui.IsItemHovered() ? 1 : 0, .05f);
        var (min, max) = (ImGui.GetItemRectMin() + new Vector2(Room * scale, 0), ImGui.GetItemRectMax() - new Vector2(Room * scale, 0));
        var rounding = (max.Y - min.Y) / 2;
        var draw = ImGui.GetWindowDrawList();
        if (lit > 0)
            Paint.GradientRect(draw, min, max, Paint.Fade(Paint.Pink, .20f * lit), Paint.Fade(Paint.Violet, .12f * lit), rounding);
        if (full > 0)
        {
            Paint.Glow(draw, min, max, Paint.Fade(Paint.Pink, .18f * full), rounding, Room * scale);
            Paint.GradientRect(draw, min, max, Paint.Fade(Paint.Pink, full), Paint.Fade(Paint.Violet, full), rounding);
            draw.AddRect(min, max, ImGui.GetColorU32(new Vector4(1, 1, 1, .2f * full)), rounding, ImDrawFlags.None, 1);
        }
        var ink = Paint.Ink(Paint.Mix(Paint.Pink, Paint.Violet, .5f));
        Paint.Icon(draw, icon, new Vector2(min.X + 17 * scale, (min.Y + max.Y) / 2), Paint.Mix(Paint.Mix(palette.Muted, Paint.Pink, .35f + .5f * lit), ink, full));
        var colour = Paint.Mix(palette.Text, ink, full);
        var left = min.X + 32 * scale;
        Paint.CutText(draw, new Vector2(left, MathF.Round((min.Y + max.Y - ImGui.GetTextLineHeight()) / 2)), Math.Max(1, max.X - 8 * scale - left), label, colour, colour);
        return clicked;
    }
}
