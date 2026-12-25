namespace Plappy.Windows;

/// <summary>What Slappy &amp; Grabby's DPS does among the people in the animation, as the panel shows it. Plain data like <see cref="PlayingState"/>.</summary>
internal sealed class SlappyState
{
    /// <summary>Whether that Slappy can be told anything. If not, every control is off.</summary>
    public bool Available { get; set; }

    /// <summary>Whether DPS is switched on in Slappy.</summary>
    public bool DpsOn { get; set; }

    /// <summary>What went wrong, or null.</summary>
    public string? Problem { get; set; }

    /// <summary>In GPose anyone can do it with anyone, and all of it can be ended here. Outside, one of the two is always the user.</summary>
    public bool Posed { get; set; }

    /// <summary>Who can take part, in the order of the animation's roles.</summary>
    public IReadOnlyList<SlappyPerson> People { get; set; } = [];

    /// <summary>What runs now among them.</summary>
    public IReadOnlyList<SlappyDps> Running { get; set; } = [];

    /// <summary>How fast everything goes that the user takes part in: 0 to 4, with 1 as 100 %.</summary>
    public float Speed { get; set; } = 1;

    /// <summary>
    /// Which of Slappy's heart buttons can be pressed: bit 0 climax, 1 cum or squirt, 2 clean up, 3 push out. The climax is off for 15 seconds
    /// after one.
    /// </summary>
    public int Hearts { get; set; }
}

/// <summary>Someone in the animation, by their object index.</summary>
internal readonly record struct SlappyPerson(int Index, string Name, bool You);

/// <summary>A DPS that runs: who gives to whom (object indices), the spot by Slappy's number, and whether the user is one of them.</summary>
internal readonly record struct SlappyDps(int Giver, int Receiver, int Spot, bool Mine);
