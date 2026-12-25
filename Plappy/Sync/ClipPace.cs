namespace Plappy.Sync;

/// <summary>
/// Whether a clip goes by the shared clock now. At another speed than its own, someone else plays it (Slappy's DPS speed or its climax), and it
/// is left alone; afterwards it goes on from where it is, as far from the clock as it got. Whoever comes after goes by that one's clock, with
/// their own lead: Slappy's climax holds everyone at the same time of the clip. No game access: the offline tests compile this file.
/// </summary>
internal sealed class ClipPace
{
    private const float SpeedTolerance = .005f;

    // Seconds ahead of the clock, over all rounds of a loop, so it means the same for one of another length.
    private double ahead;
    private ClipPace? joins;
    // A clip that has just been put on has no speed for a frame: that is no hold, until it has been seen running.
    private bool ran;
    // Its latest time, for one that plays once.
    private float seen;

    /// <summary>Whether someone else sets its speed.</summary>
    public bool Paced { get; private set; }

    /// <summary>Whether someone else has stopped it, or moves it frame by frame, as Slappy does at the height of its climax.</summary>
    public bool Frozen { get; private set; }

    /// <summary>Whether it goes along with someone else's as soon as it plays: theirs has to be asked first in that frame.</summary>
    public bool Joins => joins != null;

    /// <summary>Has the clip go along with someone else's once it plays again, at whatever speed that is by then.</summary>
    public void Join(ClipPace other) => (joins, Frozen) = (other, false);

    /// <summary>Whether someone else sets the speed of a clip that plays once, and it hasn't reached its end of <paramref name="duration"/> seconds yet.</summary>
    public bool Unfinished(float duration) => Paced && seen < duration - Phase.Tolerance;

    /// <summary>
    /// Where the clip should be <paramref name="elapsed"/> seconds after the start, or null to leave it alone. <paramref name="playing"/>: where
    /// it is and its speed, twice while it fades into itself. <paramref name="clock"/>: the clip of someone else that goes at its own speed.
    /// </summary>
    public float? Next(IReadOnlyList<(float Time, float Speed)> playing, double elapsed, float lead, float duration, bool loops, ClipPace? clock = null)
    {
        if (playing.Count > 0)
            seen = playing.Max(one => one.Time);
        if (!ran && playing.Any(one => one.Speed == 0))
            return null;
        ran |= playing.Count > 0;
        // Not into a clip that is held: whoever holds it moves it.
        var joining = joins != null && playing.Count > 0 && playing.All(one => one.Speed != 0);
        if (joining)
            (ahead, joins) = (joins!.ahead, null);
        var target = Phase.Target(elapsed + ahead, lead, duration, loops);
        if (joining)
            return target;
        foreach (var (time, speed) in playing)
            if (!(Math.Abs(speed - 1) <= SpeedTolerance))
            {
                GoOnFrom(time);
                (Paced, Frozen) = (true, speed == 0);
                return null;
            }
        Frozen = false;
        if (!Paced || playing.Count == 0)
            return target;
        Paced = false;
        if (clock != null)
        {
            ahead = clock.ahead;
            return Phase.Target(elapsed + ahead, lead, duration, loops);
        }
        var now = playing.MinBy(one => Math.Abs(Phase.Error(one.Time, target, duration, loops))).Time;
        GoOnFrom(now);
        return now;

        void GoOnFrom(float time) => ahead = loops ? ahead + Phase.Error(target, time, duration, loops) : time - elapsed - lead;
    }
}
