using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>
/// The way from one window to another: a heart grows from the middle of the first until it covers it, then the second is there, the heart fades
/// where it was, and small ones fly out of the new window. The first draws <see cref="Cover"/> last, the second <see cref="Leave"/>.
/// </summary>
internal sealed class Curtain
{
    // In seconds: the heart covers everything, is seen like that for a moment, and is gone.
    private const float Grown = .32f, Swap = .36f, Gone = .72f;
    // The new window's lines come one after another.
    private const float LinesAt = .42f, LineGap = .07f, LineTime = .30f;

    /// <summary>How long it takes, the last line included.</summary>
    public const float Length = LinesAt + 2 * LineGap + LineTime;

    private readonly HeartParticles hearts = new();
    private bool held;
    // How far the hearts that fly out are when they are first drawn.
    private float? burst;
    // What the heart grew over.
    private Vector2 from, to;

    /// <summary>Seconds since it began.</summary>
    public float At { get; private set; } = Length;

    public void Start()
    {
        (held, At, burst) = (false, 0, null);
        hearts.Clear();
    }

    /// <summary>Ends at once, with every line in its place.</summary>
    public void Stop()
    {
        (held, At, burst) = (false, Length, null);
        hearts.Clear();
    }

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
    /// thing drawn, for it moves the cursor.
    /// </summary>
    public void Cover()
    {
        if (At >= Swap)
            return;
        var window = ImGuiP.GetCurrentWindow();
        (from, to) = (window.Pos, window.Pos + window.Size);
        var content = window.DC.CursorMaxPos;
        ImGui.SetCursorScreenPos(from);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 0);
        // Over the padding too.
        ImGui.PushClipRect(from, to, false);
        if (ImGui.BeginChild("##curtain", to - from, false, ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar))
            DrawHeart(ImGui.GetWindowDrawList());
        ImGui.EndChild();
        ImGui.PopClipRect();
        ImGui.PopStyleVar();
        window.DC.CursorMaxPos = content;
    }

    /// <summary>The heart as it fades where it was, and the small ones that fly out from the middle of the new window. They leave the window.</summary>
    public void Leave(Vector2 middle)
    {
        if (At < Swap || At >= Gone && burst == null && !hearts.Any)
            return;
        var viewport = ImGui.GetWindowViewport();
        var draw = ImGui.GetForegroundDrawList(viewport);
        if (At < Gone)
        {
            draw.PushClipRect(from, to, true);
            DrawHeart(draw);
            draw.PopClipRect();
        }
        if (burst is { } past)
        {
            hearts.Burst(middle, 70, 1.6f);
            for (; past > 0; past -= 1 / 60f)
                hearts.Step(1 / 60f);
            burst = null;
        }
        hearts.Draw(draw, viewport.Pos, viewport.Pos + viewport.Size, held);
    }

    private void DrawHeart(ImDrawListPtr draw)
    {
        // As wide as this, the largest circle inside it reaches the corners.
        var full = (to - from).Length() * 1.6f;
        var grown = Math.Min(1, At / Grown);
        var fading = Math.Clamp((At - Swap) / (Gone - Swap), 0, 1);
        var size = full * grown * grown * (1.6f - .6f * grown) * (1 + .2f * fading);
        var alpha = 1 - fading * fading * (3 - 2 * fading);
        var centre = (from + to) / 2;
        if (size < 1)
            return;
        // Two paler ones ahead of it.
        if (grown < 1)
            for (var i = 2; i > 0; i--)
                Hearts.Fill(draw, centre, size * (1 + .10f * i), Paint.Fade(Paint.Pink, .22f), Paint.Fade(Paint.Violet, .22f));
        Hearts.Fill(draw, centre, size, Paint.Fade(Paint.Pink, alpha), Paint.Fade(Paint.Violet, alpha));
    }
}
