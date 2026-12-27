using System.Globalization;
using Plappy.Library;
using Plappy.Sync;

namespace Plappy.Game;

/// <summary>
/// The playlist: what plays after the animation that runs, each entry with a timer. When the first one's is out, whoever added it starts it as
/// the running animation loops, on their own client and like any other; the others only see it coming. Entries are yours alone to change, and
/// used up once they play. Framework thread only, ticked after <see cref="Director"/>. The offline tests compile this file, with stand-ins for
/// the three it is made from.
/// </summary>
/// <param name="report">Logs an exception.</param>
/// <param name="clock">Unix ms, for the tests; left out, the real time.</param>
internal sealed class PlayQueue(Director director, Starter starter, PictureJob job, Action<Exception, string> report, Func<long>? clock = null)
{
    private sealed record Own(QueueEntry Entry, PlayRequest Request);

    private const int MostEntries = 100;
    // Seconds before the switch in which the head's files are looked up again.
    private const double Ahead = 5;
    // How long a start waits for clips to be read, and for people to be drawn again after the animation before, until that is told.
    private const long Patience = 8000;
    // How soon one that waits for something else is tried again: with nothing playing, and at the loops of an animation, which may be short.
    private const long Again = 3000, AgainAtLoop = 1000;

    private readonly List<Own> own = [];
    private List<Queued> all = [];
    private int first = -1;
    private ((string, int) Others, bool InGPose, bool Passed) stamp;
    // Nothing plays, and the first entry is to start as soon as it can. Anything that begins takes its place.
    private bool going;
    // The entry tried last: since when, and when it is to be tried again.
    private (string Id, long Since, long Next) tries = (string.Empty, 0, 0);
    // What it waits for, and what the user was told already of any.
    private (string Id, string Why)? waits;
    private readonly HashSet<(string Id, string Why)> told = [];
    // The one started last, until it plays, and which animation of the director's it is.
    private Own? begun;
    private int run;
    private int loops, endings, stops;
    // The first entry while the animation ran, when it was yours: once it has ended, the others' aren't known any more.
    private string? due;
    // Someone said no to one of yours while the animation goes on: until you change something or another begins, yours are passed over.
    private bool halted;
    // The entries whose files were looked up anew, and whose clips are read.
    private string fresh = string.Empty, read = string.Empty;

    /// <summary>Yours and those the others tell, in the order they play.</summary>
    public IReadOnlyList<QueueItem> Items { get; private set; } = [];

    /// <summary>The one that is next: the first that belongs where you are and isn't passed over; null without one.</summary>
    public QueueItem? Head => first >= 0 ? Items[first] : null;

    /// <summary>
    /// What starts as soon as it can, with nothing playing: its clips are read, someone is drawn again, or it waits for more
    /// (<see cref="QueueItem.Waiting"/>). Null for nothing. <see cref="Director.Stop"/> ends that too.
    /// </summary>
    public string? Starting => going ? Head?.Title : null;

    /// <summary>Something to know also with the window closed, and whether it is a problem.</summary>
    public event Action<string, bool>? Notice;

    /// <summary>What the playlist last had to say, for the window, and when (Unix ms). <see cref="Notice"/> is for while that is closed.</summary>
    public (long At, string Text)? LastNotice { get; private set; }

    /// <summary>Seconds until the <see cref="Head"/>'s timer is out, 0 while it waits for the loop; null without one, or with nothing playing.</summary>
    public double? SwitchIn => director.Started && !job.Running && first >= 0 ? Math.Max(0, (QueueOrder.Due(director.StartedAt, all[first]) - Now) / 1000.0) : null;

    /// <summary>Whether the timer is out, and the <see cref="Head"/> starts as the animation loops.</summary>
    public bool AtLoop => SwitchIn is 0;

    private long Now => clock?.Invoke() ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>How many more entries someone has than there was room to tell.</summary>
    public int More(string owner) => director.OthersQueues.FirstOrDefault(other => other.Uid == owner) is { } told ? Math.Max(0, told.Count - told.Entries.Count) : 0;

    /// <summary>Whom of the shared animation that plays a request leaves out: "Ann and Bee". Empty for nobody.</summary>
    public string Without(PlayRequest request) => Names(LeftOut(request));

    /// <summary>What one of your entries plays, or null: the others don't tell that of theirs.</summary>
    public PlayRequest? Request(string id) => own.Find(one => one.Entry.Id == id)?.Request;

