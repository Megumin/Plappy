using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;

namespace Plappy.Windows.Fancy;

/// <summary>
/// Values that move towards a target, kept by ImGui id. One that wasn't asked for in the last frame begins at its target, so nothing plays
/// late when a window opens again. Draw thread only.
/// </summary>
internal static class Motion
{
    private const int Most = 1024;
    // The spring's speed in radians a second, and how much of critical damping it has: it passes its target by about 8 %.
    private const float Stiffness = 16, Damping = .62f;

    private struct State
    {
        public float Value, Speed;
        public int Seen;
    }

    private static readonly Dictionary<uint, State> States = [];

    /// <summary>The id of another value of the same item.</summary>
    public static uint Id(uint item, uint part) => (item ^ part) * 16777619;

    /// <summary>Goes to the target, half of what is left in every half-life (seconds).</summary>
    public static float To(uint id, float target, float halfLife)
    {
        ref var state = ref Of(id, target, out var step);
        state.Value = target + (state.Value - target) * MathF.Pow(.5f, step / halfLife);
        if (MathF.Abs(state.Value - target) < .001f)
            state.Value = target;
        return state.Value;
    }

    /// <summary>To 1 while it is on and back to 0, for items there are hundreds of: only those not at 0 are kept.</summary>
    public static float Lit(uint id, bool on, float halfLife)
    {
        if (!on && !States.ContainsKey(id))
            return 0;
        ref var state = ref Of(id, 0, out var step);
        var target = on ? 1 : 0;
        state.Value = target + (state.Value - target) * MathF.Pow(.5f, step / halfLife);
        if (MathF.Abs(state.Value - target) < .004f)
            state.Value = target;
        var value = state.Value;
        if (!on && value == 0)
            States.Remove(id);
        return value;
    }

    /// <summary>Goes to the target, a little past it, and back. For values of about 0 to 10.</summary>
    public static float Spring(uint id, float target)
    {
        ref var state = ref Of(id, target, out var step);
        // The damped oscillator solved for the step, so a long frame can't throw it off.
        var swing = Stiffness * MathF.Sqrt(1 - Damping * Damping);
        var away = state.Value - target;
        var push = (state.Speed + Damping * Stiffness * away) / swing;
        var (sin, cos) = MathF.SinCos(swing * step);
        var fade = MathF.Exp(-Damping * Stiffness * step);
        var now = fade * (away * cos + push * sin);
        state.Speed = fade * swing * (push * cos - away * sin) - Damping * Stiffness * now;
        state.Value = target + now;
        if (MathF.Abs(now) < .0005f && MathF.Abs(state.Speed) < .005f)
            (state.Value, state.Speed) = (target, 0);
        return state.Value;
    }

    /// <summary>Puts a value somewhere at once; it goes on from there, at rest.</summary>
    public static void Set(uint id, float value)
    {
        ref var state = ref Of(id, value, out _);
        (state.Value, state.Speed) = (value, 0);
    }

    /// <summary>A heartbeat, 0 at rest to 1: two beats and a pause, <paramref name="perSecond"/> times a second.</summary>
    public static float Beat(uint id, float perSecond)
    {
        ref var state = ref Of(id, 0, out var step);
        state.Value = (state.Value + step * perSecond) % 1;
        return MathF.Min(1, Bump(state.Value, .12f, .07f) + .6f * Bump(state.Value, .36f, .08f));

        static float Bump(float at, float middle, float width) => MathF.Exp(-(at - middle) * (at - middle) / (width * width));
    }

    private static ref State Of(uint id, float start, out float step)
    {
        if (States.Count >= Most && !States.ContainsKey(id))
            States.Clear();
        ref var state = ref CollectionsMarshal.GetValueRefOrAddDefault(States, id, out var known);
        var frame = ImGui.GetFrameCount();
        if (!known || frame - state.Seen > 1)
            state = new State { Value = start, Seen = frame };
        step = frame == state.Seen ? 0 : ImGui.GetIO().DeltaTime;
        state.Seen = frame;
        return ref state;
    }
}
