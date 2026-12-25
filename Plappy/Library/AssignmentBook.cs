namespace Plappy.Library;

/// <summary>
/// A collection Plappy has assigned to a preset's name in Penumbra. Penumbra knows a character by name and home world, so both are needed to find
/// it again.
/// </summary>
/// <param name="Previous">The collection the user had there before (empty for Penumbra's None), to be given back; null for none.</param>
internal sealed record OwnedAssignment(string Name, ushort World, Guid? Previous);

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
    public bool Assign(string name, ushort world, Func<(bool Known, Guid? Collection)> current, Func<bool> assign)
    {
        // With a record from before, what stands there now is Plappy's own.
        var first = store.Owns(name, world) == null;
        // Without knowing what the user has there, or without a record of it, it couldn't be given back.
        if (first && (current() is not (true, var previous) || !store.Own(new OwnedAssignment(name, world, previous))))
            return false;
        if (assign())
            return true;
        if (first)
            store.Disown(name, world);
        return false;
    }

    /// <summary>Has <paramref name="give"/> put back what the name had before; the record goes only when that worked.</summary>
    public bool TakeBack(string name, ushort world, Func<Guid?, bool> give)
    {
        if (store.Owns(name, world) is not { } record)
            return true;
        if (!give(record.Previous))
            return false;
        store.Disown(name, world);
        return true;
    }

    /// <summary>What is still to be taken back, but for names someone in the scene has now.</summary>
    public IReadOnlyList<OwnedAssignment> Left(Func<string, bool> here) => [.. store.Owned.Where(record => !here(record.Name))];
}
