using Plappy.Library;
using Plappy.Sync;

namespace Plappy.Game;

/// <summary>What <see cref="PlayQueue"/> goes by: when the animation began, when it loops, how it ended, and what the others have in the playlist.</summary>
internal sealed unsafe partial class Director
{
    private readonly LoopWatch loop = new();
    // Your entries, told in every shared animation, and whom each is with.
    private IReadOnlyList<(QueueEntry Entry, string?[] Partners)> queue = [];

    /// <summary>When the animation began, in real time on this clock (Unix ms); 0 before.</summary>
    public long StartedAt => startedOn ? startAt : 0;

    /// <summary>Whether anybody waits for the animation to loop: only then its clip is watched.</summary>
    public bool Watching { get; set; }

    /// <summary>
    /// Goes up each time the animation begins again: its clip loops, seen while <see cref="Watching"/>, or an emote that plays once starts its
    /// next round.
    /// </summary>
    public int Loops { get; private set; }

    /// <summary>The looping clip that is watched for it: where it is and how long, in seconds; null while there is none.</summary>
    public (float Time, float Length)? Clip { get; private set; }

    /// <summary>Goes up each time an animation ends, also when another takes its place at once.</summary>
    public int Endings { get; private set; }

    /// <summary>
    /// How the last one ended, for <see cref="Ended.Problem"/> with why, and which one it was (<see cref="Run"/>): meanwhile another may have
    /// begun, or been refused.
    /// </summary>
    public (int Run, Ended How, Cause Cause, string Why) LastEnding { get; private set; }

    /// <summary>The number of the animation that began last: one more for each.</summary>
    public int Run { get; private set; }

    /// <summary>The <see cref="Run"/> whose failure isn't told here, since the playlist does that, with the entry's title; 0 for none.</summary>
    public int Quiet { get; set; }

    /// <summary>Goes up with every <see cref="Stop"/>, also while nothing plays.</summary>
    public int Stops { get; private set; }

    public bool InGPose => client.IsGPosing;

    /// <summary>Whether you are in GPose while an animation goes on outside it.</summary>
    public bool Aside => stage != null && kind != Kind.GPose && client.IsGPosing;

    /// <summary>Whom a copy of your target would be of now; -1 for you.</summary>
    public (int Index, nint Address) WhoIsCopied()
    {
        var you = YourIndex();
        var whom = cast.From(new CastSource(CastKind.Target), you, Target());
        return whom < 0 || whom == you ? (-1, 0) : (whom, objects.GetObjectAddress(whom));
    }

    /// <summary>Whether everyone a request is for is still there. Whoever gets their place in the game later is someone else.</summary>
    public bool StillThere(PlayRequest request) => request.Picks?.OfType<CastPick.Actor>().All(Holds) != false &&
        (request.Target is not { Index: >= 0 } whom || objects.GetObjectAddress(whom.Index) == whom.Address);

    /// <summary>Why nothing can begin just now, whatever it is; null when it can.</summary>
    public string? Unable => !penumbra.Ready ? "Penumbra isn't running." : client.IsGPosing ? null : Blocked();

    /// <summary>Your id in a shared animation; empty without one.</summary>
    public string Self => session?.Self ?? string.Empty;

    /// <summary>Another value whenever <see cref="OthersQueues"/> may have changed.</summary>
    public (string Session, int Changes) QueueStamp => session is { } on ? (on.Id, on.QueueChanges) : (string.Empty, 0);

    public IReadOnlyList<QueueOf> OthersQueues => session?.Others ?? [];

    /// <summary>Everyone in a shared animation, by their roles; empty without one.</summary>
    public IReadOnlyList<string> Uids => session?.Uids ?? [];

    /// <summary>Whether the host has entries it couldn't tell at all, so that nobody else knows which comes first.</summary>
    public bool QueueHidden => session is { QueueHidden: true };

    /// <summary>Your own entries, in order, for the others to see, and whom each is with.</summary>
    public void TellQueue(IReadOnlyList<(QueueEntry Entry, string?[] Partners)> own)
    {
        queue = own;
        TellQueue();
    }

    // Whom they leave out is another for each animation.
    private void TellQueue()
    {
        if (session is { } on)
            on.Queue([.. queue.Select(one => one.Entry with { Out = QueueOrder.LeftOut(on.Uids, on.Self, one.Partners) })]);
    }

    /// <summary>
    /// Watches the clip of the one the others are placed from, or of the next who loops while that one is away or plays only once.
    /// </summary>
    private void WatchLoop(Stage on)
    {
        // Its rounds are counted.
        if (repeats || !Watching)
        {
            NoLoop();
            return;
        }
        var first = kind == Kind.Shared ? on.People.First(person => person.Uid == session!.HostUid) : on.People[0];
        var watched = on.People.OrderBy(person => person != first).FirstOrDefault(person => person is { Index: >= 0, State: Readiness.Ready, Detour: null, Files: not null } &&
            book.Timeline(person.Key) is { Loops: true } && on.Shows(person));
        if (watched == null || player.Clip(watched.Index, watched.Files!.Main) is not var (control, time, whole))
        {
            NoLoop();
            return;
        }
        Clip = (time, whole);
        if (loop.Next(watched.Index, control, time, whole))
            Loops++;
    }

    private void NoLoop()
    {
        Clip = null;
        loop.Lose();
    }

    /// <summary>
    /// Whether an emote that plays once is over, or as good as: the others' clients end it a moment sooner or later. Someone who joined isn't
    /// told how long it takes.
    /// </summary>
    private bool AsGoodAsOver(long now) =>
        startedOn && !repeats && stage is { } on && (length > 0 ? length : Length(on)) is > 0 and var whole && pace.Seconds(now) >= whole - 1;
}
