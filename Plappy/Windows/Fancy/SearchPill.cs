using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>LinkUi's search field as a pill, with a magnifier in front and the button that clears it inside. The ids and Ctrl+F are the same.</summary>
internal static class SearchPill
{
    /// <summary>As wide as what is left of the line. True when the text changed.</summary>
    public static bool Draw(string id, ref string text, string hint)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var draw = ImGui.GetWindowDrawList();
        var item = ImGui.GetID(id);
        var height = ImGui.GetFrameHeight();
        var min = ImGui.GetCursorScreenPos();
        var max = min + new Vector2(Math.Max(80 * scale, ImGui.GetContentRegionAvail().X), height);
        var rounding = height / 2;
        var before = 27 * scale;
        // The text from before the edit decides both the room and the button, so they never disagree for a frame.
        var hadText = text.Length > 0;
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Paint.Mix(palette.Frame, Paint.Violet, .07f)), rounding);

        if (ImGui.GetIO().KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.F) && ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows))
            ImGui.SetKeyboardFocusHere();
        ImGui.SetCursorScreenPos(min + new Vector2(before, 0));
        ImGui.SetNextItemWidth(max.X - min.X - before - (hadText ? height : 10 * scale));
        bool changed, focused, hovered;
        using (Style.Override().Colour(ImGuiCol.FrameBg, Vector4.Zero).Colour(ImGuiCol.FrameBgHovered, Vector4.Zero).Colour(ImGuiCol.FrameBgActive, Vector4.Zero)
                   .Var(ImGuiStyleVar.FrameBorderSize, 0).Var(ImGuiStyleVar.FramePadding, new Vector2(0, ImGui.GetStyle().FramePadding.Y)))
        {
            changed = ImGui.InputTextWithHint(id, hint, ref text, 256);
            (focused, hovered) = (ImGui.IsItemActive(), ImGui.IsItemHovered());
        }

        var full = Motion.To(Motion.Id(item, 1), focused ? 1 : 0, .05f);
        var lit = Motion.To(Motion.Id(item, 2), hovered ? 1 : 0, .05f);
        var line = Math.Max(full, .45f * lit);
        draw.AddRect(min, max, ImGui.GetColorU32(new Vector4(1, 1, 1, .10f * (1 - line))), rounding, ImDrawFlags.None, 1);
        if (line > 0)
            Paint.GradientFrame(draw, min, max, Paint.Fade(Paint.Pink, line), Paint.Fade(Paint.Violet, line), rounding, 1.4f * scale);
        Paint.Icon(draw, FontAwesomeIcon.Search, new Vector2(min.X + 15 * scale, (min.Y + max.Y) / 2), Paint.Mix(palette.Muted, Paint.Pink, Math.Max(full, .4f * lit)));
        if (!hadText)
            return changed;

        ImGui.SameLine(0, 0);
        ImGui.PushID(id);
        if (ImGui.InvisibleButton("clear", new Vector2(height)))
        {
            text = string.Empty;
            changed = true;
        }
        var over = Motion.To(Motion.Id(item, 3), ImGui.IsItemHovered() ? 1 : 0, .05f);
        Paint.Icon(draw, FontAwesomeIcon.Times, (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) / 2 - new Vector2(scale, 0), Paint.Mix(palette.Muted, Paint.Pink, over));
        Ui.Tooltip("Clear the search");
        ImGui.PopID();
        return changed;
    }
}
