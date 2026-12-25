using Plappy.Sync;

namespace Plappy.Windows;

/// <summary>The playlist as the panel and the dock show it. Plain data like <see cref="PlayingState"/>.</summary>
internal sealed class QueueState
{
    public IReadOnlyList<QueueItem> Items { get; set; } = [];

    /// <summary>The one that is next, which needn't be the first; null without one.</summary>
    public QueueItem? Head { get; set; }

    /// <summary>How many of them are the user's.</summary>
    public int Mine { get; set; }

    /// <summary>How many were the user's as they set out to save them.</summary>
    public int Taken { get; set; }

    /// <summary>Whether one of the user's is passed over until they try again.</summary>
    public bool Paused { get; set; }

    /// <summary>Lines for those there was no room to tell: "+2 more from Bee".</summary>
    public IReadOnlyList<string> More { get; set; } = [];

    /// <summary>Seconds until the head's timer is out; null while nothing plays.</summary>
    public double? SwitchIn { get; set; }

    /// <summary>Whether the timer is out, and the head starts as the animation loops.</summary>
    public bool AtLoop { get; set; }

    /// <summary>Whether the head starts as soon as it can, with nothing playing.</summary>
    public bool Starting { get; set; }

    /// <summary>Whether an animation plays that can be skipped from.</summary>
    public bool Playing { get; set; }

    public bool InGPose { get; set; }

    /// <summary>What there was to say in the last few seconds, or null.</summary>
    public (string Text, bool Problem)? Notice { get; set; }

    /// <summary>Why a playlist can't be saved under a name, or null.</summary>
    public Func<string, string?> NameProblem { get; set; } = _ => null;
}

/// <summary>What the user did with the playlist in one frame.</summary>
internal struct QueueActions
{
    public bool Start, Skip, Clear;

    /// <summary>The id of an entry to take out.</summary>
    public string? Remove;

    /// <summary>A new timer for an entry, in seconds.</summary>
    public (string Id, int Seconds)? Wait;

    /// <summary>An entry that goes up (-1) or down (1) among the user's.</summary>
    public (string Id, int By)? Move;

    /// <summary>The user sets out to save: their entries are kept as they are now, until there is a name.</summary>
    public bool Take;

    /// <summary>The name under which the entries that were taken are saved.</summary>
    public string? Save;
}
