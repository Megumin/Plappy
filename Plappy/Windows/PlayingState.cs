using System.Numerics;

namespace Plappy.Windows;

/// <summary>What plays, as the playing view and the dock show it. Plain data that the window fills each frame, so they can be drawn with made-up data too.</summary>
internal sealed class PlayingState
{
    public string Title { get; set; } = string.Empty;

    /// <summary>Who plays, in one line, with their roles where they are known.</summary>
    public string Cast { get; set; } = string.Empty;

    /// <summary>Seconds into the animation; null before it starts.</summary>
    public double? Elapsed { get; set; }

    public string Status { get; set; } = string.Empty;

    public bool StatusIsProblem { get; set; }

    public float Speed { get; set; } = 1;

    public float MinSpeed { get; set; } = .25f;

    public float MaxSpeed { get; set; } = 2;

    /// <summary>Why the speed can't be set, or null.</summary>
    public string? SpeedProblem { get; set; }

    /// <summary>Whether another plugin sets the pace right now.</summary>
    public bool PacedElsewhere { get; set; }

    /// <summary>The people who can be moved, and which of them is.</summary>
    public IReadOnlyList<string> Movable { get; set; } = [];

    public int Who { get; set; }

    /// <summary>Where that one looks on the screen from above, in radians clockwise from away from the camera.</summary>
    public float Facing { get; set; }

    /// <summary>Why nobody can be moved, or null.</summary>
    public string? MoveProblem { get; set; }

    public PlaceState Places { get; set; }

    /// <summary>Whether the handles in the world are shown.</summary>
    public bool Handles { get; set; }

    public bool SlappyLoaded { get; set; }

    public bool DpsOn { get; set; }

    public SlappyControls Slappy { get; set; } = new(0, false, true, true, 1);
}

/// <summary>What Slappy &amp; Grabby's DPS is set to: the spot as in <see cref="SlappySection.Spots"/>, the side, and the speed with 1 as 100 %.</summary>
internal readonly record struct SlappyControls(int Spot, bool Receives, bool Align, bool Sync, float Speed);

/// <summary>What the user did in the playing view or the dock in one frame.</summary>
internal struct PlayingActions
{
    public bool Stop, Library, Controls;

    /// <summary>Hides the panel; the animation goes on.</summary>
    public bool Hide;

    /// <summary>Opens or closes the handles in the world.</summary>
    public bool Handles;

    /// <summary>A new speed.</summary>
    public float? Speed;

    /// <summary>Someone else to move.</summary>
    public int? Who;

    /// <summary>Whether the pad, the lever or the dial is held. Once none is, whoever was moved stays there.</summary>
    public bool Held;

    /// <summary>The pad's push to the right and away from the camera, at most 1 long, and the lever's upwards, -1 to 1.</summary>
    public Vector2 Push;
    public float Lift;

    /// <summary>How far the dial went in this frame, in radians clockwise from above.</summary>
    public float Turn;

    public PlaceAction Place;

    /// <summary>All of Slappy's controls, with the one that was changed.</summary>
    public SlappyControls? Slappy;

    public bool Climax;

    /// <summary>Does what was asked about which window is shown.</summary>
    public readonly void Switch(ViewSwitch views)
    {
        if (Library || Controls)
            views.Show(Controls);
        if (Hide)
            views.Hide();
    }
}
