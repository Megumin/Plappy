namespace Plappy.Sync;

/// <summary>
/// Someone in the animation whom Slappy is asked to leave in place. No game access: the offline tests compile this file.
/// </summary>
/// <param name="Ready">Whether their files are on, so the animation plays on them at all.</param>
/// <param name="Away">Whether they went on to something else on purpose.</param>
/// <param name="Plays">Whether the animation's clip is on them and shows. The one leading into it goes at its own speed.</param>
internal readonly record struct HeldActor(int Index, bool Ready, bool Away, bool Plays)
{
    /// <summary>
    /// Whose clip Plappy keeps at the animation's speed. Slappy puts that speed back on whoever it is told for, so nobody else may be named: their
    /// own emote would stay at it. Asked every tick: <paramref name="last"/> comes back while they are the same.
    /// </summary>
    public static int[] Kept(IEnumerable<HeldActor> people, int[] last)
    {
        var kept = people.Where(person => person is { Index: >= 0, Ready: true, Away: false, Plays: true }).Select(person => person.Index);
        return kept.SequenceEqual(last) ? last : [.. kept];
    }
}
