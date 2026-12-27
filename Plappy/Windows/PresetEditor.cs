using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Game;
using Plappy.Library;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>The part of the settings with the partner presets: the user's own to change, and Instant Edit's to copy.</summary>
internal sealed class PresetEditor(PresetBook presets, Cast cast, PenumbraLink penumbra, GlamourerLink glamourer, SizesLink sizes, Func<string?> yourName)
{
    private List<(Guid Id, string Name)> collections = [], designs = [], profiles = [];
    // The one being changed, which may be new.
    private PartnerPreset? editing;
    private string search = string.Empty;

    /// <summary>Asks the other plugins again what there is to pick from.</summary>
    public void Refresh() => (collections, designs, profiles) = (penumbra.Collections(), glamourer.Designs(), sizes.Profiles());

    public void Draw()
    {
        using (Card.Open("Partner presets", FontAwesomeIcon.UserFriends))
            DrawOwn();
        var others = presets.Others;
        if (others.Count == 0)
            return;
        ImGui.Spacing();
        using (Card.Open("Presets from Instant Edit", FontAwesomeIcon.Copy))
            DrawOthers(others);
    }

    private void DrawOwn()
    {
        if (presets.Store.Problem is { } broken)
            Notice.Draw(Severity.Warning, broken);
        foreach (var preset in presets.Own.ToList())
        {
            if (editing?.Id == preset.Id)
            {
                DrawEditor(editing);
                continue;
            }
            ImGui.PushID(preset.Id.ToString());
            if (Ui.GhostIconButton("edit", FontAwesomeIcon.Pen, "Edit"))
                Edit(preset);
            ImGui.SameLine();
            if (Ui.GhostIconButton("delete", FontAwesomeIcon.Trash, "Hold Ctrl and click to delete", ImGui.GetIO().KeyCtrl))
            {
                presets.Store.Remove(preset.Id);
                cast.RemoveMade(preset.Id);
            }
            ImGui.PopID();
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(preset.Name);
        }
        if (editing is { } added && presets.Own.All(preset => preset.Id != added.Id))
            DrawEditor(added);
        else if (editing == null)
        {
            if (Chip.Draw("Add a preset", "Add a preset", false, icon: FontAwesomeIcon.Plus))
                Edit(new PartnerPreset(Guid.NewGuid(), string.Empty, null, null, null));
            Ui.Tooltip("A partner to add, in GPose or outside it, with a name and a look of their own.");
        }
        Ui.HintWrapped("While a partner is there, their preset's collection is assigned to their name in Penumbra. It is taken back when they go.");
    }

    private void DrawOthers(IReadOnlyList<PartnerPreset> others)
    {
        foreach (var preset in others)
        {
            var problem = PartnerPreset.Problem(preset.Name, presets.Own, preset.Id, yourName());
            if (Chip.Draw($"Copy to Plappy##{preset.Id}", "Copy to Plappy", false, problem == null, icon: FontAwesomeIcon.Copy))
                presets.Store.Keep(preset);
            Ui.Tooltip(problem ?? "Yours to change here, without changing it in Instant Edit.");
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(preset.Name);
        }
    }

    private void Edit(PartnerPreset preset)
    {
        editing = preset;
        Refresh();
    }

    private void DrawEditor(PartnerPreset preset)
    {
        ImGui.PushID("preset-editor");
        Heading.Rule();
        var name = preset.Name;
        Ui.LabeledInput("Name", "##name", ref name, 40, "First Last", "The partner's name in the game. Penumbra and Glamourer tell them apart by it.");
        var problem = PartnerPreset.Problem(name, presets.Own, preset.Id, yourName());
        if (problem != null)
            Notice.Draw(Severity.Warning, problem);
        editing = preset = preset with
        {
            Name = name,
            Collection = Pick("Collection", "The Penumbra collection whose mods they wear.", "As Penumbra assigns", preset.Collection, collections),
            Design = Pick("Design", "The Glamourer design they wear.", "None", preset.Design, designs),
            Profile = Pick("Profile", "The Customize+ profile with their body sizes.", "None", preset.Profile, profiles),
        };
        if (Chip.Draw("Save", "Save", true, problem == null, icon: FontAwesomeIcon.Check))
        {
            presets.Store.Keep(preset);
            cast.RemoveMade(preset.Id);
            editing = null;
        }
        ImGui.SameLine();
        if (Chip.Draw("Cancel", "Cancel", false))
            editing = null;
        Heading.Rule();
        ImGui.PopID();
    }

    private PartnerLink? Pick(string label, string help, string none, PartnerLink? now, List<(Guid Id, string Name)> all)
    {
        Ui.Label(label, help);
        // With nothing to pick from, the other plugin may just not be running.
        var shown = now == null ? none : all.Find(each => each.Id == now.Id).Name ?? (all.Count == 0 ? now.Name : $"{now.Name} (gone)");
        if (!ImGui.BeginCombo($"##{label}", shown, ImGuiComboFlags.HeightLarge))
            return now;
        if (ImGui.IsWindowAppearing())
            search = string.Empty;
        Ui.SearchBox("##search", ref search, "Search");
        if (ImGui.Selectable(none, now == null))
            now = null;
        foreach (var each in all)
            if (each.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) && ImGui.Selectable($"{each.Name}##{each.Id}", each.Id == now?.Id))
                now = new PartnerLink(each.Id, each.Name);
        ImGui.EndCombo();
        return now;
    }
}
