using System.Text.Json;

namespace Plappy.Library;

/// <summary>A Penumbra collection, Glamourer design or Customize+ profile a preset uses: its id and the name it had when picked.</summary>
internal sealed record PartnerLink(Guid Id, string Name);

/// <summary>A partner to add in GPose: its name and the collection, design and profile put on it, each optional.</summary>
internal sealed record PartnerPreset(Guid Id, string Name, PartnerLink? Collection, PartnerLink? Design, PartnerLink? Profile)
{
    public const string Taken = "Another preset has this name.";
    public const string Yours = "Use a name other than your character's.";
    public const string FirstLast = "Use a first and last name, like a player's.";

    /// <summary>
    /// Whether <paramref name="name"/> is shaped like a player's name, which Penumbra needs to tell actors apart: two parts split by one space,
    /// each 2-15 characters, A-Z then a-z, ' or -, without --, -' or '-, 21 characters at most.
    /// </summary>
    public static bool IsPlayerName(string name) => name.Length <= 21 && name.Split(' ') is [var first, var last] && IsPart(first) && IsPart(last);

    private static bool IsPart(string part)
    {
        if (part.Length is < 2 or > 15 || part[0] is < 'A' or > 'Z')
            return false;
        for (var i = 1; i < part.Length; i++)
        {
            if (part[i] is not (>= 'a' and <= 'z' or '\'' or '-'))
                return false;
            if ((part[i - 1], part[i]) is ('-', '-') or ('-', '\'') or ('\'', '-'))
                return false;
        }
        return true;
    }

