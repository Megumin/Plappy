using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Game;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>
/// Slappy &amp; Grabby's DPS controls in the panel: who gives to whom, the spots, the speed and the heart's buttons. What runs comes with the
/// state, and a click only asks; just who is picked and which way round is kept here.
/// </summary>
internal sealed class SlappySection
{
    // By Slappy's numbers.
    private static readonly string[] Spots = ["Pussy", "Anus", "Oral", "L Hand", "R Hand", "Tits"];
    private static readonly (string Tip, FontAwesomeIcon Icon)[] Buttons = [("Cum or squirt", FontAwesomeIcon.Tint), ("Clean up", FontAwesomeIcon.Broom), ("Push out", FontAwesomeIcon.SignOutAlt)];

    private const string Nothing = "Nothing of yours is running.";
    private const int PeoplePerRow = 4;

    // Slappy's own colours.
    public static readonly Vector4 Pink = new(1, .55f, .78f, 1);
    private static readonly Vector4 Receive = new(.72f, .28f, .52f, 1), Give = new(.82f, .50f, .12f, 1), Coral = new(1, .45f, .40f, 1);

    private readonly SpeedSlider speed = new("##slappy-speed", "Slappy's speed, for everything you take part in. Right-click for 100 %.", true, Pink, Coral);

    // Object indices: whom the switch speaks for (the user, or the first role), and the other one. In GPose either can be someone else.
    private int lead = -1, other = -1;
    private bool receives;
    // Which of the two was picked last: the next pick takes the other's place.
    private bool leadPicked = true;
    // For whom it was last looked at which way round a DPS runs, and whether any ran.
    private (int Lead, int Other, bool Runs) seen;
    private (string? Giver, string? Receiver) sideFor;
    private string side = string.Empty;

    /// <summary>A climax lets some of <paramref name="hearts"/> fly. <paramref name="starting"/>: the animation is about to begin.</summary>
    public void Draw(SlappyState state, ref PlayingActions did, HeartParticles hearts, bool starting)
    {
        var gap = 4 * Theme.Current.Metrics.Scale;
        var wide = ImGui.GetContentRegionAvail().X;
        DrawStatus(state, starting);
        var both = Pick(state);
        // In GPose the heart's buttons go by who is picked, also without a DPS.
        var pick = state.Available && both && (state.DpsOn || state.Posed);
        if (state.People.Count > 2)
            DrawPeople(state, pick, wide, gap);
        ImGui.SetNextItemWidth(wide);
        Chip.Switch("##side", ref receives, "Give", "Receive", Give, Receive, pick);
        if (both)
            Ui.Tooltip(Side(state));
        // The heart's buttons are for one alone in GPose too.
        var (giver, receiver) = state.People is [var only] ? (only.Index, only.Index) : receives ? (other, lead) : (lead, other);
        DrawSpots(state, state.Available && state.DpsOn && state.Problem == null && both, giver, receiver, ref did, wide, gap);
        DrawLast(state, giver, receiver, ref did, hearts, wide, gap);
        // Below the rest, so nothing moves away under the mouse that just clicked.
        if (state.Refused is not { } refused)
            return;
        using var _ = Style.Override().Colour(ImGuiCol.Text, Theme.Current.Palette.Warning);
        ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(refused);
        ImGui.PopTextWrapPos();
    }

    /// <summary>One line where there is something to say. Not that the animation hasn't started yet: the header does, and it is only for a moment.</summary>
    private static void DrawStatus(SlappyState state, bool starting)
    {
        if (!state.Available)
            Ui.Muted($"Needs Slappy & Grabby {Game.SlappyLink.Needs} or newer.");
        else if (state.Problem is { } problem)
        {
            if (starting)
                return;
            var warning = Theme.Current.Palette.Warning;
            var wide = ImGui.GetContentRegionAvail().X;
            var cut = Paint.CutText(ImGui.GetWindowDrawList(), ImGui.GetCursorScreenPos(), wide, problem, warning, warning);
            ImGui.Dummy(new Vector2(wide, ImGui.GetTextLineHeight()));
            if (cut)
                Ui.Tooltip(problem);
        }
        else if (!state.DpsOn)
            Ui.Muted("DPS is off in Slappy & Grabby.");
    }

