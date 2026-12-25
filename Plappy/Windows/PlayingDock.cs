using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>What plays, in a strip below the library, with the way back to its controls.</summary>
internal sealed class PlayingDock
{
    private readonly SpeedSlider speed = new("##speed", SpeedSlider.Animation, true);

    public static float Height => BigButton.Height(true) + 14 * Theme.Current.Metrics.Scale;

    /// <summary>As wide as the line. What doesn't fit is left out: first the status, then the speed.</summary>
    public void Draw(PlayingState state, ref PlayingActions did)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        if (ImGui.BeginChild("##plappy-dock", new Vector2(0, Height), false, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoBackground))
        {
            var draw = ImGui.GetWindowDrawList();
            var (min, max) = (ImGui.GetWindowPos(), ImGui.GetWindowPos() + ImGui.GetWindowSize());
            var rounding = 12 * scale;
            Paint.GradientRect(draw, min, max, Paint.Mix(palette.Panel, Paint.Pink, .20f), Paint.Mix(palette.Panel, Paint.Violet, .22f), rounding);
            draw.AddRect(min, max, ImGui.GetColorU32(Paint.Fade(palette.Accent, .30f)), rounding, ImDrawFlags.None, 1);
            var y = (min.Y + max.Y) / 2;

            var heart = 22 * scale;
            var beat = Motion.Beat(ImGui.GetID("beat"), 1.1f * state.Speed);
            var centre = new Vector2(min.X + 24 * scale, y);
            Hearts.Glow(draw, centre, heart, Paint.Fade(Paint.Pink, .3f + .3f * beat));
            Hearts.Draw(draw, centre, heart * (.92f + .16f * beat), Paint.Pink);

            // From the right: Controls, Stop, the speed.
            var controls = BigButton.Width("Controls", FontAwesomeIcon.SlidersH, Tone.Love, true);
            var stop = BigButton.Width("Stop", FontAwesomeIcon.Stop, Tone.Rose, true);
            var x = max.X - 10 * scale - controls;
            Place(x, BigButton.Height(true));
            if (BigButton.Draw("##controls", "Controls", FontAwesomeIcon.SlidersH, small: true))
                did.Controls = true;
            x -= 2 * scale + stop;
            Place(x, BigButton.Height(true));
            if (BigButton.Draw("##stop", "Stop", FontAwesomeIcon.Stop, tone: Tone.Rose, small: true))
                did.Stop = true;
            var left = min.X + 46 * scale;
            var (slider, percent) = (130 * scale, ImGui.CalcTextSize("200 %").X);
            if (x - left >= slider + percent + 130 * scale)
            {
                x -= percent + 12 * scale;
                draw.AddText(new Vector2(x, y - ImGui.GetTextLineHeight() / 2), ImGui.GetColorU32(state.SpeedProblem == null ? palette.Text : palette.Disabled), FancySlider.Percent(speed.Shown(state.Speed)));
                x -= slider + 6 * scale;
                Place(x, ImGui.GetFrameHeight());
                ImGui.SetNextItemWidth(slider);
                did.Speed = speed.Draw(state.Speed, state.MinSpeed, state.MaxSpeed, state.SpeedProblem == null, state.SpeedProblem) ?? did.Speed;
            }

            var end = x - 14 * scale;
            float title;
            using (Fonts.Title())
            {
                title = ImGui.CalcTextSize(state.Title).X;
                Paint.CutText(draw, new Vector2(left, y - ImGui.GetTextLineHeight() / 2), Math.Max(1, end - left), state.Title, Paint.Mix(Paint.Pink, Vector4.One, .2f), Paint.Mix(Paint.Violet, Vector4.One, .2f));
            }
            var rest = end - left - title - 12 * scale;
            var colour = state.StatusIsProblem ? palette.Warning : palette.Muted;
            if (state.Status.Length > 0 && rest > 80 * scale)
                Paint.CutText(draw, new Vector2(left + title + 12 * scale, y - ImGui.GetTextLineHeight() / 2), rest, state.Status, colour, colour);

            void Place(float at, float height) => ImGui.SetCursorScreenPos(new Vector2(MathF.Round(at), MathF.Round(y - height / 2)));
        }
        ImGui.EndChild();
    }
}
