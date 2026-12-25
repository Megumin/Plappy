using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>
/// The way from one window to another: a heart grows from the middle of the first until it covers it, then the second is there, the heart shrinks
/// into it, and small ones fly out. Or just the first one's outline goes there (<see cref="Shrink"/>). The first draws <see cref="Cover"/> last,
/// the second <see cref="Leave"/>.
/// </summary>
internal sealed class Curtain
{
    // In seconds: the heart covers everything, is seen like that for a moment, and is gone.
    private const float Grown = .32f, Swap = .36f, Gone = .72f;
    // How long the outline takes.
    private const float Shrinks = .2f;
    // The new window's lines come one after another.
    private const float LinesAt = .42f, LineGap = .07f, LineTime = .30f;

    /// <summary>How long it takes, the last line included.</summary>
    public const float Length = LinesAt + 2 * LineGap + LineTime;

    private readonly HeartParticles hearts = new();
    private bool held;
    private float shrunk = Shrinks;
    // How far the hearts that fly out are when they are first drawn.
    private float? burst;
    // The first window, from corner to corner.
    private Vector2 from, to;

    /// <summary>Seconds since it began.</summary>
    public float At { get; private set; } = Length;

    public void Start()
    {
        (held, At, burst, shrunk) = (false, 0, null, Shrinks);
        hearts.Clear();
    }

    /// <summary>Ends at once, with every line in its place.</summary>
    public void Stop()
    {
        (held, At, burst, shrunk) = (false, Length, null, Shrinks);
        hearts.Clear();
    }

    /// <summary>The second window is there now, and the first one's outline shrinks to it.</summary>
    public void Shrink() => shrunk = 0;

    /// <summary>For the preview: holds it at a moment. Whether the second window is there by then.</summary>
    public bool Hold(float seconds)
    {
        Start();
        (held, At) = (true, Math.Clamp(seconds, 0, Length));
        burst = At >= Swap ? At - Swap : null;
        return At >= Swap;
    }

    /// <summary>Goes on by the frame's time. True in the one frame in which the second window takes the first's place.</summary>
    public bool Step()
    {
        shrunk = Math.Min(Shrinks, shrunk + Math.Min(ImGui.GetIO().DeltaTime, .05f));
        if (held || At >= Length)
            return false;
        var before = At;
        // A frame that hangs, as when an animation is started, must not skip the look of it.
        At += Math.Min(ImGui.GetIO().DeltaTime, .05f);
        if (before >= Swap || At < Swap)
            return false;
        burst = 0;
        return true;
    }

    /// <summary>How far one of the new window's three lines has come: 0 not there yet, 1 in its place.</summary>
    public float Entered(int line)
    {
        var part = Math.Clamp((At - LinesAt - line * LineGap) / LineTime, 0, 1);
        return 1 - MathF.Pow(1 - part, 3);
    }

    /// <summary>
    /// The heart as it grows, over all of the window that is being drawn, in a child of its own so it lies above the others in it: the last
    /// thing drawn, for it moves the cursor. Call it in the content below the window's header, and also when nothing grows.
    /// </summary>
    public void Cover()
    {
        var window = ImGuiP.GetCurrentWindow();
        var root = window.RootWindow;
        (from, to) = (root.Pos, root.Pos + root.Size);
        if (At >= Swap)
            return;
        // The header is drawn by now, and everything in the window's children comes above it.
        root.DrawList.PushClipRect(from, to with { Y = window.Pos.Y }, false);
        DrawGrowing(root.DrawList);
        root.DrawList.PopClipRect();
        var content = window.DC.CursorMaxPos;
        ImGui.SetCursorScreenPos(window.Pos);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 0);
        // Over the padding too.
        ImGui.PushClipRect(window.Pos, window.Pos + window.Size, false);
        if (ImGui.BeginChild("##curtain", window.Size, false, ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar))
            DrawGrowing(ImGui.GetWindowDrawList());
        ImGui.EndChild();
        ImGui.PopClipRect();
        ImGui.PopStyleVar();
        window.DC.CursorMaxPos = content;
    }

    /// <summary>The heart as it shrinks into the new window, which is at a place, and the small ones that fly out of its middle; or the outline.</summary>
    public void Leave(Vector2 at, Vector2 size)
    {
        if (shrunk < Shrinks)
            DrawOutline(at, at + size);
        if (At < Swap || At >= Gone && burst == null && !hearts.Any)
            return;
        var viewport = ImGui.GetWindowViewport();
        var draw = ImGui.GetForegroundDrawList(viewport);
        if (At < Gone)
            DrawShrinking(draw, at + size / 2);
        if (burst is { } past)
        {
            hearts.Burst(at + size / 2, 70, 1.6f);
            for (; past > 0; past -= 1 / 60f)
                hearts.Step(1 / 60f);
            burst = null;
        }
        hearts.Draw(draw, viewport.Pos, viewport.Pos + viewport.Size, held);
    }

    // As wide as this, the largest circle inside the heart reaches the first window's corners.
    private float Full => (to - from).Length() * 1.6f;

    private void DrawGrowing(ImDrawListPtr draw)
    {
        var grown = Math.Min(1, At / Grown);
        var size = Full * grown * grown * (1.6f - .6f * grown);
        var centre = (from + to) / 2;
        if (size < 1)
            return;
        // Two paler ones ahead of it.
        if (grown < 1)
            for (var i = 2; i > 0; i--)
                Hearts.Fill(draw, centre, size * (1 + .10f * i), Paint.Fade(Paint.Pink, .22f), Paint.Fade(Paint.Violet, .22f));
        Hearts.Fill(draw, centre, size, Paint.Pink, Paint.Violet);
    }

    private void DrawShrinking(ImDrawListPtr draw, Vector2 middle)
    {
        var gone = (At - Swap) / (Gone - Swap);
        var left = (1 - gone) * (1 - gone) * (1 - gone);
        var alpha = 1 - gone * gone;
        // It covers more than the window at first: let out of it only as it gets smaller than that.
        var beyond = new Vector2(Full * gone * gone);
        draw.PushClipRect(from - beyond, to + beyond, false);
        Hearts.Fill(draw, Vector2.Lerp(middle, (from + to) / 2, left), Full * left, Paint.Fade(Paint.Pink, alpha), Paint.Fade(Paint.Violet, alpha));
        draw.PopClipRect();
    }

    private void DrawOutline(Vector2 min, Vector2 max)
    {
        var left = 1 - shrunk / Shrinks;
        (min, max) = (Vector2.Lerp(min, from, left * left * left), Vector2.Lerp(max, to, left * left * left));
        var draw = ImGui.GetForegroundDrawList(ImGui.GetWindowViewport());
        var rounding = Theme.Current.Metrics.WindowRounding;
        Paint.GradientRect(draw, min, max, Paint.Fade(Paint.Pink, .30f * left), Paint.Fade(Paint.Violet, .30f * left), rounding);
        draw.AddRect(min, max, ImGui.GetColorU32(Paint.Fade(Paint.Pink, .9f * left)), rounding, ImDrawFlags.None, 1.5f * Theme.Current.Metrics.Scale);
    }
}