    /// <summary>Keeps to two people who are there. Whether there are two.</summary>
    private bool Pick(SlappyState state)
    {
        var people = state.People;
        if (people.Count < 2)
            return false;
        var you = 0;
        for (var i = people.Count - 1; i > 0; i--)
            if (people[i].You)
                you = i;
        // Only in GPose can it be about two others.
        if (Find(state, lead) == null || !state.Posed && lead != people[you].Index)
            (lead, leadPicked) = (people[you].Index, true);
        if (Find(state, other) == null || other == lead)
            other = people[people[0].Index == lead ? 1 : 0].Index;

        var (there, back) = (false, false);
        for (var i = 0; i < state.Running.Count; i++)
        {
            var dps = state.Running[i];
            there |= dps.Giver == lead && dps.Receiver == other;
            back |= dps.Giver == other && dps.Receiver == lead;
        }
        // The way round it runs, as one of the two is picked or it begins. After that it is the user's.
        if (seen != (lead, other, there || back) && there != back)
            receives = back;
        seen = (lead, other, there || back);
        return true;
    }

    /// <summary>The others, or in GPose everyone. The two who are picked have the colours of the switch.</summary>
    private void DrawPeople(SlappyState state, bool able, float wide, float gap)
    {
        var people = state.People;
        var shown = state.Posed ? people.Count : people.Count - 1;
        var perRow = Math.Min(shown, PeoplePerRow);
        var size = new Vector2(MathF.Floor((wide - gap * (perRow - 1)) / perRow), 0);
        var at = 0;
        for (var i = 0; i < people.Count; i++)
        {
            var index = people[i].Index;
            if (!state.Posed && index == lead)
                continue;
            if (at++ % perRow != 0)
                ImGui.SameLine(0, gap);
            var gives = index == lead != receives;
            ImGui.PushID(i);
            if (Chip.Draw("##person", people[i].Name, index == lead || index == other, able, size, gives ? Give : Receive, gives ? Give : Receive))
                Picked(index, state.Posed);
            ImGui.PopID();
            Ui.Tooltip(people[i].Name);
        }
    }

    private void Picked(int index, bool posed)
    {
        if (!posed)
            other = index;
        else if (index == lead || index == other)
            leadPicked = index == lead;
        else if (leadPicked)
            (other, leadPicked) = (index, false);
        else
            (lead, leadPicked) = (index, true);
    }

    private static void DrawSpots(SlappyState state, bool able, int giver, int receiver, ref PlayingActions did, float wide, float gap)
    {
        // All in one row where the panel is wide enough.
        var widest = 0f;
        foreach (var spot in Spots)
            widest = Math.Max(widest, ImGui.CalcTextSize(spot).X);
        var perRow = (wide - gap * (Spots.Length - 1)) / Spots.Length >= widest + 10 * Theme.Current.Metrics.Scale ? Spots.Length : Spots.Length / 2;
        var tile = new Vector2(MathF.Floor((wide - gap * (perRow - 1)) / perRow), 0);
        for (var i = 0; i < Spots.Length; i++)
        {
            if (i % perRow != 0)
                ImGui.SameLine(0, gap);
            var (runs, mine) = (false, false);
            string? note = null;
            for (var each = 0; state is { Available: true, DpsOn: true } && each < state.Running.Count; each++)
                if (state.Running[each] is var dps && dps.Giver == giver && dps.Receiver == receiver && dps.Spot == i)
                    (runs, mine, note) = (true, dps.Mine, dps.Note);
            var theirs = runs && !mine && !state.Posed;
            if (Chip.Draw(Spots[i], Spots[i], runs, able && !theirs, tile, Pink, Coral))
                did.Dps = (giver, receiver, i);
            if (theirs)
                Ui.Tooltip("Only the two of them can end it.");
            else if (note != null)
                Note(note, wide);
        }
    }