    /// <summary>
    /// Why <paramref name="name"/>, trimmed, can't name the preset <paramref name="self"/>, or null: your character's name or another preset's,
    /// case ignored, then not a player's name.
    /// </summary>
    public static string? Problem(string name, IEnumerable<PartnerPreset> presets, Guid self, string? playerName)
    {
        var trimmed = name.Trim();
        if (playerName != null && string.Equals(trimmed, playerName.Trim(), StringComparison.OrdinalIgnoreCase))
            return Yours;
        if (presets.Any(preset => preset.Id != self && string.Equals(preset.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
            return Taken;
        return IsPlayerName(trimmed) ? null : FirstLast;
    }
}

/// <summary>
/// The user's presets, and the Penumbra assignments Plappy made and has to take back (<see cref="AssignmentBook"/>). The presets are written as
/// Instant Edit writes its own.
/// Every change is saved at once. No game access: the offline tests compile this file. Not thread-safe: the framework thread's.
/// </summary>
internal sealed class PartnerPresetStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private sealed record SavedFile(int Version, List<JsonElement>? Presets, List<JsonElement>? OwnedAssignments);
    private sealed record WrittenFile(int Version, List<PartnerPreset> Presets, List<OwnedAssignment> OwnedAssignments);

    private List<PartnerPreset> presets = [];
    private List<OwnedAssignment> owned = [];
    private bool unread, unsaved;

    /// <summary>In the order they were first kept.</summary>
    public IReadOnlyList<PartnerPreset> Presets => presets;

    public IReadOnlyList<OwnedAssignment> Owned => owned;

    /// <summary>Why the saved file couldn't be read whole (it is then kept beside the new one), or written.</summary>
    public string? Problem { get; private set; }

    public void Load()
    {
        (presets, owned, unread, Problem) = ([], [], false, null);
        try
        {
            if (!File.Exists(path))
                return;
            (presets, owned, var dropped) = Read(path);
            if (dropped > 0)
                Backup("Some of your partner presets couldn't be read.");
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // The second for text that is no valid UTF-16.
            Backup("Your partner presets couldn't be read.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            unread = true;
            Problem = $"Your partner presets can't be read now, so nothing is saved until they can: {e.Message}";
        }
    }

    /// <summary>Adds the preset, or puts it in the place of the one with its id. The caller has asked <see cref="PartnerPreset.Problem"/> about its name.</summary>
    public void Keep(PartnerPreset preset)
    {
        Retry();
        Put(presets, preset with { Name = preset.Name.Trim() });
        Save();
    }

    public void Remove(Guid id)
    {
        Retry();
        if (presets.RemoveAll(preset => preset.Id == id) > 0)
            Save();
    }

    /// <summary>The assignment Plappy made for this name on this world, or null.</summary>
    public OwnedAssignment? Owns(string name, ushort world)
    {
        Retry();
        return Find(owned, name, world);
    }

    /// <summary>Plappy is about to make this assignment; whether that is on disk, or it isn't kept. One there already for the name stays as it is.</summary>
    public bool Own(OwnedAssignment assignment)
    {
        if (Owns(assignment.Name, assignment.World) != null)
            return true;
        owned.Add(assignment);
        Save();
        if (!unread && !unsaved)
            return true;
        owned.Remove(assignment);
        return false;
    }

    /// <summary>Puts an assignment in the place of the one for its name and world; whether that is on disk. It counts from now on either way.</summary>
    public bool Replace(OwnedAssignment assignment)
    {
        Retry();
        owned[owned.FindIndex(other => other == Find(owned, assignment.Name, assignment.World))] = assignment;
        Save();
        return !unread && !unsaved;
    }

    /// <summary>The assignment for this name on this world is gone, or the user's own again.</summary>
    public void Disown(string name, ushort world)
    {
        Retry();
        if (Find(owned, name, world) is not { } gone)
            return;
        owned.Remove(gone);
        Save();
    }

    /// <summary>
    /// Another plugin's presets, read only, from a file of the same shape; none when it is missing or broken. What <see cref="Load"/> would
    /// leave out is left out.
    /// </summary>
    public static IReadOnlyList<PartnerPreset> ReadOthers(string path)
    {
        try
        {
            return File.Exists(path) ? Read(path).Presets : [];
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return [];
        }
    }

    /// <summary>
    /// What the file holds that can be used, and how many entries can't: a preset without an id or a player's name, with a link that lacks its id
    /// or name, or with the id or name of one before it; an assignment without a name or there twice.
    /// </summary>
    private static (List<PartnerPreset> Presets, List<OwnedAssignment> Owned, int Dropped) Read(string path)
    {
        // The plugin whose file it is may write it meanwhile.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var saved = JsonSerializer.Deserialize<SavedFile>(file);
        var (presets, owned, dropped) = (new List<PartnerPreset>(), new List<OwnedAssignment>(), 0);
        foreach (var value in saved?.Presets ?? [])
        {
            if (One(value) is { } preset && !presets.Exists(other => other.Id == preset.Id) && PartnerPreset.Problem(preset.Name, presets, preset.Id, null) == null)
                presets.Add(preset with { Name = preset.Name.Trim() });
            else
                dropped++;
        }
        foreach (var value in saved?.OwnedAssignments ?? [])
        {
            if (Assignment(value) is { } assignment && Find(owned, assignment.Name, assignment.World) == null)
                owned.Add(assignment);
            else
                dropped++;
        }
        return (presets, owned, dropped);
    }

    private static PartnerPreset? One(JsonElement value)
    {
        try
        {
            return value.Deserialize<PartnerPreset>() is { Name: not null } preset && preset.Id != Guid.Empty && Whole(preset.Collection) && Whole(preset.Design) &&
                Whole(preset.Profile) ? preset : null;
        }
        catch (JsonException)
        {
            return null;
        }

        static bool Whole(PartnerLink? link) => link == null || link.Id != Guid.Empty && link.Name != null;
    }

    private static OwnedAssignment? Assignment(JsonElement value)
    {
        try { return value.Deserialize<OwnedAssignment>() is { Name.Length: > 0 } assignment ? assignment : null; }
        catch (JsonException) { return null; }
    }

    private static OwnedAssignment? Find(List<OwnedAssignment> owned, string name, ushort world) =>
        owned.Find(other => other.World == world && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase));

    private static void Put(List<PartnerPreset> presets, PartnerPreset preset)
    {
        if (presets.FindIndex(other => other.Id == preset.Id) is >= 0 and var at)
            presets[at] = preset;
        else
            presets.Add(preset);
    }

    /// <summary>Before a change: a file that couldn't be read at first (another program had it) is read now, with what was changed since put over it.</summary>
    private void Retry()
    {
        if (!unread)
            return;
        var since = (presets, owned);
        Load();
        foreach (var preset in since.presets)
            Put(presets, preset);
        owned.AddRange(since.owned.Where(assignment => Find(owned, assignment.Name, assignment.World) == null));
        // The change itself may turn out to be none.
        Save();
    }

    /// <summary>Writes the file beside the old one, then swaps them, so a crash never leaves half a file.</summary>
    private void Save()
    {
        if (unread)
            return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(new WrittenFile(1, presets, owned), Options));
            File.Move(temporary, path, true);
            if (unsaved)
                (unsaved, Problem) = (false, null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            (unsaved, Problem) = (true, $"Your partner presets couldn't be saved. It is tried again with the next change: {e.Message}");
        }
    }

    /// <summary>Copies a file that didn't read whole, since the next save writes only what was read.</summary>
    private void Backup(string problem)
    {
        var kept = path + ".bak";
        try
        {
            File.Copy(path, kept, true);
            Problem = $"{problem} The file was kept as {Path.GetFileName(kept)}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Nothing read is kept either: the next change reads the file again.
            (presets, owned, unread) = ([], [], true);
            Problem = $"{problem} Nothing is saved until the file can be copied: {e.Message}";
        }
    }
}
