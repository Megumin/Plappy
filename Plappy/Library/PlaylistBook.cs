using System.Text.Json;
using System.Text.Json.Serialization;
using Plappy.Sync;

namespace Plappy.Library;

/// <summary>
/// One entry of a saved playlist: the animation, the seconds its timer runs, and the role each row of people takes, the first row being you.
/// Who the others are is picked when it is loaded.
/// </summary>
/// <param name="Alone">
/// Only you play it, in the first seat's role, though it has more. It is only in the file when it is so. A Plappy from before it takes the
/// entry for one with partners.
/// </param>
/// <param name="People">
/// Which of the playlist's people each seat is for, going up; 0 is you. Null, and not in the file, when they are simply the first ones. A Plappy
/// from before it goes by that for every entry.
/// </param>
internal sealed record PlaylistEntry(string AnimationId, int Wait, int[] Seats, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Alone = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? People = null)
{
    public bool Equals(PlaylistEntry? other) => other != null && AnimationId == other.AnimationId && Wait == other.Wait && Seats.SequenceEqual(other.Seats) && Alone == other.Alone &&
        (People ?? []).SequenceEqual(other.People ?? []);

    public override int GetHashCode() => HashCode.Combine(AnimationId, Wait, Seats.Length);
}

internal sealed record Playlist(Guid Id, string Name, IReadOnlyList<PlaylistEntry> Entries);

/// <summary>
/// The playlists the user saved, in a file of their own. Every change is saved at once. No game access: the offline tests compile this file.
/// Not thread-safe: the framework thread's.
/// </summary>
internal sealed class PlaylistBook(string path)
{
    public const string Unnamed = "Give the playlist a name.";
    public const string Taken = "Another playlist has this name.";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private sealed record SavedFile(int Version, List<JsonElement>? Playlists);
    private sealed record SavedList(Guid Id, string? Name, List<JsonElement>? Entries);
    private sealed record WrittenFile(int Version, List<Playlist> Playlists);

    private List<Playlist> lists = [];
    private bool unread, unsaved;

    /// <summary>In the order they were first saved.</summary>
    public IReadOnlyList<Playlist> All => lists;

    /// <summary>Why the saved file couldn't be read whole (it is then kept beside the new one), or written.</summary>
    public string? Problem { get; private set; }

    /// <summary>Whether the last change is in the file. A <see cref="Problem"/> can also be about how it was read.</summary>
    public bool Saved => !unread && !unsaved;

    public void Load()
    {
        (lists, unread, Problem) = ([], false, null);
        try
        {
            if (!File.Exists(path))
                return;
            (lists, var dropped) = Read(path);
            if (dropped > 0)
                Backup("Some of your playlists couldn't be read.");
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // The second for text that is no valid UTF-16.
            Backup("Your playlists couldn't be read.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            unread = true;
            Problem = $"Your playlists can't be read now, so nothing is saved until they can: {e.Message}";
        }
    }

    public Playlist? Find(Guid id) => lists.Find(list => list.Id == id);

    /// <summary>Why <paramref name="name"/> can't name the playlist <paramref name="self"/> (or a new one), or null.</summary>
    public string? NameProblem(string name, Guid self = default) => name.Trim().Length == 0 ? Unnamed
        : lists.Exists(list => list.Id != self && string.Equals(list.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)) ? Taken : null;

    /// <summary>Saves a new one. The caller has asked <see cref="NameProblem"/>.</summary>
    public Playlist Add(string name, IEnumerable<PlaylistEntry> entries)
    {
        Retry();
        var list = new Playlist(Guid.NewGuid(), name.Trim(), [.. entries]);
        lists.Add(list);
        Save();
        return list;
    }

    /// <summary>The caller has asked <see cref="NameProblem"/>.</summary>
    public void Rename(Guid id, string name) => Change(id, list => list with { Name = name.Trim() });

    /// <summary>Puts other entries in the place of a playlist's.</summary>
    public void Replace(Guid id, IEnumerable<PlaylistEntry> entries) => Change(id, list => list with { Entries = [.. entries] });

    public void Delete(Guid id)
    {
        Retry();
        if (lists.RemoveAll(list => list.Id == id) > 0)
            Save();
    }

    /// <summary>A mod's folder was renamed, and with it the ids of its animations.</summary>
    public void MoveMod(string from, string to)
    {
        Retry();
        var moved = lists.ConvertAll(list => list with { Entries = [.. list.Entries.Select(entry => entry with { AnimationId = LibraryStore.Moved(entry.AnimationId, from, to) })] });
        if (moved.Zip(lists).All(pair => pair.First.Entries.SequenceEqual(pair.Second.Entries)))
            return;
        lists = moved;
        Save();
    }

    private void Change(Guid id, Func<Playlist, Playlist> change)
    {
        Retry();
        if (lists.FindIndex(list => list.Id == id) is not (>= 0 and var at))
            return;
        lists[at] = change(lists[at]);
        Save();
    }

    /// <summary>What the file holds that can be used, and how many playlists and entries can't.</summary>
    private static (List<Playlist> Lists, int Dropped) Read(string path)
    {
        var saved = JsonSerializer.Deserialize<SavedFile>(File.ReadAllText(path));
        var (lists, dropped) = (new List<Playlist>(), 0);
        foreach (var value in saved?.Playlists ?? [])
        {
            if (One<SavedList>(value) is not { Name: { } name, Entries: { } entries } list || name.Trim().Length == 0 || list.Id == Guid.Empty || lists.Exists(other => other.Id == list.Id))
            {
                dropped++;
                continue;
            }
            List<PlaylistEntry> good = [.. entries.Select(One<PlaylistEntry>).OfType<PlaylistEntry>().Where(Sound)];
            dropped += entries.Count - good.Count;
            lists.Add(new Playlist(list.Id, name.Trim(), good));
        }
        return (lists, dropped);

        static T? One<T>(JsonElement value) where T : class
        {
            try { return value.Deserialize<T>(); }
            catch (JsonException) { return null; }
        }

        // Everyone takes a role of their own.
        static bool Sound(PlaylistEntry entry) => entry is { AnimationId.Length: > 0, Wait: >= 0 and <= ToldQueue.MaxWait, Seats.Length: > 0 and <= RoleGuess.MaxRoles } &&
            entry.Seats.Order().SequenceEqual(Enumerable.Range(0, entry.Seats.Length)) &&
            (entry.People is not { } people || people.Length == entry.Seats.Length && people[0] >= 0 && people[^1] < int.MaxValue && people.Zip(people.Skip(1)).All(two => two.First < two.Second));
    }

    /// <summary>Before a change: a file that couldn't be read at first (another program had it) is read now, with what was changed since put over it.</summary>
    private void Retry()
    {
        if (!unread)
            return;
        var since = lists;
        Load();
        foreach (var list in since)
            if (lists.FindIndex(other => other.Id == list.Id) is >= 0 and var at)
                lists[at] = list;
            else
                lists.Add(list);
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
            File.WriteAllText(temporary, JsonSerializer.Serialize(new WrittenFile(1, lists), Options));
            File.Move(temporary, path, true);
            if (unsaved)
                (unsaved, Problem) = (false, null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            (unsaved, Problem) = (true, $"Your playlists couldn't be saved. It is tried again with the next change: {e.Message}");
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
            (lists, unread) = ([], true);
            Problem = $"{problem} Nothing is saved until the file can be copied: {e.Message}";
        }
    }
}
