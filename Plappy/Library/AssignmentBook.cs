namespace Plappy.Library;

/// <summary>
/// A collection Plappy has assigned to a preset's name in Penumbra. Penumbra knows a character by name and home world, so both are needed to find
/// it again.
/// </summary>
/// <param name="Previous">The collection the user had there before (empty for Penumbra's None), to be given back; null for none.</param>
/// <param name="Assigned">The collection Plappy assigned: with another one there, the user has changed it since. Null only in a record saved before this was kept.</param>
internal sealed record OwnedAssignment(string Name, ushort World, Guid? Previous, Guid? Assigned)
{
    /// <summary>Whether what the name has <paramref name="now"/> is still Plappy's; taken for that when the record doesn't say.</summary>
    public bool Stands(Guid? now) => Assigned == null || Assigned == now;
}

/// <summary>What Penumbra made of an assignment it was asked for.</summary>
internal enum AssignAnswer
{
    Failed,

    /// <summary>The collection doesn't exist any more.</summary>
    Missing,
    Done,
}

/// <summary>
/// The rules for assigning collections in Penumbra, which saves them: whatever stands there from Plappy is on disk with what to give back, from
/// before it is assigned until Penumbra has taken it back, however a partner went. No game access: the offline tests compile this file.
/// Framework thread only.
/// </summary>
internal sealed class AssignmentBook(PartnerPresetStore store)
{
    /// <summary>
    /// Assigns a collection to a name; whether that worked. <paramref name="current"/>: what the name has now, and whether Penumbra could say.
    /// <paramref name="assign"/>: has Penumbra do it.
    /// </summary>
    public bool Assign(string name, ushort world, Guid collection, Func<(bool Known, Guid? Collection)> current, Func<bool> assign)
    {
        // Without knowing what the user has there, or without a record of it, it couldn't be given back.
        if (current() is not (true, var now))
            return false;
        var before = store.Owns(name, world);
        // With a record from before, what stands there is Plappy's own, unless the user has changed it since.
        var ours = before?.Stands(now) == true;
        var record = new OwnedAssignment(name, world, ours ? before!.Previous : now, collection);
        var kept = before == null ? store.Own(record) : store.Replace(record);
        if (kept && assign())
            return true;
        if (ours)
            store.Replace(before!);
        else if (kept)
            store.Disown(name, world);
        return false;
    }

    /// <summary>
    /// Has <paramref name="give"/> put back what the name had before; the record goes only when that worked, or when the user has assigned
    /// something else since, which stays. <paramref name="current"/>: as for <see cref="Assign"/>.
    /// </summary>
    public bool TakeBack(string name, ushort world, Func<(bool Known, Guid? Collection)> current, Func<Guid?, AssignAnswer> give)
    {
        if (store.Owns(name, world) is not { } record)
            return true;
        if (current() is not (true, var now))
            return false;
        if (record.Stands(now))
        {
            var answer = give(record.Previous);
            // The user has deleted that collection since: without an assignment is the nearest to what they had.
            if (answer == AssignAnswer.Missing && record.Previous != null)
                answer = give(null);
            if (answer != AssignAnswer.Done)
                return false;
        }
        store.Disown(name, world);
        return true;
    }

    /// <summary>What is still to be taken back, but for names someone in the scene has now.</summary>
    public IReadOnlyList<OwnedAssignment> Left(Func<string, bool> here) => [.. store.Owned.Where(record => !here(record.Name))];
}
