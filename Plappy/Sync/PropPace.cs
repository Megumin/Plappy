namespace Plappy.Sync;

/// <summary>A clip as it plays now, in seconds.</summary>
internal readonly record struct PlayingClip(float Time, float Speed, float Length);

/// <summary>
/// When a prop's clip goes by the body's: when it is as long, it was made to go with it. No game access: the offline tests compile this file.
/// </summary>
internal static class PropPace
{
    private const float SameLength = .05f, Apart = .1f;
    // At a restart the prop begins some tenths before the body: put back to the body's end, it would be over again.
    private const float Seam = .5f;

    /// <summary>The time to put the prop's clip at, or null to leave it.</summary>
    public static float? Time(PlayingClip prop, PlayingClip body, bool loops)
    {
        var seam = Math.Min(Seam, body.Length / 4);
        return Together(prop, body) && body.Time > seam && body.Time < body.Length - seam && Math.Abs(Phase.Error(prop.Time, body.Time, body.Length, loops)) > Apart ? body.Time : null;
    }

    /// <summary>The speed to give the prop's clip, or null to leave it: the body's, whoever sets that one.</summary>
    public static float? Speed(PlayingClip prop, PlayingClip body) => Together(prop, body) && !WrittenSpeeds.Same(prop.Speed, body.Speed) ? body.Speed : null;

    // One that stands still is over, or held by someone.
    private static bool Together(PlayingClip prop, PlayingClip body) => body.Length > 0 && Math.Abs(prop.Length - body.Length) <= SameLength && prop.Speed != 0 && body.Speed != 0;
}

/// <summary>
/// Whether to play an animation again for its prop. The game starts the prop's motion at one moment of the timeline, at the very beginning, and
/// skips it when the prop hasn't loaded by then: it stands still until the next round. An emote done by oneself brings it along with the way into
/// it; one played by Plappy begins without that.
/// </summary>
internal sealed class LateProp
{
    /// <summary>How long a prop may stand once it is drawn: its motion takes a moment to load, and may be meant to begin a little later.</summary>
    public const long Patience = 1000;

    private long since = -1;
    private bool done;

    /// <summary>The animation begins anew by itself.</summary>
    public void Reset() => (since, done) = (-1, false);

    /// <summary>Whether to now; only once, since more wouldn't help. <paramref name="stands"/>: the prop is there and has no motion.</summary>
    public bool Due(bool stands, long now)
    {
        if (!stands)
            since = -1;
        else if (since < 0)
            since = now;
        if (done || since < 0 || now - since < Patience)
            return false;
        return done = true;
    }
}
