using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>A ring with a knob that is turned by dragging round its middle. The ring shows the direction it is given and keeps none of its own.</summary>
internal static class Dial
{
    private const int Ticks = 24;

    /// <summary>
    /// Whether it is held. <paramref name="turned"/> is how far the mouse went round the middle in this frame, <paramref name="facing"/> where the
    /// knob is: both in radians, clockwise from the top.
    /// </summary>
    public static bool Draw(string id, float size, float facing, out float turned)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var thumb = 9 * scale;
        var ring = size / 2 - thumb - 3 * scale;
        ImGui.InvisibleButton(id, new Vector2(size));
        var item = ImGuiP.GetItemID();
        var (hovered, held) = (ImGui.IsItemHovered(), ImGui.IsItemActive());
        var centre = (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) / 2;

        turned = 0;
        var io = ImGui.GetIO();
        var (now, before) = (io.MousePos - centre, io.MousePos - io.MouseDelta - centre);
        // In the middle there is no angle to speak of.
        if (held && !ImGui.IsItemActivated() && now.Length() > 5 * scale && before.Length() > 5 * scale)
            turned = MathF.IEEERemainder(Angle(now) - Angle(before), MathF.Tau);
        var lit = Motion.To(Motion.Id(item, 1), held ? 1 : hovered ? .5f : 0, .06f);

        var draw = ImGui.GetWindowDrawList();
        Paint.GradientCircle(draw, centre, ring, Paint.Mix(palette.Frame, Paint.Violet, .18f + .08f * lit), Paint.Mix(palette.Frame, Paint.Pink, .10f + .06f * lit));
        draw.AddCircle(centre, ring, ImGui.GetColorU32(Paint.Fade(Paint.Mix(Paint.Pink, Paint.Violet, .5f), .45f + .35f * lit)), 0, 2.5f * scale);
        for (var i = 0; i < Ticks; i++)
        {
            var out1 = Towards(MathF.Tau * i / Ticks);
            var quarter = i % (Ticks / 4) == 0;
            draw.AddLine(centre + out1 * (ring - 4 * scale), centre + out1 * (ring - (quarter ? 10 : 7) * scale), ImGui.GetColorU32(new Vector4(1, 1, 1, quarter ? .35f : .14f)), quarter ? 1.5f * scale : 1);
        }
        var knob = centre + Towards(facing) * ring;
        // Someone from above, looking to the knob.
        draw.AddLine(centre, centre + Towards(facing) * (ring - 13 * scale), ImGui.GetColorU32(Paint.Fade(Paint.Violet, .55f)), 2.5f * scale);
        Hearts.Draw(draw, centre, 13 * scale, Paint.Pink, facing + MathF.PI);
        Paint.Knob(draw, knob, thumb * (1 + .1f * lit), Paint.Violet, lit);
        return held;

        static float Angle(Vector2 from) => MathF.Atan2(from.X, -from.Y);
        static Vector2 Towards(float angle) => new(MathF.Sin(angle), -MathF.Cos(angle));
    }
}
