using Plappy.Library;
using Plappy.Sync;

namespace Plappy.Game;

/// <summary>Starts an animation of the library the way the window does, also with the window closed. Framework thread only.</summary>
internal sealed unsafe class Starter(Configuration config, LibraryStore library, ModLibrary mods, WireMaker wires, Director director, SlappyLink slappy, ActorPlayer player, Func<bool> inGPose)
{
    /// <summary>
    /// The DPS it is started with: the user's own, else what its clips look like; null while those are still being read. Nothing is picked for
    /// someone who has DPS off, or a Slappy too old for it.
    /// </summary>
    public DpsPlan? Plan(PairAnimation animation, PlayRequest request) => animation.DpsByHand ? new DpsPlan(animation.Dps, false)
        : !config.AutoDps || animation.Roles.Count < 2 || (request.Picks != null ? !slappy.DpsOn : !slappy.DpsLive) ? new DpsPlan([], true)
        : Guess(animation, request) is { } links ? new DpsPlan(links, true) : null;

    /// <summary>What its clips look like, on the bodies of those who will play it as far as they are known; null while the clips are being read.</summary>
    public List<DpsLink>? Guess(PairAnimation animation, PlayRequest request) => wires.Get(animation) is { } wire
        ? [.. DpsGuess.OnBodies(wire.Dps, role => (request.Picks?.ElementAtOrDefault(role) is { } pick ? director.BodyFor(pick, request.Target)
            : director.BodyFor(role == request.MyRole, Find(request.Partners.ElementAtOrDefault(role)))) is not { Female: false })] : null;

    /// <summary>Whether it is for where you are: in GPose, or outside.</summary>
    public bool Here(PlayRequest request) => request.Picks != null == inGPose();

    /// <summary>Why it can't be started here and now, for a reason that isn't about this animation; null when it can.</summary>
    public string? Waits(PlayRequest request) => request.Picks != null && !inGPose() ? "Enter GPose first."
        : request.Picks == null && inGPose() ? "Leave GPose first." : director.Unable;

    /// <summary>Has its files looked up anew, in case an option was switched since. The clips that were read are kept.</summary>
    public void Refresh(PlayRequest request) => wires.Forget(request.AnimationId);

    /// <summary>
    /// Whether waiting a little longer is no use: its clips are read, and whoever takes part is there. Someone may be drawn again just now, as
    /// after the animation before, and Slappy loses them meanwhile. Whatever else is wrong, <see cref="Play"/> says.
    /// </summary>
    public bool Ready(PlayRequest request)
    {
        if (library.Find(request.AnimationId) is not { } animation)
            return mods.Settled;
        if (Problem(animation, request) != null)
            return true;
        if (request.Picks is { } picks)
            return Read(animation, request) && (!picks.Any(pick => pick is CastPick.You or CastPick.New { Source.Kind: CastKind.You }) || Drawn(director.YourIndex()));
        return Drawn(director.YourIndex()) && (!request.Shared || Read(animation, request) && Others(request).All(uid => Find(uid) is { } peer && Away(peer) == null && Drawn(peer.Index)));
    }

    /// <summary>Whether its clips are read, which asking for them also begins.</summary>
    public bool Read(PlayRequest request) => library.Find(request.AnimationId) is { } animation ? Read(animation, request) : mods.Settled;

    /// <summary>Plays it; why not, or null.</summary>
    public string? Play(PlayRequest request) => Start(request)?.Why;

    /// <summary>Plays it; why not and what would help, or null. What plays goes on when it is refused, unless that turned out too late.</summary>
    public Refusal? Start(PlayRequest request)
    {
        if (Waits(request) is { } waits)
            return new Refusal(waits, Cause.Passing);
        if (library.Find(request.AnimationId) is not { } animation)
            return mods.Settled ? new Refusal("It isn't in your library any more.", Cause.Flaw) : new Refusal("Your mods are still being looked through.", Cause.Passing);
        if (Problem(animation, request) is { } problem)
            return new Refusal(problem, Cause.Flaw);
        if (request is { Picks: null, Shared: false })
            return director.StartSolo(animation, request.MyRole);
        if (wires.Placed(animation) is not { } placed || Plan(animation, request) is not { } plan)
            return new Refusal("Its clips are still being read.", Cause.Passing);
        if (request.Picks is { } picks)
            return director.StartInGPose(placed, picks, plan, request.Target);
        foreach (var uid in Others(request))
            if (Find(uid) is not { } peer)
                return new Refusal("Your partner isn't connected in Slappy & Grabby.", Cause.Passing);
            else if (Away(peer) is { } why)
                return new Refusal(why, peer.Denied ? Cause.User : Cause.Passing);
        return director.StartShared(placed, request.MyRole, [.. request.Partners.Select((uid, role) => role == request.MyRole ? null : Find(uid))], plan);
    }

    /// <summary>What is wrong with it that time doesn't change, or null.</summary>
    private static string? Problem(PairAnimation animation, PlayRequest request) =>
        animation.Roles.Count == 0 || animation.Roles.Exists(role => role.Key.Length == 0 || role.Mod.Length == 0) ? "A role has no animation yet."
        : (request.Picks?.Length ?? request.Partners.Length) != animation.Roles.Count || request.MyRole < 0 || request.MyRole >= animation.Roles.Count ? "Its roles have changed."
        : request.Shared && request.Partners.Where((uid, role) => role != request.MyRole && uid == null).Any() ? "Pick someone for every role."
        : null;

    private static string? Away(Peer peer) => peer.Denied ? $"Animation Sync is set to Deny for {peer.Name} in Slappy & Grabby."
        : !peer.Ready ? $"{peer.Name} isn't running Plappy."
        : peer.Index < 0 ? $"{peer.Name} isn't near you." : null;

    private static IEnumerable<string?> Others(PlayRequest request) => request.Partners.Where((_, role) => role != request.MyRole);

    private bool Read(PairAnimation animation, PlayRequest request) => request is { Picks: null, Shared: false } || wires.Placed(animation) != null && Plan(animation, request) != null;

    private Peer? Find(string? uid) => uid == null ? null : slappy.Peers.FirstOrDefault(peer => peer.Uid == uid);

    private bool Drawn(int index) => ActorPlayer.Skeleton(player.At(index)) != null;
}
