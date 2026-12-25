using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Game;
using Plappy.Library;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>In GPose: who takes each role of the picked animation, and the partners Plappy added.</summary>
internal sealed partial class LibraryWindow
{
    // One for each role, only in GPose.
    private CastPick[] picks = [];
    // The new partner the settings named when the picks were last looked at.
    private CastPick? standing;
    // The recent files that are gone, looked up as the list opens.
    private List<string> goneFiles = [];

    private CastPick DefaultPartner => new CastPick.New(director.Partner);

    /// <summary>
    /// Keeps a pick for each role in GPose: at first you and new partners, and a new partner in place of someone who left. The cast stays as
    /// another animation is picked: who is in the scene is who plays.
    /// </summary>
    private void CheckPicks(PairAnimation animation)
    {
        if (!inGPose())
        {
            picks = [];
            return;
        }
        // "Copied from" in the settings changed: the new partners that went by it follow.
        var partner = DefaultPartner;
        if (standing != null && standing != partner)
            for (var i = 0; i < picks.Length; i++)
                if (picks[i] == standing)
                    picks[i] = partner;
        standing = partner;
        if (picks.Length != animation.Roles.Count)
        {
            var (before, had) = (picks, picks.Any(pick => pick is CastPick.You));
            picks = [.. animation.Roles.Select((_, i) => i < before.Length ? before[i] : before.Length == 0 && i == myRole ? new CastPick.You() : DefaultPartner)];
            // With fewer roles than before, you stay in it.
            if (had && !picks.Any(pick => pick is CastPick.You))
                picks[^1] = new CastPick.You();
        }
        // The rest of the window goes by the role you have.
        if (Array.FindIndex(picks, pick => pick is CastPick.You) is >= 0 and var mine)
            myRole = mine;
        for (var i = 0; i < picks.Length; i++)
            if (picks[i] is CastPick.Actor actor && !director.Holds(actor))
                picks[i] = DefaultPartner;
    }

    /// <summary>Gives a role to someone. You and those in the scene have one role only: the one they leave gets a new partner.</summary>
    private void Take(int role, CastPick pick)
    {
        for (var i = 0; i < picks.Length; i++)
            if (i != role && pick is not CastPick.New && picks[i] == pick)
                picks[i] = DefaultPartner;
        picks[role] = pick;
        if (pick is CastPick.You)
            myRole = role;
    }

    private string PickName(CastPick pick) => pick switch
    {
        CastPick.Actor actor => director.NameOf(actor),
        CastPick.New { Source: var source } => source.Kind switch
        {
            CastKind.Target => TargetCopy(director.TargetName),
            CastKind.Preset => presets.Find(source.Preset)?.Name ?? "A preset that is gone",
            CastKind.Mcdf => Path.GetFileName(source.File),
            _ => "Copy of you",
        },
        _ => "You",
    };

    private static string TargetCopy(string? target) => target == null ? "Copy of your target" : $"Copy of your target ({target})";

    /// <summary>How far a partner is, or why they failed; null once they are there.</summary>
    private static string? State(CastActor actor) => actor.Stage switch
    {
        CastStage.Ready => null,
        CastStage.Reading => "reading the file…",
        CastStage.Failed => actor.Problem ?? "couldn't be added",
        _ => "appearing…",
    };

