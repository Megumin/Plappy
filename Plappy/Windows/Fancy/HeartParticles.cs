using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>Small pink and violet hearts in the air, a fixed number of them: each view that has some keeps its own. They move only in frames that draw them.</summary>
internal sealed class HeartParticles
{
    private const int Most = 96;

    private struct Heart
    {
        public Vector2 At, Speed;
        public Vector4 Colour;
        // Drag slows it down, lift pulls it up, sway is where in its swing from side to side it began.
        public float Size, Angle, Spin, Drag, Lift, Sway, Age, Life;
    }

    private readonly Heart[] hearts = new Heart[Most];
    private int next;
    private float due;

    /// <summary>Whether any is still to be seen.</summary>
    public bool Any
    {
        get
        {
            for (var i = 0; i < Most; i++)
                if (hearts[i].Age < hearts[i].Life)
                    return true;
            return false;
        }
    }

    public void Clear() => Array.Clear(hearts);

    /// <summary>
    /// Some that fly out from a point, slow down and rise as they fade. They take the place of older ones when there are too many. A force of 1
    /// carries them about 130 pixels at 100 %.
    /// </summary>
    public void Burst(Vector2 origin, int count, float force = 1)
    {
        var scale = Theme.Current.Metrics.Scale;
        for (var i = 0; i < Math.Min(count, Most); i++)
        {
            var (sin, cos) = MathF.SinCos(Between(0, MathF.Tau));
            hearts[Free() ?? next] = new Heart
            {
                At = origin, Speed = new Vector2(cos, sin) * Between(120, 420) * force * scale, Colour = Some(), Size = Between(8, 20) * MathF.Sqrt(force) * scale,
                Angle = Between(-.5f, .5f), Spin = Between(-1.6f, 1.6f), Drag = 3.2f, Lift = 90 * scale, Sway = Between(0, MathF.Tau), Life = Between(1.1f, 1.9f),
            };
            next = (next + 1) % Most;
        }
    }

    /// <summary>Slow ones that rise from the bottom edge of an area, as long as this is called every frame. The speed is in pixels a second at 100 %.</summary>
    public void Drift(Vector2 min, Vector2 max, float perSecond, float speed, float alpha = .4f)
    {
        var scale = Theme.Current.Metrics.Scale;
        for (due += perSecond * ImGui.GetIO().DeltaTime; due >= 1; due--)
        {
            if (Free() is not { } free)
                continue;
            var rise = speed * Between(.7f, 1.3f) * scale;
            hearts[free] = new Heart
            {
                At = new Vector2(Between(min.X, max.X), max.Y), Speed = new Vector2(0, -rise), Colour = Paint.Fade(Some(), alpha), Size = Between(7, 16) * scale,
                Angle = Between(-.3f, .3f), Spin = Between(-.25f, .25f), Sway = Between(0, MathF.Tau), Life = Math.Max(1, (max.Y - min.Y) / Math.Max(1, rise)),
            };
        }
    }

    /// <summary>Moves them on by so many seconds.</summary>
    public void Step(float seconds)
    {
        for (var i = 0; i < Most; i++)
        {
            ref var heart = ref hearts[i];
            heart.Age += seconds;
            if (heart.Age >= heart.Life)
                continue;
            heart.Speed *= MathF.Exp(-heart.Drag * seconds);
            heart.Speed.Y -= heart.Lift * seconds;
            heart.At += heart.Speed * seconds;
            heart.Angle += heart.Spin * seconds;
        }
    }

    /// <summary>Draws them inside an area, moved on by the frame's time unless they are held still.</summary>
    public void Draw(ImDrawListPtr draw, Vector2 min, Vector2 max, bool still = false)
    {
        if (!still)
            Step(ImGui.GetIO().DeltaTime);
        var scale = Theme.Current.Metrics.Scale;
        draw.PushClipRect(min, max, true);
        for (var i = 0; i < Most; i++)
        {
            ref var heart = ref hearts[i];
            if (heart.Age >= heart.Life)
                continue;
            var grown = Math.Min(1, heart.Age / .12f);
            var left = Math.Min(1, (heart.Life - heart.Age) / heart.Life / .45f);
            var side = MathF.Sin(heart.Age * 1.6f + heart.Sway) * 6 * scale * grown;
            Hearts.Draw(draw, heart.At + new Vector2(side, 0), heart.Size * (.4f + .6f * grown), Paint.Fade(heart.Colour, grown * left), heart.Angle);
        }
        draw.PopClipRect();
    }

    private int? Free()
    {
        for (var i = 0; i < Most; i++)
            if (hearts[(next + i) % Most] is var heart && heart.Age >= heart.Life)
                return (next + i) % Most;
        return null;
    }

    private static Vector4 Some() => Paint.Mix(Paint.Pink, Paint.Violet, Between(0, 1));

    private static float Between(float from, float to) => from + (to - from) * Random.Shared.NextSingle();
}
