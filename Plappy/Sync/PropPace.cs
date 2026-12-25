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

    /// <summary>
    /// The speed to give the prop's clip, or null to leave it: the body's, whoever sets that one. <paramref name="rate"/>: what the body's timeline
    /// goes at when the prop's doesn't go along.
    /// </summary>
    public static float? Speed(PlayingClip prop, PlayingClip body, float rate = 1) =>
        Together(prop, body) && !WrittenSpeeds.Same(prop.Speed, body.Speed * rate) ? body.Speed * rate : null;

    // One that stands still is over, or held by someone.
    private static bool Together(PlayingClip prop, PlayingClip body) => body.Length > 0 && Math.Abs(prop.Length - body.Length) <= SameLength && prop.Speed != 0 && body.Speed != 0;
}