    /// <summary>Adds an entry at the end; why not, or null. A copy of your target will be of whoever that is now.</summary>
    public string? Add(PlayRequest request, string title, int wait)
    {
        if (own.Count >= MostEntries)
            return "The playlist is full.";
        if (request is { CopiesTarget: true, Target: null })
            request = request with { Target = director.WhoIsCopied() };
        if (request.InScene && request.Posed != director.InGPose)
            return request.Posed ? "Enter GPose first." : "Leave GPose first.";
        string id;
        do id = Random.Shared.Next(0x10000).ToString("x4", CultureInfo.InvariantCulture);
        while (all.Exists(queued => queued.Entry.Id == id) || begun?.Entry.Id == id);
        // Never before the last one, also when the clock was set back.
        var added = Math.Max(Now / 1000, own.Count > 0 ? own[^1].Entry.Added : 0);
        own.Add(new Own(new QueueEntry(id, title.Trim(), Held(wait), added), request with { Partners = [.. request.Partners], Picks = request.Picks == null ? null : [.. request.Picks] }));
        Edited();
        return null;
    }

    public void Remove(string id)
    {
        if (own.RemoveAll(one => one.Entry.Id == id) > 0)
            Edited();
    }

    /// <summary>Sets how many seconds an entry's timer runs.</summary>
    public void SetWait(string id, int wait)
    {
        if (own.FindIndex(one => one.Entry.Id == id) is not (>= 0 and var at) || own[at].Entry.Wait == Held(wait))
            return;
        own[at] = own[at] with { Entry = own[at].Entry with { Wait = Held(wait) } };
        Edited();
    }

    /// <summary>Moves an entry by some places among yours. Those of the others stay where they are.</summary>
    public void Move(string id, int by)
    {
        var requests = own.ToDictionary(one => one.Entry.Id, one => one.Request);
        var moved = QueueOrder.Move([.. own.Select(one => one.Entry)], id, by);
        own.Clear();
        own.AddRange(moved.Select(entry => new Own(entry, requests[entry.Id])));
        Edited();
    }

    /// <summary>Has the <see cref="Head"/>'s timer out now, if it is yours: it starts at the next loop. Also tries one again that was refused.</summary>
    public void Skip()
    {
        if (halted)
            Edited();
        if (Head is { Mine: true } head)
            SetWait(head.Id, 0);
    }

    /// <summary>Takes out all of yours.</summary>
    public void Clear()
    {
        own.Clear();
        begun = null;
        Edited();
    }

    /// <summary>A mod's folder was renamed, and with it the ids of its animations.</summary>
    public void MoveMod(string from, string to)
    {
        for (var i = 0; i < own.Count; i++)
            own[i] = Moved(own[i]);
        begun = begun == null ? null : Moved(begun);
        fresh = string.Empty;

        Own Moved(Own one) => one with { Request = one.Request with { AnimationId = LibraryStore.Moved(one.Request.AnimationId, from, to) } };
    }

    /// <summary>Starts the <see cref="Head"/> while nothing plays; why not, or null. What turns out only as it is tried is in <see cref="LastNotice"/>.</summary>
    public string? Start()
    {
        if (job.Running)
            return "Plappy is taking pictures.";
        if (director.Active)
            return "Something is playing already.";
        if (own.Count == 0)
            return "The playlist is empty.";
        Look();
        if (own.Find(one => one.Entry.Id == Head?.Id) is not { } head)
            return starter.Waits(own[0].Request) ?? "Nothing in the playlist can play here.";
        if (starter.Waits(head.Request) is { } why)
            return why;
        // One from before this press isn't about it.
        stops = director.Stops;
        going = true;
        tries = (string.Empty, 0, 0);
        told.Clear();
        Go();
        return null;
    }

    public void Tick()
    {
        var (looped, ended, stopped) = (director.Loops != loops, director.Endings != endings, director.Stops != stops);
        (loops, endings, stops) = (director.Loops, director.Endings, director.Stops);
        if (job.Running)
        {
            // Every picture's animation begins and ends.
            (going, begun, due, waits) = (false, null, null, null);
            (director.Watching, director.Quiet) = (false, 0);
            Look();
            return;
        }
        var elsewhere = director.InGPose != stamp.InGPose;
        if (director.Started)
            begun = null;
        if (ended)
            AfterEnd();
        LeaveScene();
        // Another entry is next in the other place, which nobody asked for.
        if (stopped || director.Active || elsewhere)
            going = false;
        Look();
        going &= Head != null;
        if (waits != null && !going && !director.Started)
        {
            waits = null;
            Look(true);
        }
        director.Watching = all.Count > 0;
        if (director.Started)
            due = Head is { Mine: true } head && !director.QueueHidden ? head.Id : null;
        if (going || looped && AtLoop && due != null)
            Go();
        else
            Prepare();
        if (begun == null)
            director.Quiet = 0;
    }

