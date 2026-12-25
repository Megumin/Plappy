namespace Plappy.Sync;

/// <summary>
/// Sees a looping clip begin again, by its time from look to look: the moment the next animation can start without a cut in the middle. No game
/// access: the offline tests compile this file.
/// </summary>
/// <param name="inPlace">See <see cref="InPlace"/>.</param>
internal sealed class LoopWatch(bool inPlace = LoopWatch.InPlace)
{
    /// <summary>
    /// Whether the game loops a clip within one control: then a new control is a clip put on again, and no loop. If it makes a new one for every
    /// loop, this has to be false: a clip that begins on another control counts too, and one put on again passes for a loop.
    /// </summary>
    public const bool InPlace = true;

    // Seconds. A pose that is one still picture has no beginning to wait for, and a shorter loop could go round between two looks.
    private const float Still = .2f;
    // The part of a clip at each of its ends that counts as next to where it begins again.
    private const float Edge = .1f;

    private int who;
    // Only ever compared.
    private nint on;
    private float length;
    private float? last;
    private bool back;

    /// <summary>Whether a control at this time and speed has only just been put on, and isn't to be looked at yet. A still picture is always there.</summary>
    public static bool Begins(float time, float speed, float duration) => InPlace && time == 0 && speed == 0 && duration >= Still;

    /// <summary>Whether the clip of <paramref name="person"/> has begun again since the last look.</summary>
    public bool Next(int person, nint control, float time, float duration)
    {
        if (!(duration >= Still))
            return true;
        if (last is not { } before || person != who || inPlace && control != on || duration != length)
        {
            (who, on, length, last, back) = (person, control, duration, time, false);
            return false;
        }
        last = time;
        // Put back in time across its beginning, it passes that a second time.
        if (time - before > duration / 2)
            back |= before < duration * Edge && time > duration * (1 - Edge);
        if (before - time <= duration / 2)
            return false;
        (var again, back) = (back, false);
        return !again;
    }

    /// <summary>The clip isn't there now: where it comes back says nothing.</summary>
    public void Lose() => (last, back) = (null, false);
}
