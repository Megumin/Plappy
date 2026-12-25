namespace Plappy.Sync;

/// <summary>What to do for someone whose emote plays once.</summary>
internal enum OnceStep
{
    /// <summary>Nothing: it is over for this round, or their own emote still has to arrive.</summary>
    Wait,

    /// <summary>It plays: its clip goes by the shared clock.</summary>
    Keep,

    /// <summary>It is to begin now, whatever they play.</summary>
    Start,
}

/// <summary>
/// An emote that plays once, round by round, for one person: it begins once in each and then runs out. The game takes it off some tenths before
/// the clip's end, to blend into what comes next, by where the clip is: begun again that late and put where the others are, it would be taken off
/// at once, over and over. So one that has run out stays off until the next round. Only one that was taken off in the middle comes back. No game
/// access: the offline tests compile this file.
/// </summary>
internal sealed class OnceRound
{
    /// <summary>How long someone's own emote has to arrive before it is played for them.</summary>
    public const long OwnTime = 1200;

    /// <summary>How long one played from here may be away, as in a redraw, before it is played again.</summary>
    public const long Retry = 500;

    /// <summary>Seconds before the clip's end that it is on for sure: the game's blend takes about 0.4.</summary>
    public const float Blend = .5f;

    // Seconds before the clip's end from which on it counts as run out: more than the blend, also when the last look at it was a while ago.
    private const float Fade = 1;

    // Early: the emote of the next round is there already, by a clock ahead of this one.
    private bool due = true, began, early;
    // Since when the round goes on without it: its begin, or when it was last seen.
    private long since = -1;
    private PlayingClip seen;
    private float length;

    /// <summary>Whether it has run out in this round.</summary>
    public bool Over { get; private set; }

    /// <summary>The next round begins.</summary>
    public void Next(long now) => (due, began, early, since, Over) = (!early, early, false, now, false);

    /// <summary>They are left alone now, or not here: their own emote gets its time to arrive once they are back.</summary>
    public void Away(long now) => since = now;

    /// <param name="shows">Whether they play the emote's timeline.</param>
    /// <param name="clip">Where its clip is; null while there is none.</param>
    /// <param name="ours">Whether it is played for them here: then there is no emote of their own to wait for.</param>
    /// <param name="clock">Where the clip should be by the shared clock, in seconds.</param>
    public OnceStep Step(bool shows, PlayingClip? clip, bool ours, double clock, long now)
    {
        if (since < 0)
            since = now;
        if (shows && clip is { } playing)
        {
            length = playing.Length;
            // Until its first half was seen it may still be the clip of the round before.
            if (began |= playing.Time < length / 2)
                seen = playing;
        }
        var late = Math.Min(Fade, Math.Max(Blend, length / 2));
        if (due)
        {
            if (ours)
                return Start();
            if (!(shows && began))
            {
                if (now - since <= OwnTime)
                    return OnceStep.Wait;
                if (!shows)
                    return Start();
                // Still on, it isn't the round before's: their own runs already, and starting it over wouldn't help one without its clip.
                (began, seen) = (clip != null, clip ?? default);
            }
            due = false;
        }
        early = shows && !ours && Over && (early || clip is { } next && next.Time < length / 2);
        if (shows)
        {
            since = now;
            if (early)
                return OnceStep.Wait;
            // The game may also leave it on, standing at its end.
            Over = began && seen.Speed == 0 && seen.Time >= length - Phase.Tolerance;
            return Over ? OnceStep.Wait : OnceStep.Keep;
        }
        Over |= began && length - seen.Time <= late;
        return !Over && (length == 0 || length - clock > late) && now - since > (ours ? Retry : OwnTime) ? Start() : OnceStep.Wait;

        OnceStep Start()
        {
            (due, began, since) = (false, false, now);
            return OnceStep.Start;
        }
    }
}
