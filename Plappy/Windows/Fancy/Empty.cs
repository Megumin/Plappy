using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>What a view shows that has nothing to show: a heart, a line, and a hint what to do. In the middle of the space left, and still.</summary>
internal static class Empty
{
    public static void Draw(string title, string? hint = null)
    {
        var scale = Theme.Current.Metrics.Scale;
        var draw = ImGui.GetWindowDrawList();
        var (at, room) = (ImGui.GetCursorScreenPos(), ImGui.GetContentRegionAvail());
        var (heart, gap) = (52 * scale, 14 * scale);
        var wrap = Math.Max(1, Math.Min(room.X, 420 * scale));
        var below = hint == null ? Vector2.Zero : ImGui.CalcTextSize(hint, false, wrap);
        var middle = MathF.Round(at.X + room.X / 2);
        float top;
        using (Fonts.Title())
        {
            var line = ImGui.CalcTextSize(title);
            // A little above the middle looks like the middle.
            top = MathF.Round(at.Y + Math.Max(gap, (room.Y - heart - gap - line.Y - below.Y) * .44f));
            var centre = new Vector2(middle, top + heart / 2);
            Hearts.Glow(draw, centre, 1.25f * heart, Paint.Fade(Paint.Pink, .35f));
            Hearts.Fill(draw, centre, heart, Paint.Fade(Paint.Mix(Paint.Pink, Vector4.One, .15f), .9f), Paint.Fade(Paint.Violet, .9f));
            top += heart + gap;
            Paint.CutText(draw, new Vector2(MathF.Round(middle - Math.Min(line.X, room.X) / 2), top), Math.Max(1, room.X), title, Paint.Pink, Paint.Violet);
            top += line.Y + 3 * scale;
        }
        if (hint != null)
            draw.AddText(ImGui.GetFont(), ImGui.GetFontSize(), new Vector2(MathF.Round(middle - below.X / 2), top), ImGui.GetColorU32(Theme.Current.Palette.Muted), hint, wrap);
        ImGui.Dummy(new Vector2(1, top + below.Y - at.Y));
    }
}
