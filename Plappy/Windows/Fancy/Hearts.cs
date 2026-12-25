using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;

namespace Plappy.Windows.Fancy;

/// <summary>
/// The heart and its glow, drawn once at load into one texture, white so any colour tints them. The heart is there at four sizes: ImGui's
/// textures have no smaller versions of themselves, and a large one drawn small has ragged edges.
/// </summary>
internal static class Hearts
{
    private const int Edge = 192;
    // Of the curve (x² + y² - 1)³ = x²y³: half its width, and the middle of its height.
    private const float HalfWidth = 1.139f, Middle = .118f;
    // Half of what a cell shows: some room round the heart, and more for the blur.
    private const float Extent = 1.3f, GlowExtent = 2.1f;
    private const int Samples = 4, Blur = 4;

    private readonly record struct Cell(int X, int Y, int Size);

    private static readonly Cell[] Sharp = [new(160, 64, 16), new(128, 64, 32), new(128, 0, 64), new(0, 0, 128)];
    private static readonly Cell Soft = new(0, 128, 64);

    private static readonly Vector2[] Outline = Traced();

    private static IDalamudTextureWrap? texture;

    public static void Load(ITextureProvider textures)
    {
        var pixels = new byte[Edge * Edge * 4];
        Array.Fill(pixels, byte.MaxValue);
        for (var i = 3; i < pixels.Length; i += 4)
            pixels[i] = 0;
        foreach (var cell in Sharp)
            Put(pixels, cell, Bake(cell.Size, Extent));
        var soft = Bake(Soft.Size, GlowExtent);
        for (var i = 0; i < 3; i++)
            soft = Blurred(Blurred(soft, Soft.Size, 1), Soft.Size, Soft.Size);
        Put(pixels, Soft, soft);
        texture = textures.CreateFromRaw(RawImageSpecification.Rgba32(Edge, Edge), pixels, "Plappy.Hearts");
    }

    public static void Dispose()
    {
        texture?.Dispose();
        texture = null;
    }

    /// <summary>A heart of that width about its centre, turned by some radians.</summary>
    public static void Draw(ImDrawListPtr draw, Vector2 centre, float size, Vector4 colour, float rotation = 0)
    {
        var edge = size * Extent / HalfWidth;
        var cell = Sharp[^1];
        foreach (var each in Sharp)
            if (each.Size >= edge)
            {
                cell = each;
                break;
            }
        Quad(draw, centre, edge, cell, colour, rotation);
    }

    /// <summary>The glow for a heart of that width; draw it first.</summary>
    public static void Glow(ImDrawListPtr draw, Vector2 centre, float size, Vector4 colour, float rotation = 0) =>
        Quad(draw, centre, size * GlowExtent / HalfWidth, Soft, colour, rotation);

    /// <summary>
    /// A heart of any width with a clean edge, from one colour at the top to the other at the bottom. For one that fills a view, where the
    /// texture would be a blur.
    /// </summary>
    public static void Fill(ImDrawListPtr draw, Vector2 centre, float size, Vector4 top, Vector4 bottom)
    {
        // On a whole pixel, so nothing shows where the halves meet.
        centre.X = MathF.Round(centre.X);
        var unit = size / 2 / HalfWidth;
        var start = draw.VtxBuffer.Size;
        for (var i = 0; i < Outline.Length; i++)
            draw.PathLineTo(centre + Outline[i] * unit);
        draw.PathFillConvex(uint.MaxValue);
        for (var i = Outline.Length - 1; i >= 0; i--)
            draw.PathLineTo(centre + Outline[i] * new Vector2(-unit, unit));
        draw.PathFillConvex(uint.MaxValue);
        Paint.Shade(draw, start, centre - new Vector2(0, unit), centre + new Vector2(0, unit), top, bottom);
    }

    /// <summary>The right half of the curve from the notch to the tip, about the heart's middle, y down.</summary>
    private static Vector2[] Traced()
    {
        const int points = 64;
        var outline = new Vector2[points + 1];
        for (var i = 0; i <= points; i++)
        {
            var (sin, cos) = MathF.SinCos(MathF.PI / 2 - MathF.PI * i / points);
            // Every ray from the curve's origin leaves the heart once.
            var (within, beyond) = (0f, 2f);
            for (var step = 0; step < 24; step++)
            {
                var far = (within + beyond) / 2;
                var (x, y) = (cos * far, sin * far);
                var round = x * x + y * y - 1;
                if (round * round * round - x * x * y * y * y <= 0)
                    within = far;
                else
                    beyond = far;
            }
            outline[i] = new Vector2(i is 0 or points ? 0 : cos * within, Middle - sin * within);
        }
        return outline;
    }

    private static void Quad(ImDrawListPtr draw, Vector2 centre, float edge, Cell cell, Vector4 colour, float rotation)
    {
        if (texture == null)
            return;
        var (sin, cos) = MathF.SinCos(rotation);
        var (right, down) = (new Vector2(cos, sin) * edge / 2, new Vector2(-sin, cos) * edge / 2);
        var (min, max) = (new Vector2(cell.X, cell.Y) / Edge, new Vector2(cell.X + cell.Size, cell.Y + cell.Size) / Edge);
        draw.AddImageQuad(texture.Handle, centre - right - down, centre + right - down, centre + right + down, centre - right + down,
            min, new Vector2(max.X, min.Y), max, new Vector2(min.X, max.Y), ImGui.GetColorU32(colour));
    }

    /// <summary>How much of each pixel the heart covers.</summary>
    private static float[] Bake(int size, float extent)
    {
        var covered = new float[size * size];
        var steps = size * Samples;
        for (var row = 0; row < steps; row++)
            for (var column = 0; column < steps; column++)
            {
                var x = ((column + .5f) / steps * 2 - 1) * extent;
                var y = (1 - (row + .5f) / steps * 2) * extent + Middle;
                var round = x * x + y * y - 1;
                if (round * round * round - x * x * y * y * y <= 0)
                    covered[row / Samples * size + column / Samples] += 1f / (Samples * Samples);
            }
        return covered;
    }

    /// <summary>Averaged along one direction: <paramref name="step"/> is 1 for the rows, the size for the columns.</summary>
    private static float[] Blurred(float[] from, int size, int step)
    {
        var to = new float[from.Length];
        for (var i = 0; i < from.Length; i++)
        {
            var at = step == 1 ? i % size : i / size;
            for (var by = -Blur; by <= Blur; by++)
                if (at + by >= 0 && at + by < size)
                    to[i] += from[i + by * step] / (2 * Blur + 1);
        }
        return to;
    }

    private static void Put(byte[] pixels, Cell cell, float[] alpha)
    {
        for (var i = 0; i < alpha.Length; i++)
            pixels[((cell.Y + i / cell.Size) * Edge + cell.X + i % cell.Size) * 4 + 3] = (byte)(Math.Clamp(alpha[i], 0, 1) * 255 + .5f);
    }
}
