using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Plappy.Windows.Fancy;

/// <summary>Paints the falls, pools and runnels on the playback window's own draw list. They have no input or layout of their own.</summary>
internal static class DropPaint
{
    // A heavy leading bead, then unevenly spaced satellites. Mirror the spray on alternate sides.
    private static readonly (float Offset, float Delay)[] Spray =
    [
        (0, 0), (-15, .026f), (11, .061f), (24, .076f), (-6, .122f),
        (-29, .132f), (6, .166f), (34, .172f), (-22, .206f)
    ];

    private static readonly Vector2[] Circle = Enumerable.Range(0, 20).Select(i =>
    {
        var (sin, cos) = MathF.SinCos(i * MathF.Tau / 20);
        return new Vector2(cos, sin);
    }).ToArray();

    public static void Draw(ImDrawListPtr draw, PanelDrops drops, Vector2 min, Vector2 max, float scale)
    {
        if (drops.Active.IsEmpty)
            return;
        drops.Step(ImGui.GetIO().DeltaTime);
        // Let drops land from above and straddle the border. Other windows can still cover this one.
        draw.PushClipRect(min - new Vector2(12, 72) * scale, max + new Vector2(12, 44) * scale, false);
        foreach (var splash in drops.Active)
        {
            var edge = new Vector2(splash.Right ? max.X : min.X, min.Y);
            var inward = splash.Right ? -1 : 1;
            var at = edge + new Vector2(inward * (max.X - min.X) * splash.Across, 0);
            Fall(draw, splash, at, scale);
            if (splash.Since > 0)
                Spill(draw, splash, at, edge, inward, max.Y - min.Y, scale);
        }
        draw.PopClipRect();
    }

    private static void Fall(ImDrawListPtr draw, PanelDrops.Splash s, Vector2 at, float scale)
    {
        if (s.Age > .72f)
            return;
        var count = s.Clear ? Spray.Length : 5;
        for (var i = 0; i < count; i++)
        {
            var time = s.Age - .34f - Spray[i].Delay;
            var radius = (i == 0 ? 4.7f : 3.2f - i * .21f) * s.Size * scale;
            var x = Spray[i].Offset * scale * (s.Right ? -1 : 1);
            if (time < 0)
            {
                var t = 1 + time / .34f;
                if (t <= 0)
                    continue;
                var point = at + new Vector2(x * (.65f + .35f * t), (t * t - 1) * 55 * scale);
                Bead(draw, point, radius, 1 + .85f * t, s.Clear, Math.Min(1, t * 4));
            }
            else if (time < .16f && i != 0)
            {
                // A few satellite beads kick up and fall back into the rim.
                var t = time / .16f;
                var point = at + new Vector2(x * (1 + t * .45f), -t * (1 - t) * (s.Clear ? 46 : 26) * scale);
                Bead(draw, point, radius * .7f, 1, s.Clear, 1 - t * t);
            }
        }
    }

    private static void Spill(ImDrawListPtr draw, PanelDrops.Splash s, Vector2 at, Vector2 edge, int inward, float height, float scale)
    {
        var flow = s.Flow;
        var size = scale * s.Size;
        var fade = s.Fade;
        var colour = s.Clear ? new Vector4(.62f, .86f, 1, .40f) : new Vector4(.96f, .95f, 1, .94f);
        var body = ImGui.GetColorU32(Paint.Fade(colour, fade));
        var shine = ImGui.GetColorU32(new Vector4(1, 1, 1, .78f * fade));
        var bend = Math.Max(5 * scale, ImGui.GetStyle().WindowRounding);
        var corner = edge + new Vector2(inward * bend, 0);
        var front = Vector2.Lerp(at, corner, s.Spread);
        var back = at + new Vector2(inward * size * (5 + 26 * s.Spread), 0);
        var high = size * (1 - .78f * flow) * (4.4f + 2.8f * MathF.Exp(-s.Since * 9));
        var mid = (front + back) / 2;
        var width = Math.Abs(back.X - front.X) / 2 + size * 4;
        Oval(draw, mid, new Vector2(width, high), body);
        var glint = mid - new Vector2(0, high * .7f);
        draw.AddLine(glint - new Vector2(width * .53f, 0), glint + new Vector2(width * .22f, 0), shine, scale);
        Bead(draw, front, high * .85f, 1, s.Clear, fade);
        if (flow <= 0)
            return;

        // Follow the corner, then accelerate down this side. The trail thins and the tip breaks away at the bottom.
        var turn = Math.Min(1, flow * 7);
        var down = Math.Max(0, (flow * 7 - 1) / 6);
        var centre = corner + new Vector2(0, bend);
        var angle = turn * MathF.PI / 2;
        var along = Math.Max(0, height - bend) * down * down;
        var tip = centre - new Vector2(inward * MathF.Sin(angle), MathF.Cos(angle)) * bend + new Vector2(0, along);
        var trail = size * (3.8f - 2.6f * down);
        draw.PathArcTo(centre, bend, -MathF.PI / 2, -MathF.PI / 2 - inward * angle, 8);
        if (along > 0)
            draw.PathLineTo(tip);
        draw.PathStroke(body, ImDrawFlags.None, trail);
        if (along > size * 9)
            draw.AddLine(tip - new Vector2(.5f * size, along * .82f), tip - new Vector2(.5f * size, 4 * size), shine, .7f * scale);
        var fall = Math.Max(0, s.Since - 2.41f);
        tip.Y += fall * fall * 750 * scale;
        Bead(draw, tip, size * (3.5f + down), 1 + down * .65f, s.Clear, fade);
    }

    private static void Bead(ImDrawListPtr draw, Vector2 at, float radius, float stretch, bool clear, float alpha)
    {
        var axes = new Vector2(radius, radius * stretch);
        var colour = clear ? new Vector4(.69f, .88f, 1, .45f) : new Vector4(.97f, .96f, 1, .98f);
        Oval(draw, at, axes, ImGui.GetColorU32(Paint.Fade(colour, alpha)));
        draw.AddCircleFilled(at - axes * .32f, radius * .33f, ImGui.GetColorU32(new Vector4(1, 1, 1, alpha)), 8);
    }

    private static void Oval(ImDrawListPtr draw, Vector2 at, Vector2 axes, uint colour)
    {
        foreach (var direction in Circle)
            draw.PathLineTo(at + direction * axes);
        draw.PathFillConvex(colour);
    }
}
