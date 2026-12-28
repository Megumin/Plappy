using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>What plays, in a strip below the library, with the way back to its controls. With nothing playing it is there for a playlist to be started.</summary>
internal sealed class PlayingDock
{
    // How wide the playlist's popup is at 100 %.
    private const float Wide = 320;

    private readonly SpeedSlider speed = new("##speed", SpeedSlider.Animation, true);
    private readonly QueueSection queue = new();
    private (int Count, string Text) heading = (0, string.Empty);
    private bool open;

    public static float Height => BigButton.Height(true) + 14 * Theme.Current.Metrics.Scale;

    /// <summary>Opens the playlist's popup in the next frame, for the preview.</summary>
    public void Open() => open = true;

    /// <summary>As wide as the line. What doesn't fit is left out: first what is next or the status, then the speed.</summary>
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
            var beat = Motion.Beat(ImGui.GetID("beat"), state.Plays ? 1.1f * state.Speed : 0);
            var centre = new Vector2(min.X + 24 * scale, y);
            Hearts.Glow(draw, centre, heart, Paint.Fade(Paint.Pink, .3f + .3f * beat));
            Hearts.Draw(draw, centre, heart * (.92f + .16f * beat), Paint.Pink);

            var (left, x) = (min.X + 46 * scale, max.X - 10 * scale);
            var count = state.Queue.Items.Count;
            if (state.Plays)
            {
                // From the right: Controls, Stop, the playlist, the speed.
                x -= BigButton.Width("Controls", FontAwesomeIcon.SlidersH, Tone.Love, true);
                Place(x, BigButton.Height(true));
                if (BigButton.Draw("##controls", "Controls", FontAwesomeIcon.SlidersH, small: true))
                    did.Controls = true;
                x -= 2 * scale + BigButton.Width("Stop", FontAwesomeIcon.Stop, Tone.Rose, true);
                Place(x, BigButton.Height(true));
                if (BigButton.Draw("##stop", "Stop", FontAwesomeIcon.Stop, tone: Tone.Rose, small: true))
                    did.Stop = true;
            }
            else
            {
                x -= BigButton.Width("Start", FontAwesomeIcon.Play, Tone.Love, true);
                Place(x, BigButton.Height(true));
                if (BigButton.Draw("##start", "Start", FontAwesomeIcon.Play, small: true))
                    did.Queue.Start = true;
                Ui.Tooltip("Plays the first one now. The others follow as their timers are out.");
                var clear = new Vector2(MathF.Round(28 * scale), ImGui.GetFrameHeight());
                x -= 5 * scale + clear.X;
                Place(x, clear.Y);
                if (Chip.Draw("##clear", string.Empty, false, size: clear, icon: FontAwesomeIcon.Trash))
                    did.Queue.Clear = true;
                Ui.Tooltip("Clear: takes out all of yours.");
            }
            if (count > 0)
            {
                var number = Digits.Number(count);
                x -= 5 * scale + Chip.Width(number, FontAwesomeIcon.List);
                Place(x, ImGui.GetFrameHeight());
                if (Chip.Draw("##playlist", number, false, icon: FontAwesomeIcon.List) || open)
                    ImGui.OpenPopup("##entries");
                open = false;
                Ui.Tooltip("The playlist");
            }
            DrawEntries(state, ref did, new Vector2(max.X, min.Y - 4 * scale));
            var (slider, percent) = (130 * scale, ImGui.CalcTextSize("200 %").X);
            if (state.Plays && x - left >= slider + percent + 130 * scale)
            {
                x -= percent + 12 * scale;
                draw.AddText(new Vector2(x, y - ImGui.GetTextLineHeight() / 2), ImGui.GetColorU32(state.SpeedProblem == null ? palette.Text : palette.Disabled), FancySlider.Percent(speed.Shown(state.Speed)));
                x -= slider + 6 * scale;
                Place(x, ImGui.GetFrameHeight());
                ImGui.SetNextItemWidth(slider);
                did.Speed = speed.Draw(state.Speed, state.MinSpeed, state.MaxSpeed, state.SpeedProblem == null, state.SpeedProblem, state.BySlappy ? SpeedSlider.BySlappy : null) ?? did.Speed;
            }

            if (!state.Plays && heading.Count != count)
                heading = (count, $"Playlist · {count}");
            var room = Math.Max(1, x - 14 * scale - left);
            var line = MathF.Round(y - ImGui.GetTextLineHeight() / 2);
            // News of the playlist's is told nowhere else while the library is open: it has the title's place, however little that is.
            if (state.Queue.Notice is var (news, bad))
                DrawLine(news, bad ? palette.Warning : palette.Text, new Vector2(left, line), room);
            else
            {
                var name = state.Plays ? state.Title : heading.Text;
                float title;
                using (Fonts.Title())
                {
                    title = ImGui.CalcTextSize(name).X;
                    Paint.CutText(draw, new Vector2(left, y - ImGui.GetTextLineHeight() / 2), room, name, Paint.Mix(Paint.Pink, Vector4.One, .2f), Paint.Mix(Paint.Violet, Vector4.One, .2f));
                }
                var rest = room - title - 14 * scale;
                if (rest > 80 * scale)
                    DrawRest(state, new Vector2(left + title + 14 * scale, line), rest);
            }

            void Place(float at, float height) => ImGui.SetCursorScreenPos(new Vector2(MathF.Round(at), MathF.Round(y - height / 2)));
        }
        ImGui.EndChild();
    }

    /// <summary>Beside the title: a problem, what is next, or the status.</summary>
    private static void DrawRest(PlayingState state, Vector2 at, float room)
    {
        var problem = state is { Plays: true, StatusIsProblem: true, Status.Length: > 0 };
        if (problem || state.Queue.Items.Count == 0)
            DrawLine(state.Status, problem ? Theme.Current.Palette.Warning : Theme.Current.Palette.Muted, at, room);
        else if (QueueSection.DrawNext(state.Queue, at, room))
            Whole(state.Queue.Head!.Waiting ?? state.Queue.Head.Title, at, room);
    }

    private static void DrawLine(string text, Vector4 colour, Vector2 at, float room)
    {
        if (text.Length > 0 && Paint.CutText(ImGui.GetWindowDrawList(), at, room, text, colour, colour))
            Whole(text, at, room);
    }

    /// <summary>The whole of a line that was cut, in its tooltip.</summary>
    private static void Whole(string text, Vector2 at, float room)
    {
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(room, ImGui.GetTextLineHeight()));
        Ui.Tooltip(text);
    }

    /// <summary>The playlist's popup, above the dock with its corner at <paramref name="corner"/>.</summary>
    private void DrawEntries(PlayingState state, ref PlayingActions did, Vector2 corner)
    {
        if (!ImGui.IsPopupOpen("##entries"))
            return;
        var wide = Wide * Theme.Current.Metrics.Scale;
        ImGui.SetNextWindowPos(corner, ImGuiCond.Always, Vector2.One);
        ImGui.SetNextWindowSizeConstraints(new Vector2(wide, 0), new Vector2(wide, float.MaxValue));
        if (!ImGui.BeginPopup("##entries"))
            return;
        queue.Draw(state.Queue, ref did, false, true);
        ImGui.EndPopup();
    }
}