    /// <summary>An animation is over: one that ended by itself is followed by your entry at once, and one that never played goes back in the list.</summary>
    private void AfterEnd()
    {
        var (unplayed, ending) = (begun, director.LastEnding);
        going = unplayed == null && due != null && ending.How == Ended.Over;
        (begun, due, halted) = (null, null, false);
        if (unplayed == null)
            return;
        // Another may have taken its place, and ended since.
        if (ending.Run == run && ending.How == Ended.Problem)
        {
            Refuse(unplayed, new Refusal(ending.Why, ending.Cause));
            return;
        }
        PutBack(unplayed);
        Look(true);
    }

    /// <summary>
    /// With GPose over, whoever an entry was for there is gone. So are the partners from outside it once it begins, and anyone who leaves: looked
    /// at all the time, since the game gives their place to someone else.
    /// </summary>
    private void LeaveScene()
    {
        if (own.RemoveAll(one => one.Request.InScene && one.Request.Posed == director.InGPose && !director.StillThere(one.Request)) is > 0 and var left)
        {
            Tell(left == 1 ? "An entry was taken out of the playlist: someone it was for has left." : $"{left} entries were taken out of the playlist: someone they were for has left.", false);
            Look(true);
        }
        if (own.RemoveAll(one => one.Request.InScene && one.Request.Posed != director.InGPose) is not (> 0 and var gone))
            return;
        var (one, several) = director.InGPose ? ("someone outside GPose", "people outside GPose") : ("someone in GPose, which has ended", "people in GPose, which has ended");
        Tell(gone == 1 ? $"An entry was taken out of the playlist: it was for {one}." : $"{gone} entries were taken out of the playlist: they were for {several}.", false);
        Look(true);
    }

    /// <summary>Starts the next one, which is yours, when it can. What plays goes on while it can't.</summary>
    private void Go()
    {
        if (own.Find(one => one.Entry.Id == Head?.Id) is not { } next)
            return;
        var now = Now;
        if (tries.Id != next.Entry.Id)
            tries = (next.Entry.Id, now, 0);
        if (now < tries.Next)
            return;
        // The next loop is soon enough, so nothing is waited for at one; only once this has stopped the animation.
        if (!going)
            tries.Since = now;
        var patient = now - tries.Since < Patience;
        Refusal? refusal;
        try
        {
            Freshen(next);
            if (going && patient && !starter.Ready(next.Request))
                return;
            director.Quiet = director.Run + 1;
            refusal = starter.Start(next.Request);
            // Ending the one before may take someone's body away for a moment.
            if (refusal is { Cause: Cause.Passing } && patient && !director.Active && !starter.Ready(next.Request))
            {
                going = true;
                return;
            }
        }
        catch (Exception e)
        {
            report(e, "An entry of the playlist couldn't be started.");
            refusal = new Refusal("Something went wrong; see the log.", Cause.Flaw);
        }
        finally
        {
            endings = director.Endings;
        }
        if (refusal != null)
        {
            Refuse(next, refusal);
            return;
        }
        Drop(next);
        if (begun != null)
            PutBack(begun);
        (begun, run, going) = (next, director.Run, false);
        Look(true);
    }

    /// <summary>
    /// An entry didn't start. One that never can is left out, and the next has its turn. What is over by itself is waited out: the entry stays the
    /// first, and is tried again. Else all stay, and none is tried until the user has a say.
    /// </summary>
    private void Refuse(Own entry, Refusal refusal)
    {
        var (id, title, why) = (entry.Entry.Id, entry.Entry.Title, refusal.Why);
        going = !director.Active && refusal.Cause != Cause.User;
        switch (refusal.Cause)
        {
            case Cause.Flaw:
                Drop(entry);
                Tell($"\"{title}\" was left out of the playlist: {why}", true);
                break;
            case Cause.Passing:
                PutBack(entry);
                waits = (id, why);
                tries = (id, tries.Id == id ? tries.Since : Now, Now + (going ? Again : AgainAtLoop));
                if (told.Add((id, why)))
                    Tell($"\"{title}\" waits: {why}", false);
                break;
            default:
                PutBack(entry);
                halted = director.Active;
                Tell($"The playlist stopped at \"{title}\": {why}", true);
                break;
        }
        Look(true);
    }

