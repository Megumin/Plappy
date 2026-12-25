using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Sync;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>
/// For development only: Plappy's own widgets and views with made-up data, so their look can be checked on a screenshot. The library lists the
/// user's mods and must never be on one. The scene is picked in the options of the window's header.
/// </summary>
internal sealed class PreviewWindow : ToolWindow
{
    public const int Fewest = 2, Most = 4;

    private const string Id = "Plappy preview###plappy-preview";

    /// <summary>
    /// What it can show: the widgets, the panel with nothing, one and both of its sections open and with everything refused, the dock below a
    /// stand-in for the library, and the change from that to the panel. Slappy's section is there with a DPS that runs, with a Slappy that is too
    /// old, with DPS switched off, and with three people.
    /// </summary>
    public static readonly string[] Scenes = ["widgets", "folded", "move", "slappy", "slappy-old", "slappy-off", "slappy-three", "open", "problem", "dock", "transition"];

    private static readonly string[] Counts = ["2 roles", "3 roles", "4 roles"];
    private static readonly string[] Roles = ["Role A", "Role B", "Role C", "Role D"];
    private static readonly string[] Emotes = ["Sample emote A", "Sample emote B", "Sample emote C", "Sample emote D"];
    private static readonly string[] People = ["You", "Sample One", "Sample Two", "Sample Three"];

    private readonly HeartParticles hearts = new();
    private readonly int[] who = [0, 1, 2, 3];
    private RoleSeats seats = new(3);
    private bool burst, drift;

    private readonly PlayingDock dock = new();
    private readonly Curtain curtain = new();
    private readonly PlayingState state = new();
    private readonly List<SlappyDps> running = [];
    // Seconds until the made-up climax can be pressed again.
    private float rests;
    private readonly ViewSwitch views;

    public PreviewWindow() : base(Id)
    {
        Size = new Vector2(980, 740);
        SizeCondition = ImGuiCond.FirstUseEver;
        Panel = new PlayingWindow("Plappy preview panel###plappy-preview-panel", Id, state, curtain, Act);
        views = new ViewSwitch(new ViewPair(this, Panel, curtain));
        Fill(false);
    }

    /// <summary>The panel as the real one is, with the made-up data.</summary>
    public PlayingWindow Panel { get; }

    /// <summary>Whether the made-up animation plays.</summary>
    public bool Playing { get; set; }

    public string Scene { get; private set; } = Scenes[0];

    /// <summary>What the pad, the lever and the dial added up to: right, away and up in seconds of a full push, and radians clockwise.</summary>
    public Vector4 Moved { get; private set; }

    public float Speed => state.Speed;

    /// <summary>Seconds into the transition.</summary>
    public float Transition => curtain.At;

    /// <summary>Goes to a scene: the panel by itself, or this window.</summary>
    public void Show(string scene)
    {
        Scene = scene;
        (Panel.View.Open[0], Panel.View.Open[1]) = (scene is "move" or "open" or "problem", scene.StartsWith("slappy") || scene is "open" or "problem");
        Fill(scene == "problem");
        FillSlappy(scene);
        Playing = scene != "widgets";
        // First, or an animation that begins would play the transition.
        views.Frame(Playing);
        views.Show(scene is not ("widgets" or "dock" or "transition"));
    }

    public void Hide()
    {
        Playing = false;
        views.Frame(false);
        IsOpen = Panel.IsOpen = false;
    }

    /// <summary>Plays the transition from the start, or holds it so many seconds in.</summary>
    public void Play(float? hold)
    {
        views.Show(false);
        if (hold is not { } at)
            curtain.Start();
        else if (curtain.Hold(at))
        {
            // By the switch, which would take a library closed in another way for one the user closed. It ends what is held.
            views.Show(true);
            curtain.Hold(at);
        }
    }

    private void Fill(bool refused)
    {
        (state.Title, state.Cast, state.Elapsed) = ("Sample animation", "Role A: You, Role B: Sample One", 83);
        state.Movable = ["Role A: You", "Role B: Sample One"];
        state.Places = new PlaceState(true, true, true, true);
        (state.Status, state.StatusIsProblem) = (refused ? "Sample One left." : string.Empty, refused);
        state.SpeedProblem = refused ? "Your partner's Plappy is too old for this." : null;
        state.MoveProblem = refused ? "Moving yourself needs Simple Heels." : null;
    }

