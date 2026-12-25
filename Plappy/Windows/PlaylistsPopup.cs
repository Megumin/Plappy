using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Library;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>What the user did with the saved playlists in one frame.</summary>
internal struct PlaylistActions
{
    /// <summary>One whose entries go into the playlist, after what is there.</summary>
    public Playlist? Queue;

    public (Guid Id, string Name)? Rename;
    public Guid? Delete;

    /// <summary>The name under which what is in the playlist is saved.</summary>
    public string? Save;
}

/// <summary>The saved playlists: to queue one, to rename or delete it, and to save what is queued. The caller opens the popup.</summary>
internal sealed class PlaylistsPopup
{
    // Rows that are to be seen before the list scrolls, and the width at 100 %.
    private const int Most = 8;
    private const float Wide = 330;

    private Guid renaming, asked;
    private string renamed = string.Empty, name = string.Empty;

    /// <summary><paramref name="mine"/>: how many entries there are to save. <paramref name="problem"/> is about the file they are kept in.</summary>
    public void Draw(string id, IReadOnlyList<Playlist> lists, int mine, string? problem, Func<string, Guid, string?> nameProblem, ref PlaylistActions did)
    {
        var scale = Theme.Current.Metrics.Scale;
        ImGui.SetNextWindowSizeConstraints(new Vector2(Wide * scale, 0), new Vector2(Wide * scale, float.MaxValue));
        if (!ImGui.BeginPopup(id))
            return;
        if (ImGui.IsWindowAppearing())
            (renaming, asked, name) = (default, default, string.Empty);
        Heading.Draw("Playlists");
        if (lists.Count == 0)
            Ui.Muted("None saved yet.");
        else
            DrawLists(lists, nameProblem, ref did);
        Heading.Rule();
        Ui.Muted(mine > 0 ? "Save the current list as" : "Queue something to save it as a playlist.");
        if (mine > 0 && QueueSection.DrawSave(ref name, nameProblem(name, default), ImGui.GetContentRegionAvail().X))
        {
            did.Save = name;
            name = string.Empty;
        }
        if (problem != null)
            Notice.Draw(Severity.Warning, problem);
        ImGui.EndPopup();
    }

    private void DrawLists(IReadOnlyList<Playlist> lists, Func<string, Guid, string?> nameProblem, ref PlaylistActions did)
    {
        var line = ImGui.GetFrameHeight();
        var between = MathF.Round(3 * Theme.Current.Metrics.Scale);
        var wrong = renaming != default ? nameProblem(renamed, renaming) : null;
        using (Style.Override().Var(ImGuiStyleVar.ItemSpacing, ImGui.GetStyle().ItemSpacing with { Y = between }))
        {
            if (ImGui.BeginChild("##lists", new Vector2(0, Math.Min(lists.Count, Most) * (line + between) - between), false, ImGuiWindowFlags.NoBackground))
                for (var i = 0; i < lists.Count; i++)
                {
                    ImGui.PushID(i);
                    if (lists[i].Id == renaming)
                        DrawRename(wrong, ref did);
                    else
                        DrawList(lists[i], line, ref did);
                    ImGui.PopID();
                }
            ImGui.EndChild();
        }
        if (wrong != null)
            using (Style.Override().Colour(ImGuiCol.Text, Theme.Current.Palette.Warning))
                ImGui.TextUnformatted(wrong);
    }

    private void DrawRename(string? wrong, ref PlaylistActions did)
    {
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        using var _ = Style.Override().Var(ImGuiStyleVar.FrameRounding, 6 * Theme.Current.Metrics.Scale);
        if (ImGui.InputText("##rename", ref renamed, 60, ImGuiInputTextFlags.EnterReturnsTrue))
        {
            if (wrong == null)
                (did.Rename, renaming) = ((renaming, renamed), default);
        }
        else if (ImGui.IsItemDeactivated())
            renaming = default;
    }

    private void DrawList(Playlist list, float line, ref PlaylistActions did)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var draw = ImGui.GetWindowDrawList();
        var min = ImGui.GetCursorScreenPos();
        var max = min + new Vector2(ImGui.GetContentRegionAvail().X, line);
        var text = MathF.Round((min.Y + max.Y - ImGui.GetTextLineHeight()) / 2);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Paint.Fade(Paint.Mix(palette.Control, Paint.Pink, .08f), .75f)), line / 2);
        var (gap, button) = (3 * scale, new Vector2(MathF.Round(26 * scale), line));
        var right = max.X;
        if (asked == list.Id)
        {
            var (delete, keep) = (Chip.Width("Delete"), Chip.Width("Keep"));
            ImGui.SetCursorScreenPos(new Vector2(right - keep, min.Y));
            if (Chip.Draw("##keep-it", "Keep", false))
                asked = default;
            right -= keep + gap + delete;
            ImGui.SetCursorScreenPos(new Vector2(right, min.Y));
            if (Chip.Draw("##delete-it", "Delete", true, from: Paint.Rose, to: Paint.DeepRose))
                (did.Delete, asked) = (list.Id, default);
        }
        else
        {
            ImGui.SetCursorScreenPos(new Vector2(right - button.X, min.Y));
            if (Chip.Draw("##delete", string.Empty, false, size: button, icon: FontAwesomeIcon.Trash))
                asked = list.Id;
            Ui.Tooltip("Delete it");
            right -= 2 * button.X + gap;
            ImGui.SetCursorScreenPos(new Vector2(right, min.Y));
            if (Chip.Draw("##edit", string.Empty, false, size: button, icon: FontAwesomeIcon.Pen))
                (renaming, renamed, asked) = (list.Id, list.Name, default);
            Ui.Tooltip("Rename it");
            var queue = Chip.Width("Queue it");
            right -= gap + queue;
            ImGui.SetCursorScreenPos(new Vector2(right, min.Y));
            if (Chip.Draw("##queue", "Queue it", false, list.Entries.Count > 0))
                did.Queue = list;
            Ui.Tooltip("Adds its animations after what is queued, for you and those picked in the library now.");
        }
        var count = Digits.Number(list.Entries.Count);
        right -= ImGui.CalcTextSize(count).X + 8 * scale;
        draw.AddText(new Vector2(MathF.Round(right), text), ImGui.GetColorU32(palette.Muted), count);
        var left = min.X + 12 * scale;
        var wide = Math.Max(1, right - 6 * scale - left);
        ImGui.SetCursorScreenPos(new Vector2(left, min.Y));
        ImGui.Dummy(new Vector2(wide, line));
        if (Paint.CutText(draw, new Vector2(left, text), wide, list.Name, palette.Text, palette.Text))
            Ui.Tooltip(list.Name);
        // The row as one item, for the line after it.
        ImGui.SetCursorScreenPos(min);
        ImGui.Dummy(max - min);
    }
}
