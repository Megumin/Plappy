namespace Plappy.Sync;

/// <summary>
/// One entry of a playlist as it is told: its id, what it plays, the seconds its timer runs and when it was added (Unix seconds, on its owner's
/// clock). <paramref name="Role"/>: in the host's packet, the place in the roles of whoever added it, since only the host hears from everyone.
/// <paramref name="Away"/>: they can't start it now, so the others' go before it. <paramref name="Out"/>: whom of the animation that plays it
/// leaves out, a bit for each of its roles; 0 also from a Plappy that doesn't tell.
/// </summary>
internal sealed record QueueEntry(string Id, string Title, int Wait, long Added, int Role = 0, bool Away = false, int Out = 0);

/// <summary>What someone tells of the playlist: how many entries of their own there are, and the first ones.</summary>
internal sealed record ToldQueue(int Count, IReadOnlyList<QueueEntry> Entries)
{
    /// <summary>The most entries a packet tells.</summary>
    public const int Most = 3;
    public const int MaxCount = 999, MaxWait = 86_400, TitleLength = 20;

    public bool Equals(ToldQueue? other) => other != null && Count == other.Count && Entries.SequenceEqual(other.Entries);

    public override int GetHashCode() => HashCode.Combine(Count, Entries.Count);
}

/// <summary>Someone else's entries as far as they are known here. <paramref name="Offset"/>: this clock less theirs, in milliseconds.</summary>
internal sealed record QueueOf(string Uid, int Count, IReadOnlyList<QueueEntry> Entries, long Offset);

/// <summary>An entry in its place in everyone's order.</summary>
internal readonly record struct Queued(string Uid, QueueEntry Entry, long Offset);

/// <summary>One entry of the playlist for the window. <paramref name="Owner"/> is empty when you play alone or in GPose.</summary>
/// <param name="Here">Whether it belongs where you are, in GPose or outside; one that doesn't is passed over. Always so for the others'.</param>
/// <param name="Away">
/// Passed over until its owner is back from GPose, or has seen to a start that was refused. For one of yours, <c>PlayQueue.LastNotice</c> has why.
/// </param>
/// <param name="Waiting">What the next one, yours, waits for besides its timer, which is over by itself: "Bee is in GPose". Null for nothing.</param>
/// <param name="Without">Whom of the animation that plays it leaves out: "you and Ann". Empty for nobody.</param>
internal sealed record QueueItem(string Id, string Title, int Wait, long Added, string Owner, string OwnerName, bool Mine, bool Here, bool Away, string? Waiting, string Without = "");

/// <summary>
/// The one order of a playlist several people add to, which every client works out for itself: whoever owns the first entry starts it, so all
/// of them have to find the same one. No game access: the offline tests compile this file.
/// </summary>
internal static class QueueOrder
{
    /// <summary>
    /// Everyone's entries by when they were added, then by whose they are. By the numbers as they were told: put on each client's own clock
    /// first, two of a second could end up in another order on each. Someone's own stay in the order they have them in.
    /// </summary>
    public static List<Queued> Merge(string self, IReadOnlyList<QueueEntry> own, IReadOnlyList<QueueOf> others) =>
        [.. own.Select(entry => new Queued(self, entry, 0)).Concat(others.SelectMany(other => other.Entries.Select(entry => new Queued(other.Uid, entry, other.Offset))))
            .OrderBy(queued => queued.Entry.Added).ThenBy(queued => queued.Uid, StringComparer.Ordinal)];

    /// <summary>Whom of <paramref name="uids"/> an entry of <paramref name="self"/>'s for these partners leaves out, a bit for each.</summary>
    public static int LeftOut(IReadOnlyList<string> uids, string self, IReadOnlyList<string?> partners) =>
        uids.Index().Where(one => one.Item != self && !partners.Contains(one.Item)).Sum(one => 1 << one.Index);

    /// <summary>When the first entry's timer is out (Unix ms, this clock): it runs from <paramref name="start"/>, or from when it was added if that was later.</summary>
    public static long Due(long start, Queued head) => Math.Max(start, head.Entry.Added * 1000 + head.Offset) + head.Entry.Wait * 1000L;

    /// <summary>
    /// The entries with one moved by some places. Their order goes by when they were added, so those times stay where they are and the entries
    /// change places under them.
    /// </summary>
    public static List<QueueEntry> Move(IReadOnlyList<QueueEntry> own, string id, int by)
    {
        var moved = own.ToList();
        var from = moved.FindIndex(entry => entry.Id == id);
        if (from < 0)
            return moved;
        var entry = moved[from];
        moved.RemoveAt(from);
        moved.Insert((int)Math.Clamp((long)from + by, 0, moved.Count), entry);
        return [.. moved.Zip(own, (now, before) => now with { Added = before.Added })];
    }
}
