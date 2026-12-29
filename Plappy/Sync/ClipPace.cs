namespace Plappy.Sync;

/// <summary>
/// Whether a clip goes by the shared clock now. Slappy can take over speed and hold everyone at the same clip time. When they move again
/// the first clip goes on from where it is and the others follow with their own leads. No game access: the offline tests compile this file.
/// </summary>
/// <param name="speeds">What Plappy wrote on the clip before, when that is known.</param>
internal sealed class ClipPace(WrittenSpeeds? speeds = null)
{
    // Seconds ahead of the clock, over all rounds of a loop, so it means the same for one of another length.
    private double ahead;
    private ClipPace? joins;
    // A clip that has just been put on has no speed for a frame: that is no hold, until it has been seen running.
    private bool ran;
    // Its latest time, for one that plays once.
    private float seen;
    // The controls of the last look, which are only ever compared, and the frame it was in.
    private HashSet<nint> there = [];
    private uint looked;
    private bool heldBySlappy;
    private uint? leadingFrame;

    /// <summary>The speeds Plappy wrote on it, which are its own wherever they come from.</summary>
    public WrittenSpeeds Written { get; } = speeds ?? new WrittenSpeeds();

    /// <summary>What to set its speed to, by the last <see cref="Next"/>; null to leave it alone.</summary>
    public float? Speed { get; private set; }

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
    /// The same, by the controls the clip is on. One that is there for the first time stands for that frame, which is nobody's hold, wherever it
    /// stands: a plugin that keeps an actor's pose over a redraw, as Instant Pose does, puts each new one where the clip was before. Taken for a
    /// hold, the clip would go on from there, behind the clock, and an emote that plays once would be over again as soon as it begins.
    /// </summary>
    /// <param name="frame">The game's count of frames: a control may get the address of one from before a redraw, when nobody looked.</param>
    /// <param name="group">The clips in this animation, including any that Slappy still paces after a hold.</param>
    public float? Next(uint frame, IReadOnlyList<(nint Control, float Time, float Speed)> playing, double elapsed, float lead, float duration,
        bool loops, ClipPace? clock = null, float rate = 1, bool theirs = false, IEnumerable<ClipPace>? group = null)
    {
        if (frame != looked + 1)
            there.Clear();
        List<(float, float)> shown = [.. playing.Select(one => (one.Speed == 0 && !there.Contains(one.Control) ? 0 : one.Time, one.Speed))];
        (there, looked) = ([.. playing.Select(one => one.Control)], frame);
        var target = Next(shown, elapsed, lead, duration, loops, clock, rate, theirs);
        // Slappy stops writing time before it gives up speed. With DPS speed set it may keep speed for the rest of the animation.
        // Only clips coming out of its hold share this clock. Never follow a frame from before a redraw or move a held control.
        heldBySlappy = theirs && (heldBySlappy || Frozen);
        if (!heldBySlappy || Frozen || target != null || playing.Count == 0 || playing.Any(one => one.Speed <= 0))
            return target;
        var first = group?.FirstOrDefault(other => other.leadingFrame == frame);
        if (first == null)
        {
            leadingFrame = frame;
            return null;
        }
        ahead = first.ahead;
        return Phase.Target(elapsed + ahead, lead, duration, loops);
    }

    /// <summary>
    /// Where the clip should be <paramref name="elapsed"/> seconds into the animation, or null to leave it alone; its speed is then in
    /// <see cref="Speed"/>. <paramref name="playing"/>: where it is and its speed, twice while it fades into itself. <paramref name="clock"/>:
    /// the clip of someone else that goes at its own speed. <paramref name="rate"/>: how fast the animation goes. <paramref name="theirs"/>:
    /// someone else says that they set its speed now, whatever that comes to. Without that word it goes by the speed.
    /// </summary>
    public float? Next(IReadOnlyList<(float Time, float Speed)> playing, double elapsed, float lead, float duration, bool loops, ClipPace? clock = null, float rate = 1, bool theirs = false)
    {
        Speed = null;
        // They are told the rate, and put it back as they let go: as good as written here, also when the next one is set in that very frame.
        if (theirs)
            Written.Write(rate, false);
        if (playing.Count > 0)
            seen = playing.Max(one => one.Time);
        // Put on again in the middle of the animation, it stands at its very beginning for that frame. Taken for a hold, it would go on from there,
        // behind the clock.
        // One that has played once stands at its end until it is put on again, which is nobody's hold either.
        if (playing.Any(Rests))
        {
            playing = [.. playing.Where(one => !Rests(one))];
            if (playing.Count == 0)
                return null;
        }
        if (!ran && playing.Any(one => one.Speed == 0))
            return null;
        ran |= playing.Count > 0;
        // Someone else's speed may come past the rate as the user changes one of them. That gives nothing back: what they put back is what was
        // written before.
        var others = playing.Where(one => theirs || !Written.Has(one.Speed) && (Paced || !WrittenSpeeds.Same(one.Speed, rate))).Select(one => ((float Time, float Speed)?)one).FirstOrDefault();
        // Not into a clip that is held: whoever holds it moves it.
        var joining = joins != null && playing.Count > 0 && playing.All(one => one.Speed != 0);
        if (joining)
            (ahead, joins) = (joins!.ahead, null);
        var target = Phase.Target(elapsed + ahead, lead, duration, loops);
        if (joining)
        {
            (Paced, Frozen) = (others != null, false);
            if (others == null)
                Write();
            return target;
        }
        if (others is var (time, speed))
        {
            GoOnFrom(time);
            (Paced, Frozen) = (true, speed == 0);
            return null;
        }
        Frozen = false;
        // Out of sight, whoever has set its speed may still put back the one from before.
        if ((Paced || theirs) && playing.Count == 0)
            return target;
        Write();
        if (!Paced)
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

        bool Rests((float Time, float Speed) one) => one.Speed == 0 && (one.Time == 0 || !loops && !theirs && one.Time >= duration - Phase.Tolerance);

        void Write()
        {
            Written.Write(rate, playing.Count > 0 && playing.All(one => one.Speed == Written.Last));
            Speed = rate;
        }

        void GoOnFrom(float time) => ahead = loops ? ahead + Phase.Error(target, time, duration, loops) : time - elapsed - lead;
    }
}
