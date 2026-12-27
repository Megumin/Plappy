using Plappy.Game;
using Plappy.Library;
using Plappy.Sync;

namespace Plappy.Windows;

/// <summary>
/// Between the playlist and the windows that show it: fills their state each frame, does what the user asks for in them, and turns saved
/// playlists into entries and back.
/// </summary>
internal sealed class QueueControl
{
    // How long something the playlist has to say is shown, in milliseconds.
    private const long NoticeFor = 7000;

    private readonly PlayQueue queue;
    private readonly PlaylistBook playlists;
    private readonly LibraryStore library;
    private readonly Director director;
    private long noticed;
    private List<PlaylistEntry> taken = [];

    public QueueControl(PlayQueue queue, PlaylistBook playlists, LibraryStore library, Director director)
    {
        (this.queue, this.playlists, this.library, this.director) = (queue, playlists, library, director);
        State.NameProblem = name => playlists.NameProblem(name);
        queue.Notice += Say;
    }

    public QueueState State { get; } = new();

    /// <summary>What starts as soon as it can, with nothing playing, or null.</summary>
    public string? Starting => queue.Starting;

    /// <summary>Every frame before the windows are drawn.</summary>
    public void Fill()
    {
        if (!ReferenceEquals(State.Items, queue.Items))
        {
            State.Items = queue.Items;
            State.Mine = queue.Items.Count(item => item.Mine);
            State.Paused = queue.Items.Any(item => item is { Mine: true, Away: true });
            State.More = [.. queue.Items.Where(item => !item.Mine).DistinctBy(item => item.Owner).Select(item => (item.OwnerName, More: queue.More(item.Owner)))
                .Where(other => other.More > 0).Select(other => $"+{other.More} more from {other.OwnerName}")];
        }
        State.Head = queue.Head;
        State.SwitchIn = queue.SwitchIn;
        State.AtLoop = State.SwitchIn is 0;
        State.Starting = queue.Starting != null;
        State.Playing = director.Active;
        State.InGPose = director.InGPose;
        if (State.Notice != null && Environment.TickCount64 - noticed >= NoticeFor)
            State.Notice = null;
    }

    public void Act(in QueueActions did)
    {
        if (did.Start && queue.Start() is { } why)
            Say(why, true);
        if (did.Skip)
            queue.Skip();
        if (did.Clear)
            queue.Clear();
        if (did.Remove is { } gone)
            queue.Remove(gone);
        if (did.Wait is var (id, seconds))
            queue.SetWait(id, seconds);
        if (did.Move is var (moved, by))
            queue.Move(moved, by);
        if (did.Take)
            Take();
        if (did.Save is { } name)
            Save(name);
    }

    /// <summary>Adds an entry at the end; why not, or null.</summary>
    public string? Add(PlayRequest request, string title, int wait) => queue.Add(request, title, wait);

    /// <inheritdoc cref="PlayQueue.Without"/>
    public string Without(PlayRequest request) => queue.Without(request);

    /// <summary>The user sets out to save their entries: one that starts while they type the name is still to be in it.</summary>
    public void Take()
    {
        taken = SavedRequests.Save(queue.Items.Where(item => item.Mine).Select(item => (queue.Request(item.Id)!, item.Wait)));
        State.Taken = taken.Count;
    }

    /// <summary>Saves what was taken as a new playlist.</summary>
    public void Save(string name)
    {
        if ((taken.Count == 0 ? "Nothing of yours is queued, so there is nothing to save." : playlists.NameProblem(name)) is { } problem)
        {
            Say(problem, true);
            return;
        }
        var list = playlists.Add(name, taken);
        if (playlists.Saved)
            Say($"Saved as \"{list.Name}\".", false);
        else
            Say(playlists.Problem!, true);
    }

    /// <summary>
    /// Adds a saved playlist's entries for the user and <paramref name="partners"/>, or for <paramref name="cast"/>, each in the order of the
    /// rows. <paramref name="world"/>: that cast is outside GPose. What couldn't be added and why, or null.
    /// </summary>
    public string? Load(Playlist list, IReadOnlyList<string> partners, IReadOnlyList<CastPick>? cast, bool world = false)
    {
        var (gone, changed, posed, need, skipped) = (false, false, false, 0, 0);
        string? refused = null;
        foreach (var entry in list.Entries)
        {
            skipped++;
            if (library.Find(entry.AnimationId) is not { } animation)
                gone = true;
            else if (animation.Roles.Count != entry.Seats.Length)
                changed = true;
            else if (cast == null && !SavedRequests.WithYou(entry))
                posed = true;
            else if (SavedRequests.Load(entry, partners, cast) is not { } request)
                need = Math.Max(need, SavedRequests.Needs(entry));
            else if (Add(request with { World = world && request.Picks != null }, animation.Name, entry.Wait) is { } problem)
                refused = problem.TrimEnd('.');
            else
                skipped--;
        }
        if (skipped == 0)
            return null;
        string?[] why = [need > 0 ? $"{need} people are needed, picked in an animation for {need}" : null, posed ? "without you it only plays in GPose" : null, gone ? "not in your library any more" : null, changed ? "other roles than when it was saved" : null, refused];
        return $"{skipped} of {list.Entries.Count} couldn't be queued: {string.Join("; ", why.OfType<string>())}.";
    }

    private void Say(string text, bool problem) => (State.Notice, noticed) = ((text, problem), Environment.TickCount64);
}
