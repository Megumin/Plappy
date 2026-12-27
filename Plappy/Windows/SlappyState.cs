using Plappy.Game;

namespace Plappy.Windows;

/// <summary>What Slappy &amp; Grabby's DPS does among the people in the animation, as the panel shows it. Plain data like <see cref="PlayingState"/>.</summary>
internal sealed class SlappyState
{
    /// <summary>Whether that Slappy can be told anything. If not, every control is off.</summary>
    public bool Available { get; set; }

    /// <summary>Whether DPS is switched on in Slappy.</summary>
    public bool DpsOn { get; set; }

    /// <summary>Why no DPS can be started or ended now, or null.</summary>
    public string? Problem { get; set; }

    /// <summary>Why the DPS that was clicked a few seconds ago didn't start or end, or null.</summary>
    public string? Refused { get; set; }

    /// <summary>In GPose, and with partners Plappy added, anyone can do it with anyone, and all of it can be ended here. Else one of the two is always the user.</summary>
    public bool Posed { get; set; }

    /// <summary>Who can take part, in the order of the animation's roles.</summary>
    public IReadOnlyList<PanelPerson> People { get; set; } = [];

    /// <summary>What runs now among them.</summary>
    public IReadOnlyList<PanelDps> Running { get; set; } = [];

    /// <summary>How fast everything goes that the user takes part in: 0 to 4, with 1 as 100 %.</summary>
    public float Speed { get; set; } = 1;

    /// <summary>
    /// Which of Slappy's heart buttons can be pressed: bit 0 climax, 1 cum or squirt, 2 clean up, 3 push out. The climax is off for a while
    /// after your own.
    /// </summary>
    public int Hearts { get; set; }
}
