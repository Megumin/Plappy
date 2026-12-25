using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using LinkUi;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>
/// The small panel that is there while an animation plays. It has no title bar and is moved by its background; ImGui keeps where it is and how
/// wide, and it is always as high as what is in it.
/// </summary>
internal sealed class PlayingWindow : Window
{
    public delegate void Act(in PlayingActions did);

    // At 100 %.
    private const float Least = 320, Most = 480, Folded = 96;

    private readonly PlayingState state;
    private readonly Curtain curtain;
    private readonly Act act;
    private readonly string beside;

    // In pixels; 0 before the first frame.
    private float tall;
    // Where it has to go so that it isn't below the screen.
    private Vector2? next;
    // Where it was before it had to go up, and where that put it: it goes back down as it gets lower, unless it was moved since.
    private (float From, float Put)? raised;

    /// <summary>What the user does goes to <paramref name="act"/>. The first time ever it opens at the corner of the window named <paramref name="beside"/>.</summary>
    public PlayingWindow(string name, string beside, PlayingState state, Curtain curtain, Act act)
        : base(name, ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoDocking)
    {
        (this.beside, this.state, this.curtain, this.act) = (beside, state, curtain, act);
        // It is there to stay open, and comes and goes by itself.
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
    }

    public PlayingView View { get; } = new();

    /// <summary>The window on screen when it was last drawn; empty before.</summary>
    public (Vector2 At, Vector2 Size) Place { get; private set; }

    /// <summary>Lets go of whoever is being moved.</summary>
    public override void OnClose() => act(default);

    public override void PreDraw()
    {
        var scale = Theme.Current.Metrics.Scale;
        var height = tall > 0 ? tall : Folded * scale;
        if (tall == 0)
        {
            if (ImGuiP.FindWindowByName(beside) is { IsNull: false } other)
                ImGui.SetNextWindowPos(other.Pos, ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowSize(new Vector2(Least * scale, height), ImGuiCond.FirstUseEver);
        }
        ImGui.SetNextWindowSizeConstraints(new Vector2(Least * scale, height), new Vector2(Most * scale, height));
        if (next is { } at)
            ImGui.SetNextWindowPos(at, ImGuiCond.Always);
        next = null;
        ImGui.PushStyleColor(ImGuiCol.Border, Theme.Current.Palette.WindowBorder);
    }

    public override void PostDraw() => ImGui.PopStyleColor();

    public override void Draw()
    {
        Place = (ImGui.GetWindowPos(), ImGui.GetWindowSize());
        var did = new PlayingActions();
        View.Draw(state, ref did, curtain);
        Fit();
        // From where it will be: what is in it can have changed while it was closed, and its height is a frame late.
        curtain.Leave((next ?? Place.At) + new Vector2(Place.Size.X, tall) / 2);
        act(did);
    }

    /// <summary>The next frame's height, and place if it would be below the screen. The cursor is below the content.</summary>
    private void Fit()
    {
        var at = ImGui.GetWindowPos();
        var (top, high) = Area();
        var needed = Math.Min(high, MathF.Ceiling(ImGui.GetCursorScreenPos().Y + ImGui.GetScrollY() - ImGui.GetStyle().ItemSpacing.Y + ImGui.GetStyle().WindowPadding.Y - at.Y));
        if (needed == tall)
            return;
        tall = needed;
        var wanted = raised is { } before && before.Put == at.Y ? before.From : at.Y;
        var y = MathF.Round(Math.Max(top, Math.Min(wanted, top + high - tall)));
        raised = y < wanted ? (wanted, y) : null;
        if (y != at.Y)
            next = at with { Y = y };
    }

    /// <summary>The top and the height of the screen it is on, without the taskbar.</summary>
    private static (float Top, float Height) Area()
    {
        // With windows that can leave the game, one outside it has a viewport of just its own size.
        if ((ImGui.GetIO().ConfigFlags & ImGuiConfigFlags.ViewportsEnable) != 0 && ImGuiP.GetViewportPlatformMonitor(ImGui.GetWindowViewport()) is { IsNull: false } monitor && monitor.WorkSize.Y > 0)
            return (monitor.WorkPos.Y, monitor.WorkSize.Y);
        var main = ImGui.GetMainViewport();
        return (main.WorkPos.Y, main.WorkSize.Y);
    }
}
