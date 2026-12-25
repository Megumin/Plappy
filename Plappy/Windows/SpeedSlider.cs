using Dalamud.Bindings.ImGui;
using LinkUi;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>
/// The animation's speed, in the panel and small in the dock. It shows the speed that was asked for until it is there: for someone who joined
/// that is once whoever started it answers, and without an answer it goes back.
/// </summary>
internal sealed class SpeedSlider
{
    // How long an answer may take, in milliseconds, and how close to the asked speed it is one.
    private const long Patience = 2000;
    private const float Close = .006f;

    private float? asked;
    private long until;

    /// <summary>The speed to show.</summary>
    public float Shown(PlayingState state) => asked ?? state.Speed;

    /// <summary>As wide as the item width.</summary>
    public void Draw(PlayingState state, ref PlayingActions did, bool small = false)
    {
        var now = Environment.TickCount64;
        var speed = Shown(state);
        var changed = FancySlider.Draw("##speed", ref speed, state.MinSpeed, state.MaxSpeed, state.SpeedProblem == null, small);
        var dragged = ImGui.IsItemActive();
        if (changed)
            did.Speed = speed;
        if (changed || dragged)
            (asked, until) = (speed, now + Patience);
        else if (asked is { } value && (MathF.Abs(value - state.Speed) < Close || now >= until))
            asked = null;
        if (!dragged)
            Ui.Tooltip(state.SpeedProblem ?? "How fast it plays, for everyone in it. It catches at 100 %; right-click goes back there.");
    }
}