    /// <summary>A tooltip as <see cref="Ui.Tooltip"/> draws it, in lines as wide as the panel.</summary>
    private static void Note(string text, float wide)
    {
        if (!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            return;
        var (palette, padding) = (Theme.Current.Palette, Theme.Current.Metrics.WindowPadding);
        using var _ = Style.Override().Colour(ImGuiCol.PopupBg, palette.Tooltip).Colour(ImGuiCol.Border, palette.TooltipBorder).Colour(ImGuiCol.Text, palette.Text)
            .Var(ImGuiStyleVar.WindowPadding, padding);
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(padding.X + wide);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    /// <summary>The speed, the heart and its buttons.</summary>
    private void DrawLast(SlappyState state, int giver, int receiver, ref PlayingActions did, HeartParticles hearts, float wide, float gap)
    {
        var runs = false;
        for (var i = 0; state.Available && i < state.Running.Count; i++)
            runs |= state.Posed || state.Running[i].Mine;
        var bits = state.Available ? state.Hearts : 0;
        var none = state.Available ? state.Posed ? "Nothing is running." : Nothing : null;

        var start = ImGui.GetCursorStartPos().X;
        var heart = ImGui.GetFrameHeight();
        var button = new Vector2(MathF.Round(26 * Theme.Current.Metrics.Scale), 0);
        var buttons = wide - Buttons.Length * button.X - (Buttons.Length - 1) * gap;
        var climax = buttons - 2 * gap - heart;
        var percent = climax - gap - ImGui.CalcTextSize("400 %").X;
        ImGui.SetNextItemWidth(percent - gap);
        did.DpsSpeed = speed.Draw(state.Speed, 0, 4, runs, none) ?? did.DpsSpeed;
        ImGui.SameLine(start + percent, 0);
        ImGui.AlignTextToFramePadding();
        var shown = FancySlider.Percent(speed.Shown(state.Speed));
        if (runs)
            Ui.Muted(shown);
        else
            Ui.Hint(shown);

        ImGui.SameLine(start + climax, 0);
        if (DrawClimax(hearts, heart, (bits & 1) != 0, runs, none))
            did.Heart = (0, giver, receiver);
        for (var i = 0; i < Buttons.Length; i++)
        {
            ImGui.SameLine(start + buttons + i * (button.X + gap), 0);
            if (Chip.Draw(Buttons[i].Tip, string.Empty, false, (bits & 2 << i) != 0, button, Pink, Coral, Buttons[i].Icon))
                did.Heart = (i + 1, giver, receiver);
            Ui.Tooltip(Buttons[i].Tip);
        }
    }

    /// <summary>It beats while it can be pressed. While something runs and it can't, it rests after the last time: still there, but dim and quiet.</summary>
    private static bool DrawClimax(HeartParticles hearts, float size, bool ready, bool runs, string? none)
    {
        bool clicked;
        using (Ui.Disabled(!ready))
            clicked = ImGui.InvisibleButton("##climax", new Vector2(size));
        var item = ImGuiP.GetItemID();
        var held = ready && ImGui.IsItemActive();
        var centre = (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) / 2;
        var on = Motion.To(Motion.Id(item, 3), ready ? 1 : 0, .15f);
        var lit = Motion.To(Motion.Id(item, 1), ready && ImGui.IsItemHovered() ? 1 : 0, .07f);
        var beat = Motion.Beat(Motion.Id(item, 2), 1 + .6f * lit) * on;
        var wide = size * (.76f + .08f * on + .08f * beat + .08f * lit - (held ? .08f : 0));
        var draw = ImGui.GetWindowDrawList();
        if (on > 0)
            Hearts.Glow(draw, centre, wide * .9f, Paint.Fade(Coral, (.3f + .2f * beat + .25f * lit) * on));
        var quiet = runs ? Paint.Fade(Paint.Mix(Pink, Coral, .35f), .40f) : Theme.Current.Palette.Disabled;
        Hearts.Draw(draw, centre, wide, Paint.Mix(quiet, Paint.Mix(Pink, Coral, .35f + .3f * beat), on));
        if (!held && (ready ? "Climax" : runs ? "Climax: resting for a moment after the last one." : none) is { } tip)
            Ui.Tooltip(tip);
        if (clicked)
            hearts.Burst(centre, 16, .4f);
        return clicked;
    }

    /// <summary>Who gives to whom, in words, made anew as that changes.</summary>
    private string Side(SlappyState state)
    {
        var (one, two) = (Find(state, receives ? other : lead)!.Value, Find(state, receives ? lead : other)!.Value);
        if (sideFor != (one.Name, two.Name))
            (sideFor, side) = ((one.Name, two.Name), one.You ? $"You give to {two.Name}." : $"{one.Name} gives to {(two.You ? "you" : two.Name)}.");
        return side;
    }

    private static PanelPerson? Find(SlappyState state, int index)
    {
        for (var i = 0; i < state.People.Count; i++)
            if (state.People[i].Index == index)
                return state.People[i];
        return null;
    }
}
