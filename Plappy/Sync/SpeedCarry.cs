namespace Plappy.Sync;

/// <summary>
/// Takes Slappy's DPS speed along from one animation to the next. Slappy goes back to 1 whenever a DPS begins after none or the last one ends, in
/// its next frame, so the speed is set once the next animation's have run for a moment, and only this once. No game access: the offline tests
/// compile this file.
/// </summary>
internal sealed class SpeedCarry
{
    // Someone else's next animation begins only once the user has said yes to it.
    private const long Wait = 30_000;
    private const long Every = 100, Settled = 500;

    private float? speed;
    private long until, next;
    // Since when a DPS runs; null while none does.
    private long? since;

    /// <summary>
    /// An animation ends while Slappy is at <paramref name="current"/>. <paramref name="follows"/>: for another one. A speed that waits still, as
    /// after an animation without a DPS, goes on waiting.
    /// </summary>
    public void End(float current, bool follows, long now)
    {
        if (!follows)
            speed = null;
        else if (!WrittenSpeeds.Same(current, 1))
            speed = current;
        (until, since) = (now + Wait, null);
    }

    /// <summary>An animation begins: after a while it isn't the one that was to follow.</summary>
    public void Begin(long now)
    {
        if (now > until)
            speed = null;
    }

    public void Forget() => speed = null;

    /// <summary>Whether <see cref="Next"/> has to be asked now: there is a speed to set, and it is a while since the last time.</summary>
    public bool Asks(long now)
    {
        if (speed == null || now < next)
            return false;
        next = now + Every;
        return true;
    }

    /// <summary>
    /// What to set Slappy to now, or null. <paramref name="running"/>: whether one of the animation's DPS runs. At another speed than 1 by then,
    /// someone has set it since, or it never went back.
    /// </summary>
    public float? Next(bool running, float current, long now)
    {
        if (!running)
            since = null;
        else if (now - (since ??= now) >= Settled)
        {
            var due = speed;
            speed = null;
            return WrittenSpeeds.Same(current, 1) ? due : null;
        }
        return null;
    }
}
