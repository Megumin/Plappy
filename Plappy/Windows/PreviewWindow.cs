using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Sync;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>
/// For development only: the widgets of <c>Fancy</c> with made-up data, so their look can be checked on a screenshot. The library lists the
/// user's mods and must never be on one.
/// </summary>
internal sealed class PreviewWindow : ToolWindow
{
    public const int Fewest = 2, Most = 4;

    private static readonly string[] Counts = ["2 roles", "3 roles", "4 roles"];
    private static readonly string[] Roles = ["Role A", "Role B", "Role C", "Role D"];
    private static readonly string[] Emotes = ["Sample emote A", "Sample emote B", "Sample emote C", "Sample emote D"];
    private static readonly string[] People = ["You", "Sample One", "Sample Two", "Sample Three"];

    private readonly HeartParticles hearts = new();
    private readonly int[] who = [0, 1, 2, 3];
    private RoleSeats seats = new(3);
    private bool burst, drift;

    public PreviewWindow() : base("Plappy preview###plappy-preview")
    {
        Size = new Vector2(420, 700);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    /// <summary>The window on screen when it was last drawn; empty before.</summary>
    public (Vector2 At, Vector2 Size) Place { get; private set; }

    /// <summary>The role each row sits on.</summary>
    public int[] Seats => seats.ToArray();

    /// <summary>Begins again with so many roles, everyone on their own.</summary>
    public void Show(int roles) => seats = new RoleSeats(roles);

    /// <summary>A burst of hearts in the next frame.</summary>
    public void Burst() => burst = true;

    protected override void DrawContent()
    {
        var scale = Theme.Current.Metrics.Scale;
        var root = ImGuiP.GetCurrentWindow().RootWindow;
        Place = (root.Pos, root.Size);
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
            hearts.Burst(min + size / 2, 40, LibraryWindow.RoleColours);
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
