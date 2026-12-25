using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>Gradients, glows and icons on a draw list. Every colour is dimmed with the window's opacity, as ImGui's own are.</summary>
internal static class Paint
{
    private const int GlowLayers = 7;

    private static readonly Dictionary<FontAwesomeIcon, string> Glyphs = [];

    /// <summary>Where Plappy's gradients begin: its accent.</summary>
    public static Vector4 Pink => Theme.Current.Palette.Accent;

    /// <summary>Where they end.</summary>
    public static readonly Vector4 Violet = new(.66f, .50f, .97f, 1);

    /// <summary>From one to the other, for what ends something.</summary>
    public static readonly Vector4 Rose = new(.95f, .36f, .47f, 1), DeepRose = new(.76f, .20f, .43f, 1);

    public static Vector4 Mix(Vector4 from, Vector4 to, float part) => Vector4.Lerp(from, to, Math.Clamp(part, 0, 1));

    /// <summary>The colour with its alpha times <paramref name="alpha"/>.</summary>
    public static Vector4 Fade(Vector4 colour, float alpha) => colour with { W = colour.W * alpha };

    /// <summary>A rectangle filled from one colour to the other, left to right, or top to bottom with <paramref name="down"/>.</summary>
    public static void GradientRect(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 from, Vector4 to, float rounding, bool down = false, ImDrawFlags corners = ImDrawFlags.None)
    {
        var start = draw.VtxBuffer.Size;
        draw.AddRectFilled(min, max, uint.MaxValue, rounding, corners);
        Shade(draw, start, min, down ? min with { Y = max.Y } : max with { Y = min.Y }, from, to);
    }

    /// <summary>The outline of a rounded rectangle, from one colour at the top left to the other at the bottom right.</summary>
    public static void GradientFrame(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 from, Vector4 to, float rounding, float thickness)
    {
        var start = draw.VtxBuffer.Size;
        draw.AddRect(min, max, uint.MaxValue, rounding, ImDrawFlags.None, thickness);
        Shade(draw, start, min, max, from, to);
    }

    /// <summary>A circle filled from one colour at the top to the other at the bottom.</summary>
    public static void GradientCircle(ImDrawListPtr draw, Vector2 centre, float radius, Vector4 top, Vector4 bottom)
    {
        var start = draw.VtxBuffer.Size;
        draw.AddCircleFilled(centre, radius, uint.MaxValue);
        Shade(draw, start, centre - new Vector2(0, radius), centre + new Vector2(0, radius), top, bottom);
    }

    /// <summary>Text in the current font, from one colour on the left to the other on the right.</summary>
    public static void GradientText(ImDrawListPtr draw, Vector2 at, string text, Vector4 from, Vector4 to)
    {
        var start = draw.VtxBuffer.Size;
        draw.AddText(at, uint.MaxValue, text);
        Shade(draw, start, at, at + new Vector2(ImGui.CalcTextSize(text).X, 0), from, to);
    }

    /// <summary>A soft light round a rounded rectangle, the colour's alpha at its edge and nothing <paramref name="size"/> further out. Draw it first.</summary>
    public static void Glow(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 colour, float rounding, float size)
    {
        for (var i = 1; i <= GlowLayers; i++)
        {
            var grow = size * i / GlowLayers;
            draw.AddRectFilled(min - new Vector2(grow), max + new Vector2(grow), Layer(colour, i), rounding + grow);
        }
    }

    /// <summary>The same round a circle.</summary>
    public static void Glow(ImDrawListPtr draw, Vector2 centre, float radius, Vector4 colour, float size)
    {
        for (var i = 1; i <= GlowLayers; i++)
            draw.AddCircleFilled(centre, radius + size * i / GlowLayers, Layer(colour, i));
    }