    private void Drop(Own entry)
    {
        own.Remove(entry);
        waits = null;
        tries = (string.Empty, 0, 0);
        told.RemoveWhere(one => one.Id == entry.Entry.Id);
    }

    private void PutBack(Own entry)
    {
        if (own.Contains(entry))
            return;
        // They go by when they were added, and it was the first.
        var at = own.FindIndex(one => one.Entry.Added >= entry.Entry.Added);
        own.Insert(at < 0 ? own.Count : at, entry);
    }

    /// <summary>Has the clips of your next entry read before it is due, so the switch needn't wait for them.</summary>
    private void Prepare()
    {
        if (own.Find(one => Head is { Mine: true } head && one.Entry.Id == head.Id) is not { } next)
            return;
        try
        {
            if (SwitchIn <= Ahead)
                Freshen(next);
            if (read != next.Entry.Id && starter.Read(next.Request))
                read = next.Entry.Id;
        }
        catch (Exception e)
        {
            // Its start will tell.
            read = next.Entry.Id;
            report(e, "An entry of the playlist couldn't be read.");
        }
    }

    private void Freshen(Own entry)
    {
        if (fresh == entry.Entry.Id)
            return;
        (fresh, read) = (entry.Entry.Id, string.Empty);
        starter.Refresh(entry.Request);
    }

    private void Edited()
    {
        (halted, waits, tries) = (false, null, (string.Empty, 0, 0));
        Look(true);
    }

    /// <summary>
    /// Puts yours and the others' in one order again, when anything has changed. The others are told of those only that involve them, or
    /// someone else.
    /// </summary>
    private void Look(bool changed = false)
    {
        var now = (director.QueueStamp, director.InGPose, Passed: halted || director.Aside);
        if (now == stamp && !changed)
            return;
        List<Own> yours = own.ConvertAll(one => one with { Entry = one.Entry with { Away = now.Passed } });
        if (changed || now.Passed != stamp.Passed)
            director.TellQueue([.. yours.Where(one => one.Request.Shared).Select(one => (one.Entry, one.Request.Partners))]);
        stamp = now;
        var self = director.Self;
        all = QueueOrder.Merge(self, yours.ConvertAll(one => one.Entry with { Out = LeftOut(one.Request) }), director.OthersQueues);
        var elsewhere = own.Where(one => !starter.Here(one.Request)).Select(one => one.Entry.Id).ToHashSet();
        QueueItem[] items = [.. all.Select(queued => new QueueItem(queued.Entry.Id, Named(queued.Entry.Title), queued.Entry.Wait, queued.Entry.Added, queued.Uid,
            queued.Uid == self ? "You" : NameOf(queued.Uid) ?? "Your partner", queued.Uid == self,
            queued.Uid != self || !elsewhere.Contains(queued.Entry.Id), queued.Entry.Away, null, Names(queued.Entry.Out)))];
        first = Array.FindIndex(items, item => item is { Here: true, Away: false });
        if (first >= 0 && items[first].Mine && waits is var (id, why) && id == items[first].Id)
            items[first] = items[first] with { Waiting = why.TrimEnd('.') };
        Items = items;
    }

    private string? NameOf(string uid) => director.People.FirstOrDefault(person => person.Uid == uid)?.Name;

    // What is yours alone or a cast's keeps the partners picked before, who aren't asked.
    private int LeftOut(PlayRequest request) => QueueOrder.LeftOut(director.Uids, director.Self, request.Shared ? request.Partners : []);

    /// <summary>You first, then the others by their roles.</summary>
    private string Names(int left)
    {
        if (left == 0)
            return string.Empty;
        List<string> names = [.. director.Uids.Index().Where(one => (left & 1 << one.Index) != 0).OrderBy(one => one.Item != director.Self)
            .Select(one => one.Item == director.Self ? "you" : NameOf(one.Item) ?? "your partner")];
        return names.Count < 2 ? string.Concat(names) : $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}";
    }

    private void Tell(string text, bool problem)
    {
        LastNotice = (Now, text);
        Notice?.Invoke(text, problem);
    }

    /// <summary>A title there was no room to tell.</summary>
    public static string Named(string title) => title.Length > 0 ? title : "the next animation";

    private static int Held(int wait) => Math.Clamp(wait, 0, ToldQueue.MaxWait);
}
