using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;
using Plappy.Sync;

namespace Plappy.Windows.Fancy;

/// <summary>
/// One slider for each person, with the roles as its stops. Dragging one over someone else's role sends them to the one it leaves. The caller
/// moves the seats (<see cref="RoleSeats.Move"/>) when a slider says so, and the other knobs follow by themselves.
/// </summary>
internal static class RoleSliders
{
    // Half the track's height, the knob's radius, and how far the track stays inside its item, for the glow and the knob's swing past the end.
    private const float Half = 5, Knob = 10, Room = 5;

    /// <summary>What to keep free beside the picker for the role's name: the same for all rows, so the pickers don't change with the roles.</summary>
    public static float NameRoom(float widest) => Math.Min(widest, ImGui.GetContentRegionAvail().X * .45f) + ImGui.GetStyle().ItemSpacing.X;

    /// <summary>The role a row sits on, at the right end of the line whose picker left <paramref name="room"/> free.</summary>
    public static void Name(string name, Vector4 colour, float room)
    {
        ImGui.SameLine();
        var at = ImGui.GetCursorScreenPos();
        var size = new Vector2(Math.Max(1, room - ImGui.GetStyle().ItemSpacing.X), ImGui.GetFrameHeight());
        var text = ImGui.CalcTextSize(name).X;
        ImGui.Dummy(size);
        var draw = ImGui.GetWindowDrawList();
        draw.PushClipRect(at, at + size, true);
        draw.AddText(at + new Vector2(Math.Max(0, size.X - text), (size.Y - ImGui.GetTextLineHeight()) / 2), ImGui.GetColorU32(colour), name);
        draw.PopClipRect();
        if (text > size.X + 1)
            Ui.Tooltip(name);
    }

    /// <summary>A row's slider, as wide as what is left of the line. True when it was dragged to another role, which is then in <paramref name="role"/>.</summary>
    public static bool Draw(string id, RoleSeats seats, int row, ReadOnlySpan<Vector4> colours, bool you, out int role)
    {
        var scale = Theme.Current.Metrics.Scale;
        var knob = Knob * scale;
        ImGui.InvisibleButton(id, new Vector2(Math.Max(6 * knob, ImGui.GetContentRegionAvail().X), 2 * (knob + 3 * scale)));
        var item = ImGuiP.GetItemID();
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var (left, right) = (MathF.Round(min.X + Room * scale), MathF.Round(max.X - Room * scale));
        var (first, last) = (left + knob, right - knob);
        var y = MathF.Round((min.Y + max.Y) / 2);
        var steps = seats.Count - 1;
        var held = steps > 0 && ImGui.IsItemActive();
        var hovered = steps > 0 && ImGui.IsItemHovered();

        // Where the knob is, counted in stops, so it stays with them as the window changes its width.
        role = seats[row];
        float at = role;
        if (held)
        {
            at = Math.Clamp((ImGui.GetIO().MousePos.X - first) / (last - first), 0, 1) * steps;
            Motion.Set(item, at);
            role = (int)(at + .5f);
        }
        else if (steps > 0)
            at = Motion.Spring(item, role);

        var lit = Motion.To(Motion.Id(item, 1), held ? 1 : hovered ? .55f : 0, .06f);
        var draw = ImGui.GetWindowDrawList();
        DrawTrack(draw, left, right, first, last, y, seats.Count, colours, lit);

        var centre = new Vector2(steps > 0 ? Soften(first + (last - first) * at / steps) : (left + right) / 2, y);
        DrawKnob(draw, centre, knob * (1 + .1f * lit), Under(at, seats.Count, colours), lit);
        if (you)
            Hearts.Draw(draw, centre + new Vector2(0, .5f * scale), knob * (1.05f + .2f * lit * Motion.Beat(Motion.Id(item, 2), 1.3f)), new Vector4(1, 1, 1, .95f));
        return role != seats[row];

        // Past an end the knob is held back: it never leaves the item.
        float Soften(float x)
        {
            var most = (Room - 1) * scale;
            return x < first ? first - most * (1 - MathF.Exp((x - first) / most)) : x > last ? last + most * (1 - MathF.Exp((last - x) / most)) : x;
        }
    }

    private static void DrawTrack(ImDrawListPtr draw, float left, float right, float first, float last, float y, int count, ReadOnlySpan<Vector4> colours, float lit)
    {
        var scale = Theme.Current.Metrics.Scale;
        var half = MathF.Round(Half * scale);
        var alpha = .42f + .2f * lit;
        draw.AddRectFilled(new Vector2(left, y - half), new Vector2(right, y + half), ImGui.GetColorU32(Theme.Current.Palette.Frame), half);
        if (count < 2)
            draw.AddRectFilled(new Vector2(left, y - half), new Vector2(right, y + half), ImGui.GetColorU32(Paint.Fade(colours[0], alpha)), half);
        // A piece from stop to stop, joined on whole pixels so nothing shows between them.
        var from = left;
        for (var i = 1; i < count; i++)
        {
            var to = i == count - 1 ? right : MathF.Round(first + (last - first) * i / (count - 1));
            var corners = count == 2 ? ImDrawFlags.RoundCornersAll : i == 1 ? ImDrawFlags.RoundCornersLeft : i == count - 1 ? ImDrawFlags.RoundCornersRight : ImDrawFlags.RoundCornersNone;
            Paint.GradientRect(draw, new Vector2(from, y - half), new Vector2(to, y + half), Paint.Fade(Of(i - 1, colours), alpha), Paint.Fade(Of(i, colours), alpha), half, false, corners);
            from = to;
        }
        draw.AddRect(new Vector2(left, y - half), new Vector2(right, y + half), ImGui.GetColorU32(new Vector4(1, 1, 1, .08f)), half, ImDrawFlags.None, 1);
        for (var i = 0; count > 1 && i < count; i++)
            draw.AddCircleFilled(new Vector2(first + (last - first) * i / (count - 1), y), 2.5f * scale, ImGui.GetColorU32(Paint.Mix(Of(i, colours), Vector4.One, .35f)));
    }

    private static void DrawKnob(ImDrawListPtr draw, Vector2 centre, float radius, Vector4 colour, float lit)
    {
        var scale = Theme.Current.Metrics.Scale;
        Paint.Glow(draw, centre, radius, Paint.Fade(colour, .22f + .43f * lit), (4 + 5 * lit) * scale);
        draw.AddCircleFilled(centre + new Vector2(0, 1.5f * scale), radius + .5f * scale, ImGui.GetColorU32(new Vector4(0, 0, 0, .35f)));
        Paint.GradientCircle(draw, centre, radius, Paint.Mix(colour, Vector4.One, .28f), Paint.Mix(colour, new Vector4(0, 0, 0, 1), .18f));
        draw.AddCircleFilled(centre - new Vector2(.32f, .42f) * radius, .24f * radius, ImGui.GetColorU32(new Vector4(1, 1, 1, .45f)));
        draw.AddCircle(centre, radius - .5f * scale, ImGui.GetColorU32(new Vector4(1, 1, 1, .4f + .3f * lit)), 0, 1.3f * scale);
    }

    /// <summary>The colour of the role under the knob, mixed with the next one's on the way there.</summary>
    private static Vector4 Under(float at, int count, ReadOnlySpan<Vector4> colours)
    {
        at = Math.Clamp(at, 0, count - 1);
        var part = at - (int)at;
        return Paint.Mix(Of((int)at, colours), Of(Math.Min((int)at + 1, count - 1), colours), part * part * (3 - 2 * part));
    }

    private static Vector4 Of(int role, ReadOnlySpan<Vector4> colours) => colours[role % colours.Length];
}