    /// <summary>A round knob with light from above. <paramref name="lit"/> is 0 at rest to 1 while it is dragged.</summary>
    public static void Knob(ImDrawListPtr draw, Vector2 centre, float radius, Vector4 colour, float lit)
    {
        var scale = Theme.Current.Metrics.Scale;
        Glow(draw, centre, radius, Fade(colour, .22f + .43f * lit), (4 + 5 * lit) * scale);
        draw.AddCircleFilled(centre + new Vector2(0, 1.5f * scale), radius + .5f * scale, ImGui.GetColorU32(new Vector4(0, 0, 0, .35f)));
        GradientCircle(draw, centre, radius, Mix(colour, Vector4.One, .28f), Mix(colour, new Vector4(0, 0, 0, 1), .18f));
        draw.AddCircleFilled(centre - new Vector2(.32f, .42f) * radius, .24f * radius, ImGui.GetColorU32(new Vector4(1, 1, 1, .45f)));
        draw.AddCircle(centre, radius - .5f * scale, ImGui.GetColorU32(new Vector4(1, 1, 1, .4f + .3f * lit)), 0, 1.3f * scale);
    }

    /// <summary>Gradient text on one line of a width. What is too long ends in three dots, drawn because the game's font has none. Whether it was.</summary>
    public static bool CutText(ImDrawListPtr draw, Vector2 at, float width, string text, Vector4 from, Vector4 to)
    {
        if (ImGui.CalcTextSize(text).X <= width)
        {
            GradientText(draw, at, text, from, to);
            return false;
        }
        var scale = Theme.Current.Metrics.Scale;
        var end = at.X + width - 13 * scale;
        draw.PushClipRect(at, new Vector2(end, at.Y + ImGui.GetTextLineHeight()), true);
        GradientText(draw, at, text, from, to);
        draw.PopClipRect();
        for (var i = 0; i < 3; i++)
            draw.AddCircleFilled(new Vector2(end + (3 + 4 * i) * scale, at.Y + .76f * ImGui.GetTextLineHeight()), 1.1f * scale, ImGui.GetColorU32(to));
        return true;
    }

    /// <summary>The colour of text on a fill: dark on a light one, light on a dark one.</summary>
    public static Vector4 Ink(Vector4 fill) => .3f * fill.X + .59f * fill.Y + .11f * fill.Z > .5f ? Theme.Current.Palette.OnAccent : new Vector4(1, 1, 1, .95f);

    /// <summary>The size of an icon.</summary>
    public static Vector2 IconSize(FontAwesomeIcon icon)
    {
        using (Fonts.Icons())
            return ImGui.CalcTextSize(Glyph(icon));
    }

    /// <summary>An icon about its centre.</summary>
    public static void Icon(ImDrawListPtr draw, FontAwesomeIcon icon, Vector2 centre, Vector4 colour)
    {
        using (Fonts.Icons())
            draw.AddText(centre - ImGui.CalcTextSize(Glyph(icon)) / 2, ImGui.GetColorU32(colour), Glyph(icon));
    }

    // ToIconString makes a new string every time.
    private static string Glyph(FontAwesomeIcon icon)
    {
        if (!Glyphs.TryGetValue(icon, out var glyph))
            Glyphs[icon] = glyph = icon.ToIconString();
        return glyph;
    }

    // The layers lie on each other: weighted like this they add up to about the colour's alpha at the edge and fall off smoothly.
    private static uint Layer(Vector4 colour, int layer) => ImGui.GetColorU32(Fade(colour, 2f * (GlowLayers - layer + 1) / (GlowLayers * (GlowLayers + 1))));

    /// <summary>Colours what was drawn in white since <paramref name="start"/>, by how far each vertex is from a to b. The soft edges keep their alpha.</summary>
    public static unsafe void Shade(ImDrawListPtr draw, int start, Vector2 a, Vector2 b, Vector4 from, Vector4 to)
    {
        var vertices = draw.VtxBuffer.Data;
        var count = draw.VtxBuffer.Size;
        var axis = b - a;
        var each = 1 / Math.Max(axis.LengthSquared(), 1e-6f);
        var opacity = ImGui.GetStyle().Alpha;
        for (var i = start; i < count; i++)
        {
            var colour = Mix(from, to, Vector2.Dot(vertices[i].Pos - a, axis) * each);
            colour.W *= opacity * (vertices[i].Col >> 24) / 255;
            colour = Vector4.Clamp(colour, Vector4.Zero, Vector4.One) * 255 + new Vector4(.5f);
            vertices[i].Col = (uint)colour.X | (uint)colour.Y << 8 | (uint)colour.Z << 16 | (uint)colour.W << 24;
        }
    }
}