    private void FillSlappy(string scene)
    {
        var slappy = state.Slappy;
        (slappy.Available, slappy.DpsOn, slappy.Speed) = (scene != "slappy-old", scene != "slappy-off", 1);
        slappy.Problem = scene == "problem" ? "Sample One doesn't allow that." : null;
        slappy.People = [.. People.Take(scene == "slappy-three" ? 3 : 2).Select((name, i) => new SlappyPerson(i, name, i == 0))];
        slappy.Running = running;
        rests = 0;
        running.Clear();
        if (scene is not ("slappy-old" or "slappy-off"))
            running.Add(new SlappyDps(0, 1, 0, true));
        if (scene == "slappy-three")
            running.Add(new SlappyDps(1, 2, 2, false));
    }

    /// <summary>Slappy's part, as the real one would answer.</summary>
    private void ActSlappy(in PlayingActions did)
    {
        if (did.Dps is var (giver, receiver, spot))
        {
            var dps = new SlappyDps(giver, receiver, spot, giver == 0 || receiver == 0);
            if (!running.Remove(dps))
                running.Add(dps);
        }
        state.Slappy.Speed = did.DpsSpeed ?? state.Slappy.Speed;
        rests = did.Heart == 0 ? 15 : Math.Max(0, rests - ImGui.GetIO().DeltaTime);
        state.Slappy.Hearts = running.Count == 0 ? 0 : rests > 0 ? 14 : 15;
    }

    /// <summary>The window of the scene when it was last drawn; empty before.</summary>
    public (Vector2 At, Vector2 Size) Place => Panel.IsOpen ? Panel.Place : place;

    private (Vector2 At, Vector2 Size) place;

    /// <summary>The role each row sits on.</summary>
    public int[] Seats => seats.ToArray();

    /// <summary>Begins again with so many roles, everyone on their own.</summary>
    public void Show(int roles) => seats = new RoleSeats(roles);

    /// <summary>A burst of hearts in the next frame.</summary>
    public void Burst() => burst = true;

    public override void PreOpenCheck() => views.Frame(Playing);

    protected override void DrawExtraOptions()
    {
        foreach (var scene in Scenes)
            if (ImGui.MenuItem(scene, string.Empty, scene == Scene))
                Show(scene);
        if (Scene != "transition")
            return;
        if (ImGui.Button("Play"))
            Play(null);
        var at = curtain.At;
        ImGui.SameLine();
        ImGui.SetNextItemWidth(160 * Theme.Current.Metrics.Scale);
        if (Ui.Slider("##at", ref at, 0, Curtain.Length, "0.00 s"))
            Play(at);
    }

    protected override void DrawContent()
    {
        var root = ImGuiP.GetCurrentWindow().RootWindow;
        place = (root.Pos, root.Size);
        if (Scene == "widgets")
        {
            if (ImGui.BeginChild("##widgets", new Vector2(500 * Theme.Current.Metrics.Scale, 0)))
                DrawWidgets();
            ImGui.EndChild();
            return;
        }
        var did = new PlayingActions();
        DrawPanes(ref did);
        curtain.Cover();
        Act(did);
    }

    /// <summary>As it is really done, on the made-up state.</summary>
    private void Act(in PlayingActions did)
    {
        if (did.Stop)
            Playing = false;
        did.Switch(views);
        state.Elapsed += ImGui.GetIO().DeltaTime * state.Speed;
        state.Speed = did.Speed ?? state.Speed;
        state.Who = did.Who ?? state.Who;
        state.Handles ^= did.Handles;
        state.Facing += did.Turn;
        ActSlappy(did);
        Moved += new Vector4(new Vector3(did.Push, did.Lift) * ImGui.GetIO().DeltaTime, did.Turn);
    }

