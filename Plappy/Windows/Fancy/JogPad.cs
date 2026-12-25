using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>A square whose thumb goes with a drag from the middle and springs back: the further it is pushed, the faster something should go.</summary>
internal static class JogPad
{
    /// <summary>Whether it is held. The push goes to the right and up and is at most 1 long, in the corners too; it is nothing while it isn't held.</summary>
    public static bool Draw(string id, float size, out Vector2 push)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var thumb = 13 * scale;
        var reach = size / 2 - thumb - 6 * scale;
        ImGui.InvisibleButton(id, new Vector2(size));
        var item = ImGuiP.GetItemID();
        var (hovered, held) = (ImGui.IsItemHovered(), ImGui.IsItemActive());
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var centre = (min + max) / 2;

        // Counted from where the press was, so it never begins with a jump.
        var at = held ? ImGui.GetMouseDragDelta(ImGuiMouseButton.Left, 0) / reach : Vector2.Zero;
        at /= Math.Max(1, at.Length());
        push = at with { Y = -at.Y };
        if (held)
        {
            Motion.Set(Motion.Id(item, 1), at.X);
            Motion.Set(Motion.Id(item, 2), at.Y);
        }
        else
            at = Vector2.Clamp(new Vector2(Motion.Spring(Motion.Id(item, 1), 0), Motion.Spring(Motion.Id(item, 2), 0)), -Vector2.One, Vector2.One);
        var lit = Motion.To(Motion.Id(item, 3), held ? 1 : hovered ? .5f : 0, .06f);

        var draw = ImGui.GetWindowDrawList();
        var rounding = 14 * scale;
        Paint.GradientRect(draw, min, max, Paint.Mix(palette.Frame, Paint.Violet, .16f + .08f * lit), Paint.Mix(palette.Frame, Paint.Pink, .10f + .06f * lit), rounding, down: true);
        var line = ImGui.GetColorU32(new Vector4(1, 1, 1, .06f));
        draw.AddLine(new Vector2(centre.X, min.Y + rounding), new Vector2(centre.X, max.Y - rounding), line, 1);
        draw.AddLine(new Vector2(min.X + rounding, centre.Y), new Vector2(max.X - rounding, centre.Y), line, 1);
        draw.AddCircle(centre, reach * .5f, line, 0, 1);
        draw.AddCircle(centre, reach, line, 0, 1);
        draw.AddRect(min, max, ImGui.GetColorU32(Paint.Fade(Paint.Pink, .25f + .35f * lit)), rounding, ImDrawFlags.None, 1);
        Arrow(new Vector2(0, -1), -at.Y);
        Arrow(new Vector2(0, 1), at.Y);
        Arrow(new Vector2(-1, 0), -at.X);
        Arrow(new Vector2(1, 0), at.X);

        var knob = centre + at * reach;
        var far = Math.Min(1, at.Length());
        var colour = Paint.Mix(Paint.Pink, Paint.Violet, far);
        draw.AddLine(centre, knob, ImGui.GetColorU32(Paint.Fade(colour, .5f * far)), 4 * scale);
        Paint.Knob(draw, knob, thumb * (1 + .08f * lit), colour, lit);
        Hearts.Draw(draw, knob, thumb * 1.05f, new Vector4(1, 1, 1, .95f));
        return held;

        // Towards one side, brighter the more it is pushed there.
        void Arrow(Vector2 to, float pushed)
        {
            var tip = centre + to * (size / 2 - 5 * scale);
            var side = new Vector2(-to.Y, to.X) * 4 * scale;
            var back = tip - to * 5 * scale;
            // Clockwise, or its edge isn't smooth.
            draw.AddTriangleFilled(tip, back + side, back - side, ImGui.GetColorU32(Paint.Fade(Paint.Mix(palette.Muted, Paint.Pink, pushed), .5f + .5f * Math.Max(0, pushed))));
        }
    }
}
