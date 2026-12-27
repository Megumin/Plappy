using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Sync;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>The playlist in the panel and in the dock's popup: what is next, the entries, and what can be done with them.</summary>
internal sealed class QueueSection
{
    // Rows that are to be seen before the list scrolls, and the space between them at 100 %.
    private const int Most = 4;
    private const float Between = 3;

    // Beside the title of each entry whose it is or why it isn't next, and what its tooltip says: made anew as the entries change.
    private readonly record struct Words(string Tag, string Tip);
    private readonly List<Words> words = [];
    private IReadOnlyList<QueueItem>? wordsFor;
    private string name = string.Empty;

    /// <summary>
    /// With <paramref name="add"/>, a button goes to the library for more; there, it isn't needed. <paramref name="next"/>: whether to say what is
    /// next, where nothing above does.
    /// </summary>
    public void Draw(QueueState state, ref PlayingActions did, bool add, bool next)
    {
        var wide = ImGui.GetContentRegionAvail().X;
        if (next)
        {
            var cut = DrawNext(state, ImGui.GetCursorScreenPos(), wide);
            ImGui.Dummy(new Vector2(wide, ImGui.GetTextLineHeight()));
            if (cut)
                Ui.Tooltip(state.Head!.Waiting ?? state.Head.Title);
        }
        if (state.Items.Count > 0)
            DrawRows(state, ref did.Queue);
        for (var i = 0; i < state.More.Count; i++)
            Ui.Muted(state.More[i]);
        DrawButtons(state, ref did, add, wide);
    }

    /// <summary>One line with what is next and when, at a place and with no item of its own. Whether the title or the reason was cut.</summary>
    public static bool DrawNext(QueueState state, Vector2 at, float width)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var draw = ImGui.GetWindowDrawList();
        if (state.Head is not { } head)
        {
            Paint.CutText(draw, at, width, state.Items.Count == 0 ? "Nothing queued." : state.Paused ? "The playlist is paused." : state.Items.Count > state.Mine ? "Waiting for the others."
                : state.InGPose ? "The rest plays outside GPose." : "The rest plays in GPose.", palette.Muted, palette.Muted);
            return false;
        }
        // Its title is in the panel's header then.
        if (state.Starting && head.Waiting == null)
        {
            Paint.CutText(draw, at, width, "Getting it ready.", palette.Muted, palette.Muted);
            return false;
        }
        var before = head.Waiting != null ? "Waiting: " : "Next: ";
        var (link, time) = head.Waiting != null || state.SwitchIn is not { } left ? (string.Empty, string.Empty) : state.AtLoop ? (" at the loop", string.Empty) : (" in ", Digits.Time(left));
        var (heart, first, middle, last) = (state.AtLoop && head.Waiting == null ? 16 * scale : 0, ImGui.CalcTextSize(before).X, ImGui.CalcTextSize(link).X, ImGui.CalcTextSize(time).X);
        Text(before, palette.Muted, first);
        var text = head.Waiting ?? head.Title;
        var room = Math.Max(1, width - first - middle - last - heart);
        var cut = Paint.CutText(draw, at, room, text, palette.Text, palette.Text);
        at.X += Math.Min(room, ImGui.CalcTextSize(text).X);
        Text(link, palette.Muted, middle);
        Text(time, Paint.Mix(Paint.Pink, Vector4.One, .25f), last);
        if (heart > 0)
        {
            var beat = Motion.Beat(ImGui.GetID("##at-loop"), 1.6f);
            Hearts.Draw(draw, at + new Vector2(9 * scale, ImGui.GetTextLineHeight() / 2 + scale), (10 + 3 * beat) * scale, Paint.Pink);
        }
        return cut;