    private void DrawPick(int role)
    {
        if (!ImGui.BeginCombo("##who", PickName(picks[role]), ImGuiComboFlags.HeightLarge))
            return;
        if (ImGui.IsWindowAppearing())
            goneFiles = [.. config.RecentMcdf.Where(file => !File.Exists(file))];
        if (ImGui.Selectable("You", picks[role] is CastPick.You))
            Take(role, new CastPick.You());

        var scene = director.InScene();
        if (scene.Count + cast.Actors.Count > 0)
            Ui.SectionHeader("In the scene");
        foreach (var actor in cast.Actors)
        {
            var pick = new CastPick.Actor(actor.Index, actor.Address);
            using (Ui.Disabled(actor.Stage == CastStage.Failed || !director.Holds(pick)))
                if (ImGui.Selectable($"{actor.Label}{(State(actor) is { } state ? $" ({state})" : string.Empty)}##cast{actor.Id}", picks[role] == pick))
                    Take(role, pick);
        }
        foreach (var (pick, name) in scene)
            if (ImGui.Selectable($"{name}##{pick.Index}", picks[role] == pick))
                Take(role, pick);

        Ui.SectionHeader("Add a partner");
        Add("Copy of you", new CastSource(CastKind.You));
        var target = director.TargetName;
        Add(TargetCopy(target), new CastSource(CastKind.Target), target == null ? "Target someone else in GPose first." : null, target != null);
        foreach (var preset in presets.Own)
            Add(preset.Name, new CastSource(CastKind.Preset, preset.Id));
        foreach (var preset in presets.Others)
            Add($"{preset.Name} (Instant Edit)", new CastSource(CastKind.Preset, preset.Id));
        foreach (var file in config.RecentMcdf.ToList())
        {
            var gone = goneFiles.Contains(file);
            if (Add(Path.GetFileName(file), new CastSource(CastKind.Mcdf, File: file), gone ? $"{file}\nThis file is gone." : file, !gone))
                Remember(file);
        }
        if (ImGui.Selectable("MCDF file…"))
        {
            // The file is for this row, wherever its slider is by then.
            var (animation, row) = (picked, seats.RowAt(role));
            dialogs.OpenFileDialog("Pick an MCDF file", "MCDF files{.mcdf}", (ok, file) =>
            {
                if (!ok)
                    return;
                Remember(file);
                // Another animation may be picked by now, or GPose over.
                if (picked == animation && row < seats.Count && seats[row] < picks.Length)
                    Take(seats[row], new CastPick.New(new CastSource(CastKind.Mcdf, File: file)));
            });
        }
        Ui.Tooltip("A character saved to a file by a sync plugin or a posing plugin.");
        if (ImGui.Selectable("Edit presets…"))
            openSettings();
        ImGui.EndCombo();

        bool Add(string label, CastSource source, string? help = null, bool enabled = true)
        {
            var clicked = false;
            using (Ui.Disabled(!enabled))
                if (ImGui.Selectable($"{label}##{source.Kind}{source.Preset}{source.File}", picks[role] is CastPick.New { Source: var now } && now == source))
                {
                    Take(role, new CastPick.New(source));
                    clicked = true;
                }
            if (help != null)
                Ui.Tooltip(help);
            return clicked;
        }
    }

    private void Remember(string file)
    {
        config.RecentMcdf = RecentFiles.With(config.RecentMcdf, file);
        saveConfig();
    }

    /// <summary>That everyone's places are saved, and the button that saves them while it plays.</summary>
    private void DrawPlaces(PairAnimation animation)
    {
        var kept = library.Note(animation.Id) is { Places.Count: > 0 };
        // The picture job plays them too, but nobody poses there.
        var playing = director.CanSaveLineUp && director.PlayingId == animation.Id && !job.Running;
        if (kept || playing)
            ImGui.Spacing();
        if (kept)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("Places are saved");
            Ui.Tooltip("Where everyone stands when you play it in GPose.");
            ImGui.SameLine();
            if (Ui.GhostIconButton("forget-places", FontAwesomeIcon.Trash, "Forget them"))
                director.ForgetLineUp(animation.Id);
        }
        if (!playing)
            return;
        if (Chip.Draw("Save places", "Save places", false, icon: FontAwesomeIcon.Save))
            director.SaveLineUp();
        Ui.Tooltip("Keeps where everyone stands now with this animation in GPose. Move them first, with the Move button or a posing plugin.");
    }

    /// <summary>The partners Plappy added. Removing one that plays ends the animation.</summary>
    private void DrawCast()
    {
        if (cast.Actors.Count == 0)
            return;
        ImGui.Spacing();
        using var _ = Card.Open("Partners in GPose", FontAwesomeIcon.UserFriends);
        foreach (var actor in cast.Actors.ToList())
        {
            ImGui.PushID(actor.Id);
            var removed = Ui.GhostIconButton("remove", FontAwesomeIcon.Trash, "Remove them from GPose");
            ImGui.PopID();
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(actor.Label);
            if (actor.Stage == CastStage.Failed)
                Notice.Draw(Severity.Warning, State(actor)!);
            else if (State(actor) is { } state)
            {
                ImGui.SameLine();
                Ui.Muted(state);
            }
            if (actor.Note is { } missing)
                Notice.Draw(Severity.Info, missing);
            if (removed)
                cast.Remove(actor);
        }
        if (cast.Actors.Count > 1 && Chip.Draw("Remove all", "Remove all", false, icon: FontAwesomeIcon.Trash))
            cast.Clear();
    }
}
