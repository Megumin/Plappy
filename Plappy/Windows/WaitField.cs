using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>A playlist entry's timer as a small pill: dragged sideways, or clicked for a popup to type it in, with a few times to pick from.</summary>
internal static class WaitField
{
    // Seconds a step of a drag is, how far apart the steps are at 100 %, and as far as it goes. More can be typed.
    private const int Step = 5, Longest = 3600;
    private const float PerStep = 3;

    private static readonly int[] Picks = [30, 60, 120, 300];

    // Only one is dragged at a time, and one popup is open.
    private static int value;
    private static bool moved;
    private static string typed = string.Empty;

    public static float Width => ImGui.CalcTextSize("00:00").X + 14 * Theme.Current.Metrics.Scale;

    /// <summary>The new time in seconds once it is set, else null. A drag sets it as it is let go.</summary>
    public static int? Draw(string id, int wait, float width = 0, FontAwesomeIcon? icon = null)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        ImGui.PushID(id);
        ImGui.InvisibleButton("##wait", new Vector2(width > 0 ? width : Width, ImGui.GetFrameHeight()));
        var item = ImGuiP.GetItemID();
        var (hovered, held) = (ImGui.IsItemHovered(), ImGui.IsItemActive());
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        int? set = null;
        if (ImGui.IsItemActivated())
            (value, moved) = (wait, false);
        if (held && ImGui.IsMouseDragging(ImGuiMouseButton.Left, PerStep * scale))
        {
            moved = true;
            var steps = (int)MathF.Round(ImGui.GetMouseDragDelta(ImGuiMouseButton.Left, 0).X / (PerStep * scale));
            // On to whole steps, also from a time that was typed.
            value = steps == 0 ? wait : Math.Clamp((int)MathF.Round((float)wait / Step + steps) * Step, 0, Math.Max(Longest, wait));
        }
        if (ImGui.IsItemDeactivated())
        {
            if (moved && value != wait)
                set = value;
            else if (!moved && hovered)
            {
                typed = Digits.Time(wait);
                ImGui.OpenPopup("##set");
            }
        }
        if (hovered || held)
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
        if (!held)
            Ui.Tooltip("Its timer: how long the one before it plays. Then it starts as that one loops.\nDrag to change it, or click to type.");

        var lit = Motion.To(Motion.Id(item, 1), held ? 1 : hovered ? .6f : 0, .05f);
        var rounding = (max.Y - min.Y) / 2;
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Paint.Mix(palette.Frame, Paint.Violet, .07f + .10f * lit)), rounding);
        draw.AddRect(min, max, ImGui.GetColorU32(Paint.Mix(new Vector4(1, 1, 1, .10f), Paint.Pink, lit)), rounding, ImDrawFlags.None, 1);
        var text = Digits.Time(held && moved ? value : wait);
        var size = ImGui.CalcTextSize(text);
        var glyph = icon is { } shown ? Paint.IconSize(shown).X + 6 * scale : 0;
        var left = (min.X + max.X - size.X - glyph) / 2;
        if (icon is { } drawn)
            Paint.Icon(draw, drawn, new Vector2(left + (glyph - 6 * scale) / 2, (min.Y + max.Y) / 2), Paint.Mix(palette.Muted, Paint.Pink, .35f + .5f * lit));
        draw.AddText(new Vector2(MathF.Round(left + glyph), MathF.Round((min.Y + max.Y - size.Y) / 2)), ImGui.GetColorU32(palette.Text), text);

        if (ImGui.BeginPopup("##set"))
        {
            set = DrawPopup(wait) ?? set;
            ImGui.EndPopup();
        }
        ImGui.PopID();
        return set == wait ? null : set;
    }

    private static int? DrawPopup(int wait)
    {
        int? set = null;
        var gap = 4 * Theme.Current.Metrics.Scale;
        for (var i = 0; i < Picks.Length; i++)
        {
            if (i > 0)
                ImGui.SameLine(0, gap);
            var text = Digits.Time(Picks[i]);
            if (Chip.Draw(text, text, Picks[i] == wait))
                set = Picks[i];
        }
        if (ImGui.IsWindowAppearing())
            ImGui.SetKeyboardFocusHere();
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        using (Style.Override().Var(ImGuiStyleVar.FrameRounding, 6 * Theme.Current.Metrics.Scale))
            if (ImGui.InputText("##typed", ref typed, 8, ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll))
                set = Digits.Parse(typed);
        Ui.Hint(Digits.Parse(typed) == null ? "Minutes and seconds, like 1:30" : "Enter sets it");
        if (set != null)
            ImGui.CloseCurrentPopup();
        return set;
    }
}