        void Text(string part, Vector4 colour, float wide)
        {
            if (part.Length == 0)
                return;
            draw.AddText(at, ImGui.GetColorU32(colour), part);
            at.X += wide;
        }
    }

    private void DrawRows(QueueState state, ref QueueActions did)
    {
        var items = state.Items;
        if (!ReferenceEquals(wordsFor, items))
        {
            wordsFor = items;
            words.Clear();
            for (var i = 0; i < items.Count; i++)
                words.Add(Describe(items[i], state.InGPose));
        }
        var between = MathF.Round(Between * Theme.Current.Metrics.Scale);
        var line = ImGui.GetFrameHeight();
        using var _ = Style.Override().Var(ImGuiStyleVar.ItemSpacing, ImGui.GetStyle().ItemSpacing with { Y = between });
        if (ImGui.BeginChild("##rows", new Vector2(0, Math.Min(items.Count, Most) * (line + between) - between), false, ImGuiWindowFlags.NoBackground))
            for (int i = 0, mine = 0; i < items.Count; i++)
            {
                if (items[i].Mine)
                    mine++;
                var size = new Vector2(Math.Max(1, ImGui.GetContentRegionAvail().X), line);
                if (!ImGui.IsRectVisible(size))
                {
                    ImGui.Dummy(size);
                    continue;
                }
                ImGui.PushID(items[i].Id);
                DrawRow(state, items[i], i, mine, size, ref did);
                ImGui.PopID();
            }
        ImGui.EndChild();
    }

    /// <summary>One entry. <paramref name="mine"/>: the how manieth of the user's it is, from 1.</summary>
    private void DrawRow(QueueState state, QueueItem item, int index, int mine, Vector2 size, ref QueueActions did)
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var draw = ImGui.GetWindowDrawList();
        var min = ImGui.GetCursorScreenPos();
        var max = min + size;
        var middle = (min.Y + max.Y) / 2;
        var over = ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem) && ImGui.IsMouseHoveringRect(min, max);
        var lit = Motion.To(ImGui.GetID("##lit"), over ? 1 : 0, .05f);
        var next = item.Id == state.Head?.Id;
        var alpha = !item.Here ? .45f : item.Away ? .65f : 1;
        var rounding = size.Y / 2;
        if (next)
            Paint.GradientRect(draw, min, max, Paint.Fade(Paint.Pink, .30f + .08f * lit), Paint.Fade(Paint.Violet, .20f + .08f * lit), rounding);
        else
            draw.AddRectFilled(min, max, ImGui.GetColorU32(Paint.Fade(Paint.Mix(palette.Control, Paint.Pink, .06f + .12f * lit), .75f * alpha)), rounding);
        if (next)
            draw.AddRect(min, max, ImGui.GetColorU32(Paint.Fade(Paint.Pink, .45f)), rounding, ImDrawFlags.None, 1);

        // Its place, or a heart for the one that is next.
        var mark = new Vector2(min.X + 13 * scale, middle);
        if (next)
            Hearts.Draw(draw, mark + new Vector2(0, .5f * scale), 12 * scale, Paint.Pink);
        else if (Digits.Number(index + 1) is var place)
            draw.AddText(new Vector2(MathF.Round(mark.X - ImGui.CalcTextSize(place).X / 2), MathF.Round(middle - ImGui.GetTextLineHeight() / 2)), ImGui.GetColorU32(Paint.Fade(palette.Hint, alpha)), place);

        var wait = WaitField.Width;
        var right = max.X - wait;
        if (item.Mine)
        {
            ImGui.SetCursorScreenPos(new Vector2(right, min.Y));
            if (WaitField.Draw("##timer", item.Wait, wait) is { } seconds)
                did.Wait = (item.Id, seconds);
        }
        else
        {
            var text = Digits.Time(item.Wait);
            draw.AddText(new Vector2(MathF.Round(right + (wait - ImGui.CalcTextSize(text).X) / 2), MathF.Round(middle - ImGui.GetTextLineHeight() / 2)), ImGui.GetColorU32(Paint.Fade(palette.Muted, alpha)), text);
        }
        right -= 5 * scale;
        var shown = Motion.To(ImGui.GetID("##tools"), over && item.Mine ? 1 : 0, .04f);
        if (item.Mine && (over || shown > .02f))
        {
            var button = new Vector2(MathF.Round(19 * scale), size.Y);
            right -= 3 * button.X;
            ImGui.SetCursorScreenPos(new Vector2(right, min.Y));
            using var _ = Style.Override().Var(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * Math.Max(.01f, shown));
            if (Small("##up", FontAwesomeIcon.ChevronUp, button, mine > 1, "Earlier"))
                did.Move = (item.Id, -1);
            ImGui.SameLine(0, 0);
            if (Small("##down", FontAwesomeIcon.ChevronDown, button, mine < state.Mine, "Later"))
                did.Move = (item.Id, 1);
            ImGui.SameLine(0, 0);
            if (Small("##remove", FontAwesomeIcon.Times, button, true, "Take it out"))
                did.Remove = item.Id;
        }
        var (tag, tip) = words[index];
        var left = min.X + 25 * scale;
        // The buttons take its place.
        if (tag.Length > 0 && (!item.Mine || !over && shown <= .02f))
        {
            var room = Math.Min(ImGui.CalcTextSize(tag).X + 14 * scale, .5f * (right - left));
            right -= room;
            var colour = item.Mine ? palette.Warning : Paint.Violet;
            draw.AddRectFilled(new Vector2(right, min.Y + 3 * scale), new Vector2(right + room, max.Y - 3 * scale), ImGui.GetColorU32(Paint.Fade(colour, .22f * alpha)), rounding);
            var ink = Paint.Fade(Paint.Mix(palette.Text, colour, .35f), alpha);
            Paint.CutText(draw, new Vector2(MathF.Round(right + 7 * scale), MathF.Round(middle - ImGui.GetTextLineHeight() / 2)), Math.Max(1, room - 13 * scale), tag, ink, ink);
            right -= 5 * scale;
        }
        var wide = Math.Max(1, right - left);
        ImGui.SetCursorScreenPos(new Vector2(left, min.Y));
        ImGui.Dummy(new Vector2(wide, size.Y));
        var title = Paint.Fade(palette.Text, alpha);
        if (Paint.CutText(draw, new Vector2(left, MathF.Round(middle - ImGui.GetTextLineHeight() / 2)), wide, item.Title, title, title) || tag.Length > 0)
            Ui.Tooltip(tip);
        // The row as one item, for the line after it.
        ImGui.SetCursorScreenPos(min);
        ImGui.Dummy(size);
    }

    private static bool Small(string id, FontAwesomeIcon icon, Vector2 size, bool enabled, string tip)
    {
        var palette = Theme.Current.Palette;
        bool clicked;
        using (Ui.Disabled(!enabled))
            clicked = ImGui.InvisibleButton(id, size);
        var lit = Motion.To(Motion.Id(ImGuiP.GetItemID(), 1), enabled && ImGui.IsItemHovered() ? 1 : 0, .04f);
        Paint.Icon(ImGui.GetWindowDrawList(), icon, (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) / 2, enabled ? Paint.Mix(palette.Muted, Paint.Pink, lit) : Paint.Fade(palette.Disabled, .6f));
        Ui.Tooltip(tip);
        return clicked;
    }

    private static Words Describe(QueueItem item, bool posed)
    {
        var words = Plain(item, posed);
        return item.Without.Length == 0 ? words : words with { Tip = $"{words.Tip}\nIt plays without {item.Without}. What plays now still ends for everyone." };
    }

    private static Words Plain(QueueItem item, bool posed) => item switch
    {
        { Here: false } => new(posed ? "outside GPose" : "in GPose", $"{item.Title}\n{(posed ? "It plays outside GPose, and is passed over until then." : "It plays in GPose, and is passed over until then.")}"),
        { Away: true, Mine: true } => new("paused", $"{item.Title}\nPaused. Skip tries it again."),
        { Away: true } => new($"waiting for {item.OwnerName}", $"{item.Title}\n{item.OwnerName} can't start it just now, so the others go first."),
        { Waiting: { } why } => new("waiting", $"{item.Title}\nWaiting: {why}"),
        { Mine: false } => new(item.Without.Length > 0 ? $"without {item.Without}" : item.OwnerName, $"{item.Title}\nAdded by {item.OwnerName}"),
        _ => new(item.Without.Length > 0 ? $"without {item.Without}" : string.Empty, item.Title),
    };

    private void DrawButtons(QueueState state, ref PlayingActions did, bool add, float wide)
    {
        var count = add ? 4 : 3;
        var gap = 4 * Theme.Current.Metrics.Scale;
        var size = new Vector2(MathF.Floor((wide - gap * (count - 1)) / count), 0);
        if (add)
        {
            if (Chip.Draw("##add", "Add", false, size: size, icon: FontAwesomeIcon.Plus))
                did.Library = true;
            Ui.Tooltip("To the library, to add more. The animation goes on.");
            ImGui.SameLine(0, gap);
        }
        if (Chip.Draw("##skip", "Skip", false, state.Playing && (state.Paused || state.Head is { Mine: true }), size, icon: FontAwesomeIcon.StepForward))
            did.Queue.Skip = true;
        Ui.Tooltip(state.Paused ? "Tries yours again at the next loop." : state.Head is { Mine: false } ? "Only who added the next one can skip to it." : "On to the next one, as the animation loops.");
        ImGui.SameLine(0, gap);
        if (Chip.Draw("##save", "Save", false, state.Mine > 0, size, icon: FontAwesomeIcon.Save))
        {
            (name, did.Queue.Take) = (string.Empty, true);
            ImGui.OpenPopup("##save-as");
        }
        Ui.Tooltip("Keeps your entries as a playlist, to queue again from the library.");
        ImGui.SameLine(0, gap);
        if (Chip.Draw("##clear", "Clear", false, state.Mine > 0, size, icon: FontAwesomeIcon.Trash))
            did.Queue.Clear = true;
        Ui.Tooltip("Takes out all of yours.");
        if (!ImGui.BeginPopup("##save-as"))
            return;
        if (ImGui.IsWindowAppearing())
            ImGui.SetKeyboardFocusHere();
        if (DrawSave(ref name, state.NameProblem(name), 220 * Theme.Current.Metrics.Scale))
        {
            did.Queue.Save = name;
            ImGui.CloseCurrentPopup();
        }
        ImGui.EndPopup();
    }

    /// <summary>The field for a new playlist's name with the button beside it, and below why the name won't do. True to save it.</summary>
    public static bool DrawSave(ref string name, string? problem, float wide)
    {
        var button = Chip.Width("Save");
        var gap = 4 * Theme.Current.Metrics.Scale;
        ImGui.SetNextItemWidth(wide - button - gap);
        bool entered;
        using (Style.Override().Var(ImGuiStyleVar.FrameRounding, 6 * Theme.Current.Metrics.Scale))
            entered = ImGui.InputTextWithHint("##name", "Name of the playlist", ref name, 60, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine(0, gap);
        var able = problem == null;
        var saved = Chip.Draw("##keep", "Save", able, able, new Vector2(button, 0)) || entered && able;
        // Nothing typed yet is no mistake.
        if (name.Length > 0 && problem != null)
            using (Style.Override().Colour(ImGuiCol.Text, Theme.Current.Palette.Warning))
                ImGui.TextUnformatted(problem);
        return saved;
    }
}
