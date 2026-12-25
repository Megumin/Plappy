namespace Plappy.Sync;

/// <summary>
/// The speeds Plappy wrote on a clip that may still come back. Slappy takes the speed it finds for the clip's own, writes its own over it every
/// frame, and puts the first one back when it lets go, which may be long after the user has set another one here. No game access: the offline
/// tests compile this file.
/// </summary>
internal sealed class WrittenSpeeds
{
    private const float Tolerance = .005f;
    private const int Most = 4;

    // Newest first.
    private readonly List<float> older = [];
    // Whether the last one can have been found: it was seen on the clip, or went over one that was still there.
    private bool stood;

    /// <summary>The one written last; 1 before any.</summary>
    public float Last { get; private set; } = 1;

    /// <summary>Whether there is one to take off again.</summary>
    public bool Any => !Same(Last, 1) || older.Count > 0;

    public static bool Same(float speed, float other) => Math.Abs(speed - other) <= Tolerance;

    /// <summary>Whether a speed is one of Plappy's, or 1, as the game makes a clip.</summary>
    public bool Has(float speed) => Same(speed, 1) || Same(speed, Last) || older.Exists(one => Same(speed, one));

    /// <summary>
    /// A speed goes on the clip. <paramref name="there"/>: whether the last one was still on it, to the digit. Then nobody has it to put back,
    /// and it is dropped: kept, it would only hide a speed of someone else's that comes to the same. If it was not, someone may have written
    /// over it, at a speed that passes for Plappy's. Those written while that goes on never stay on the clip, so they aren't kept: a slider
    /// that is dragged meanwhile would push out the one that counts.
    /// </summary>
    public void Write(float speed, bool there)
    {
        stood |= there;
        if (speed == Last)
            return;
        if (stood && !there && !Same(Last, 1))
        {
            older.Remove(Last);
            older.Insert(0, Last);
            if (older.Count > Most)
                older.RemoveAt(Most);
        }
        (Last, stood) = (speed, there);
    }

    public void Clear()
    {
        older.Clear();
        (Last, stood) = (1, false);
    }
}

/// <summary>Whether a clip that Plappy no longer keeps is to be set back to its own speed, look by look.</summary>
internal sealed class SpeedBack(WrittenSpeeds speeds)
{
    private float last = float.NaN;

    /// <summary>
    /// Whether <paramref name="speed"/> is one of Plappy's that came back. The same one again right after it was taken off is written every
    /// frame: that is someone else's speed that happens to be the same.
    /// </summary>
    public bool Due(float speed)
    {
        var due = !WrittenSpeeds.Same(speed, 1) && speeds.Has(speed) && !WrittenSpeeds.Same(speed, last);
        last = speed;
        return due;
    }
}