    /// <summary>Something in the place of the library's three panes, without an animation or a picture, and the dock.</summary>
    private void DrawPanes(ref PlayingActions did)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var draw = ImGui.GetWindowDrawList();
        var min = ImGui.GetCursorScreenPos();
        var size = ImGui.GetContentRegionAvail() - new Vector2(0, PlayingDock.Height + ImGui.GetStyle().ItemSpacing.Y);
        ImGui.Dummy(size);
        var (side, details, gap) = (170 * scale, 270 * scale, 6 * scale);
        var (panel, tile) = (ImGui.GetColorU32(palette.Panel), ImGui.GetColorU32(palette.Control));
        var rounding = Theme.Current.Metrics.ChildRounding;
        draw.AddRectFilled(min, min + size with { X = side }, panel, rounding);
        for (var i = 0; i < 5; i++)
            draw.AddRectFilled(min + new Vector2(8, 10 + i * 24) * scale, min + new Vector2(120 - i * 12, 22 + i * 24) * scale, tile, rounding);
        var middle = min + new Vector2(side + gap, 0);
        var wide = size.X - side - details - 2 * gap;
        draw.AddRectFilled(middle, middle + new Vector2(wide, size.Y), panel, rounding);
        var edge = 120 * scale;
        for (var y = 8 * scale; y + edge < size.Y; y += edge + 8 * scale)
            for (var x = 8 * scale; x + edge < wide; x += edge + 8 * scale)
                draw.AddRectFilled(middle + new Vector2(x, y), middle + new Vector2(x + edge, y + edge), tile, rounding);
        draw.AddRectFilled(min + new Vector2(size.X - details, 0), min + size, panel, rounding);
        draw.AddText(min + new Vector2(size.X - details + 10 * scale, 10 * scale), ImGui.GetColorU32(palette.Muted), "Sample pane");
        dock.Draw(state, ref did);
    }

    private void DrawWidgets()
    {
        var scale = Theme.Current.Metrics.Scale;
        var draw = ImGui.GetWindowDrawList();
        var count = seats.Count - Fewest;
        ImGui.SetNextItemWidth(-1);
        if (Ui.Combo("##count", ref count, Counts))
            Show(count + Fewest);
        ImGui.Spacing();
        DrawRoles();

        BigButton.Draw("on", "Play with partners", FontAwesomeIcon.UserFriends, true, -1);
        BigButton.Draw("off", "Play here", FontAwesomeIcon.Play, false, -1);

        Card.Begin("card", "Sample card", FontAwesomeIcon.Heart);
        try
        {
            ImGui.TextWrapped("A card is as high as what is in it, and wrapped text ends at its padding.");
            Ui.Muted("Sample One plays Role A");
        }
        finally
        {
            Card.End();
        }
        ImGui.Spacing();

        if (Ui.IconTextButton(FontAwesomeIcon.Heart, "Burst"))
            Burst();
        ImGui.SameLine();
        Ui.ToggleButton("Drift", ref drift);
        ImGui.Spacing();
        DrawSamples(draw, scale);

        var (min, size) = (ImGui.GetWindowPos(), ImGui.GetWindowSize());
        if (burst)
            hearts.Burst(min + size / 2, 40);
        burst = false;
        if (drift)
            hearts.Drift(min, min + size, 5, 60);
        hearts.Draw(draw, min, min + size);
    }

    private void DrawRoles()
    {
        var widest = 0f;
        for (var role = 0; role < seats.Count; role++)
            widest = Math.Max(widest, ImGui.CalcTextSize(Roles[role]).X);
        var room = RoleSliders.NameRoom(widest);
        for (var row = 0; row < seats.Count; row++)
        {
            ImGui.PushID(row);
            ImGui.SetNextItemWidth(-room);
            Ui.Combo("##who", ref who[row], People);
            RoleSliders.Name(Roles[seats[row]], LibraryWindow.RoleColours[seats[row]], room);
            if (RoleSliders.Draw("##role", seats, row, LibraryWindow.RoleColours, who[row] == 0, out var to))
                seats.Move(row, to);
            Ui.Muted(Emotes[seats[row]]);
            ImGui.Spacing();
            ImGui.PopID();
        }
    }

    /// <summary>Gradient text, a glowing heart that beats, and a glow round a rectangle and a circle.</summary>
    private static void DrawSamples(ImDrawListPtr draw, float scale)
    {
        const string text = "Gradient text";
        using (Fonts.Heading())
        {
            Paint.GradientText(draw, ImGui.GetCursorScreenPos(), text, Paint.Pink, Paint.Violet);
            ImGui.Dummy(ImGui.CalcTextSize(text));
        }
        var at = ImGui.GetCursorScreenPos();
        var height = 76 * scale;
        ImGui.Dummy(new Vector2(1, height));
        var y = at.Y + height / 2;

        var heart = new Vector2(at.X + 44 * scale, y);
        var beat = Motion.Beat(ImGui.GetID("heart"), 1.1f);
        Hearts.Glow(draw, heart, 40 * scale, Paint.Fade(Paint.Pink, .5f + .3f * beat));
        Hearts.Draw(draw, heart, (40 + 6 * beat) * scale, Paint.Pink);

        var (min, max) = (new Vector2(at.X + 116 * scale, y - 18 * scale), new Vector2(at.X + 216 * scale, y + 18 * scale));
        Paint.Glow(draw, min, max, Paint.Fade(Paint.Violet, .5f), 10 * scale, 14 * scale);
        Paint.GradientRect(draw, min, max, Paint.Pink, Paint.Violet, 10 * scale);

        var circle = new Vector2(at.X + 266 * scale, y);
        Paint.Glow(draw, circle, 16 * scale, Paint.Fade(Paint.Pink, .5f), 14 * scale);
        Paint.GradientCircle(draw, circle, 16 * scale, Paint.Pink, Paint.Violet);
    }
}
