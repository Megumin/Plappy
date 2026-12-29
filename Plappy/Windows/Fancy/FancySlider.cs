using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>A track that fills up to a glowing knob, for a value where 1 is shown as 100 %. While it is dragged, the value is in a bubble above the knob.</summary>
internal static class FancySlider
{
    // Within this it catches at 100 %.
    private const float Catch = .03f, Normal = 1;

    private static readonly string?[] Percents = new string?[1001];

    /// <summary>A value as text, 0 to 1000 %. Each is made once.</summary>
    public static string Percent(float value)
    {
        var whole = Math.Clamp((int)MathF.Round(value * 100), 0, Percents.Length - 1);
        return Percents[whole] ??= $"{whole} %";
    }

    /// <summary>
    /// True in each frame the value changed: dragged in whole percents, or reset with a right-click. The item width sets its length.
    /// A small one is for a row with other things and has no bubble. It is the last item afterwards, so <c>IsItemActive</c> tells whether it is dragged.
    /// </summary>
    public static bool Draw(string id, ref float value, float min, float max, bool enabled = true, bool small = false, Vector4? from = null, Vector4? to = null,
        float reset = Normal)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var (radius, half) = small ? (7 * scale, MathF.Round(3 * scale)) : (10 * scale, MathF.Round(5 * scale));
        // Room for the glow, and for the knob as it grows.
        var room = 5 * scale;
        var width = Math.Max(8 * radius, ImGui.CalcItemWidth());
        using (Ui.Disabled(!enabled))
            ImGui.InvisibleButton(id, new Vector2(width, Math.Max(ImGui.GetFrameHeight(), 2 * (radius + 3 * scale))));
        var item = ImGuiP.GetItemID();
        var (hovered, held) = (enabled && ImGui.IsItemHovered(), enabled && ImGui.IsItemActive());
        var (rectMin, rectMax) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var (left, right) = (MathF.Round(rectMin.X + room), MathF.Round(rectMax.X - room));
        var (first, last) = (left + radius, right - radius);
        var y = MathF.Round((rectMin.Y + rectMax.Y) / 2);

        var next = value;
        if (held)
        {
            next = MathF.Round((min + Math.Clamp((ImGui.GetIO().MousePos.X - first) / (last - first), 0, 1) * (max - min)) * 100) / 100;
            if (Normal > min && Normal < max && MathF.Abs(next - Normal) <= Catch)
                next = Normal;
        }
        else if (enabled && ImGui.IsItemClicked(ImGuiMouseButton.Right))
            next = reset;
        var changed = next != value;
        value = next;

        var place = Motion.Id(item, 1);
        if (held)
            Motion.Set(place, value);
        var shown = held ? value : Motion.To(place, value, .04f);
        var lit = Motion.To(Motion.Id(item, 2), held ? 1 : hovered ? .55f : 0, .06f);
        var (start, end) = (from ?? Paint.Pink, to ?? Paint.Violet);
        var part = Math.Clamp((shown - min) / (max - min), 0, 1);
        var knob = new Vector2(first + (last - first) * part, y);

        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(new Vector2(left, y - half), new Vector2(right, y + half), ImGui.GetColorU32(palette.Frame), half);
        var colour = Paint.Mix(start, end, part);
        if (enabled)
        {
            Paint.Glow(draw, new Vector2(left, y - half), new Vector2(knob.X, y + half), Paint.Fade(colour, .10f + .15f * lit), half, 5 * scale);
            Paint.GradientRect(draw, new Vector2(left, y - half), new Vector2(knob.X, y + half), start, colour, half);
        }
        else
            draw.AddRectFilled(new Vector2(left, y - half), new Vector2(knob.X, y + half), ImGui.GetColorU32(palette.Control), half);
        draw.AddRect(new Vector2(left, y - half), new Vector2(right, y + half), ImGui.GetColorU32(new Vector4(1, 1, 1, .08f)), half, ImDrawFlags.None, 1);
        // Where 100 % is.
        if (Normal > min && Normal < max)
            draw.AddCircleFilled(new Vector2(first + (last - first) * (Normal - min) / (max - min), y), small ? 1.5f * scale : 2 * scale, ImGui.GetColorU32(new Vector4(1, 1, 1, enabled ? .6f : .2f)));
        if (enabled)
            Paint.Knob(draw, knob, radius * (1 + .15f * lit), colour, lit);
        else
            draw.AddCircleFilled(knob, radius, ImGui.GetColorU32(palette.ControlHovered));
        var bubble = small ? 0 : Motion.To(Motion.Id(item, 3), held ? 1 : 0, .04f);
        if (bubble > .01f)
            DrawBubble(draw, knob - new Vector2(0, radius * 1.15f + 6 * scale), Percent(value), colour, bubble);
        return changed;
    }

    /// <summary>The value above the knob; <paramref name="tip"/> is where its corner points.</summary>
    private static void DrawBubble(ImDrawListPtr draw, Vector2 tip, string text, Vector4 colour, float shown)
    {
        var scale = Theme.Current.Metrics.Scale;
        var size = ImGui.CalcTextSize(text) + new Vector2(16, 6) * scale;
        var min = new Vector2(MathF.Round(tip.X - size.X / 2), MathF.Round(tip.Y - 5 * scale - size.Y + (1 - shown) * 6 * scale));
        var max = min + size;
        Paint.Glow(draw, min, max, Paint.Fade(colour, .3f * shown), size.Y / 2, 6 * scale);
        draw.AddTriangleFilled(new Vector2(tip.X - 5 * scale, max.Y - scale), new Vector2(tip.X + 5 * scale, max.Y - scale), new Vector2(tip.X, max.Y + 5 * scale), ImGui.GetColorU32(Paint.Fade(colour, shown)));
        Paint.GradientRect(draw, min, max, Paint.Fade(Paint.Mix(colour, Vector4.One, .18f), shown), Paint.Fade(colour, shown), size.Y / 2, down: true);
        draw.AddText(min + new Vector2(8, 3) * scale, ImGui.GetColorU32(Paint.Fade(Paint.Ink(colour), shown)), text);
    }
}
