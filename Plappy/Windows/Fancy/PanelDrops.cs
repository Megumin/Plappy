namespace Plappy.Windows.Fancy;

/// <summary>One group of falling drops per pulse. Time and distance from the nearer corner keep them attached while the panel moves or resizes.</summary>
internal sealed class PanelDrops
{
    internal readonly record struct Splash(bool Clear, bool Right, float Size, float Across, float Age)
    {
        // Seconds from impact, in the slower white liquid's time.
        public float Since => (Age - .34f) * (Clear ? 1.65f : 1);
        public float Spread => Smooth(Since / .56f);
        public float Flow => Math.Clamp((Since - .56f) / 1.85f, 0, 1);
        public float Fade => 1 - Smooth((Since - 2.12f) / .56f);

        private static float Smooth(float t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }

    private readonly Splash[] splashes = new Splash[10];
    private int count, run;
    private bool whiteRight, clearRight = true;

    public ReadOnlySpan<Splash> Active => splashes.AsSpan(0, count);

    public void Clear() => count = 0;

    public void Receive(int playing, bool visible, (float Cum, float Squirt) pulse)
    {
        if (!visible || playing != run)
            Clear();
        run = playing;
        if (!visible)
            return;
        Add(pulse.Cum, false, ref whiteRight);
        Add(pulse.Squirt, true, ref clearRight);
    }

    private void Add(float power, bool clear, ref bool right)
    {
        if (power is not (> 0 and <= 1))
            return;
        if (count == splashes.Length)
        {
            Active[1..].CopyTo(splashes);
            count--;
        }
        splashes[count++] = new Splash(clear, right, (.52f + .48f * power) * (clear ? .75f : 1), .13f + .18f * Random.Shared.NextSingle(), 0);
        right = !right;
    }

    public void Step(float seconds)
    {
        var kept = 0;
        for (var i = 0; i < count; i++)
        {
            var next = splashes[i] with { Age = splashes[i].Age + seconds };
            if (next.Fade > 0)
                splashes[kept++] = next;
        }
        count = kept;
    }
}
