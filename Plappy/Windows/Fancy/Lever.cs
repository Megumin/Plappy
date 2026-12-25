using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>The <see cref="JogPad"/> for one direction: an upright track whose knob goes with a drag from the middle and springs back.</summary>
internal static class Lever
{
    /// <summary>Whether it is held. The push is -1 to 1 upwards, and nothing while it isn't.</summary>
    public static bool Draw(string id, Vector2 size, out float push)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var thumb = Math.Min(12 * scale, size.X / 2 - 2 * scale);
        var reach = size.Y / 2 - thumb - 6 * scale;
        ImGui.InvisibleButton(id, size);
        var item = ImGuiP.GetItemID();
        var (hovered, held) = (ImGui.IsItemHovered(), ImGui.IsItemActive());
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var centre = new Vector2(MathF.Round((min.X + max.X) / 2), (min.Y + max.Y) / 2);

        var at = held ? Math.Clamp(ImGui.GetMouseDragDelta(ImGuiMouseButton.Left, 0).Y / reach, -1, 1) : 0;
        push = -at;
        if (held)
            Motion.Set(Motion.Id(item, 1), at);
        else
            at = Math.Clamp(Motion.Spring(Motion.Id(item, 1), 0), -1, 1);
        var lit = Motion.To(Motion.Id(item, 2), held ? 1 : hovered ? .5f : 0, .06f);

        var draw = ImGui.GetWindowDrawList();
        var half = MathF.Round(5 * scale);
        var (top, bottom) = (new Vector2(centre.X - half, min.Y), new Vector2(centre.X + half, max.Y));
        Paint.GradientRect(draw, top, bottom, Paint.Mix(palette.Frame, Paint.Violet, .30f + .15f * lit), Paint.Mix(palette.Frame, Paint.Pink, .22f + .12f * lit), half, down: true);
        draw.AddRect(top, bottom, ImGui.GetColorU32(Paint.Fade(Paint.Pink, .25f + .35f * lit)), half, ImDrawFlags.None, 1);
        for (var i = -2; i <= 2; i++)
        {
            var y = MathF.Round(centre.Y + reach * i / 2) + .5f;
            var wide = (i == 0 ? 10 : 7) * scale;
            draw.AddLine(new Vector2(centre.X - wide, y), new Vector2(centre.X + wide, y), ImGui.GetColorU32(new Vector4(1, 1, 1, i == 0 ? .22f : .10f)), 1);
        }
        Paint.Knob(draw, new Vector2(centre.X, centre.Y + at * reach), thumb * (1 + .08f * lit), Paint.Mix(Paint.Pink, Paint.Violet, MathF.Abs(at)), lit);
        return held;
    }
}
