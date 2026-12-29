namespace Plappy.Sync;

/// <summary>One real emote or seated pose. A loop Plappy started can carry on after Stop and through a redraw.</summary>
internal sealed class MoveLoop
{
    private (bool Seated, byte Param, byte Pose)? current;
    private bool fromPlappy, dismissed;

    public int Generation { get; private set; }

    /// <summary>True when the loop changed and its position and drag state must be read afresh.</summary>
    public bool Observe((bool Seated, byte Param, byte Pose)? loop, bool playing)
    {
        if (loop == current)
            return false;
        current = loop;
        fromPlappy = playing;
        dismissed = false;
        Generation++;
        return true;
    }

    public void Dismiss() => dismissed = true;

    public bool Show(bool enabled, bool busy)
    {
        if (!enabled)
            dismissed = false;
        return enabled && !busy && current != null && !fromPlappy && !dismissed;
    }
}
