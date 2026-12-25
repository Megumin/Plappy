using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>
/// A slider for a speed that someone else sets. It shows the speed that was asked for until it is there: for someone who joined an animation
/// that is once whoever started it answers, and without an answer it goes back.
/// </summary>
internal sealed class SpeedSlider(string id, string tip, bool small = false, Vector4? from = null, Vector4? to = null)
{
    /// <summary>What the animation's own speed says.</summary>
    public const string Animation = "How fast it plays, for everyone in it. It catches at 100 %; right-click goes back there.";

    // How long an answer may take, in milliseconds, and how close to the asked speed it is one.
    private const long Patience = 2000;
    private const float Close = .006f;

    private float? asked;
    private long until;

    /// <summary>The speed to show.</summary>
    public float Shown(float speed) => asked ?? speed;

    /// <summary>
    /// As wide as the item width. The speed to ask for in this frame, or null; <paramref name="why"/> is said while it is disabled, and
    /// <paramref name="note"/> in place of the usual tip.
    /// </summary>
    public float? Draw(float speed, float min, float max, bool enabled, string? why, string? note = null)
    {
        var now = Environment.TickCount64;
        var shown = Shown(speed);
        var changed = FancySlider.Draw(id, ref shown, min, max, enabled, small, from, to);
        var dragged = enabled && ImGui.IsItemActive();
        if (changed || dragged)
            (asked, until) = (shown, now + Patience);
        else if (asked is { } value && (MathF.Abs(value - speed) < Close || now >= until))
            asked = null;
        if (!dragged && (enabled ? note ?? tip : why) is { } text)
            Ui.Tooltip(text);
        return changed ? shown : null;
    }
}
