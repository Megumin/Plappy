using Plappy.Library;

namespace Plappy.Game;

/// <summary>
/// A play button's press, to be done now or later: the animation, your role, who takes the others by their ids in Slappy (null for yours, and
/// for all when you play alone), and with a cast who is picked for every role. No game access: the offline tests compile this file.
/// </summary>
internal sealed record PlayRequest(string AnimationId, int MyRole, string?[] Partners, CastPick[]? Picks)
{
    /// <summary>Whom a copy of your target is of, settled when it was asked for; -1 for you. Null goes by whoever is the target as it starts.</summary>
    public (int Index, nint Address)? Target { get; init; }

    /// <summary>Whether the picks are for outside GPose, where they are you and partners only this screen shows.</summary>
    public bool World { get; init; }

    /// <summary>Whether it is for GPose.</summary>
    public bool Posed => Picks != null && !World;

    public bool Shared => Picks == null && Partners.Any(uid => uid != null);

    public bool CopiesTarget => Picks?.Any(pick => pick is CastPick.New { Source.Kind: CastKind.Target }) == true;

    /// <summary>Whether it is for someone who is there now, and gone once GPose ends, or outside it once that begins.</summary>
    public bool InScene => Picks?.Any(pick => pick is CastPick.Actor) == true || Target is { Index: >= 0 };
}

/// <summary>What would help an animation that didn't start, by where the reason comes from.</summary>
internal enum Cause
{
    /// <summary>Someone has to see to it: a person or Slappy's relay said no, or it went wrong on the way.</summary>
    User,

    /// <summary>Nothing: it can never play as it was asked for.</summary>
    Flaw,

    /// <summary>Time: this client knew it before anything was sent, and it can be over by itself.</summary>
    Passing,
}

/// <summary>Why something didn't start.</summary>
internal sealed record Refusal(string Why, Cause Cause);

/// <summary>How an animation ended.</summary>
internal enum Ended
{
    /// <summary>Someone stopped it, moved, or started another.</summary>
    Stopped,
    Problem,

    /// <summary>It plays once, and was over.</summary>
    Over,
}
