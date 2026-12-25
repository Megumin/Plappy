namespace Plappy.Sync;

/// <summary>
/// Whose timelines the game runs at the animation's speed, by the character's address. Only those named last have one: the game gives an address
/// again. No game access: the offline tests compile this file.
/// </summary>
internal sealed class TimedActors
{
    // Read in the middle of the game's update, so it is only ever replaced as a whole.
    private volatile TimedActor[] all = [];

    /// <summary>These and nobody else go at <paramref name="rate"/>. At 1 there is nothing to change on anyone.</summary>
    public void Set(IReadOnlyList<nint> addresses, float rate)
    {
        nint[] timed = rate == 1 ? [] : [.. addresses.Where(address => address != 0).Distinct()];
        // Those who stay keep what the game had for them.
        if (!timed.SequenceEqual(all.Select(actor => actor.Address)))
            all = [.. timed.Select(address => Of(address) ?? new TimedActor(address))];
        foreach (var actor in all)
            actor.Rate = rate;
    }

    /// <summary>The one at an address; null for whoever has no speed from Plappy.</summary>
    public TimedActor? Of(nint address)
    {
        foreach (var actor in all)
            if (actor.Address == address)
                return actor;
        return null;
    }
}

/// <summary>One of them, with the speed the game has for them by itself.</summary>
internal sealed class TimedActor(nint address)
{
    private float own;
    private float put = float.NaN;

    public nint Address { get; } = address;
    public float Rate { get; set; } = 1;

    /// <summary>
    /// What the game is to find in the field before it computes. It leaves the field alone while its own clock stands still: with Plappy's result
    /// in it, the rate would come on top of itself every frame.
    /// </summary>
    public float Before(float there) => there == put ? own : there;

    /// <summary>What goes in the field for what the game computed. A 0, whoever it is from, stays one.</summary>
    public float After(float computed) => put = (own = computed) * Rate;
}
