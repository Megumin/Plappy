namespace Plappy.Sync;

/// <summary>
/// The shared clock of an animation: <paramref name="At"/> seconds into it at <paramref name="Since"/> (Unix ms), and from there on as fast as
/// <paramref name="Rate"/> says. Every client goes by the same three numbers, so a change of speed keeps them together. No game access: the
/// offline tests compile this file.
/// </summary>
internal readonly record struct Pace(double At, float Rate, long Since)
{
    public const float Slowest = .25f, Fastest = 2;

    /// <summary>At its own speed from <paramref name="start"/> on.</summary>
    public static Pace From(long start) => new(0, 1, start);

    /// <summary>A speed within the limits, in the digits a packet tells: with more here than there, two clients would drift apart.</summary>
    public static float Fit(float rate) => (float)Math.Round(Math.Clamp(rate, Slowest, Fastest), 4);

    /// <summary>Seconds into the animation; below 0 before its start.</summary>
    public double Seconds(long now) => At + (double)Rate * (now - Since) / 1000;

    /// <summary>At another speed from now on, going on from where it is.</summary>
    public Pace Turn(float rate, long now) => new(Seconds(now), rate, now);

    /// <summary>From <paramref name="seconds"/> into the animation on, at the speed it has.</summary>
    public Pace SkipTo(double seconds, long now) => new(seconds, Rate, now);
}
