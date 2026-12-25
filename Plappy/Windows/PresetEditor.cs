using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Game;
using Plappy.Library;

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
        Ui.SectionHeader("Partner presets");
        if (presets.Store.Problem is { } broken)
            Ui.Banner("preset-problem", Severity.Warning, broken);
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
        else if (editing == null && Ui.IconTextButton(FontAwesomeIcon.Plus, "Add a preset", "A partner to add in GPose, with a name and a look of their own."))
            Edit(new PartnerPreset(Guid.NewGuid(), string.Empty, null, null, null));
        Ui.HintWrapped("While a partner is in GPose, their preset's collection is assigned to their name in Penumbra. It is taken back when they go.");

        var others = presets.Others;
        if (others.Count == 0)
            return;
        ImGui.Spacing();
        Ui.SectionHeader("Presets from Instant Edit");
        foreach (var preset in others)
        {
            var problem = PartnerPreset.Problem(preset.Name, presets.Own, preset.Id, yourName());
            if (Ui.IconTextButton(FontAwesomeIcon.Copy, $"Copy to Plappy##{preset.Id}", problem ?? "Yours to change here, without changing it in Instant Edit.", enabled: problem == null))
                presets.Store.Keep(preset);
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
        ImGui.Separator();
        var name = preset.Name;
        Ui.LabeledInput("Name", "##name", ref name, 40, "First Last", "The partner's name in GPose. Penumbra and Glamourer tell them apart by it.");
        var problem = PartnerPreset.Problem(name, presets.Own, preset.Id, yourName());
        if (problem != null)
            Ui.HintWrapped(problem);
        editing = preset = preset with
        {
            Name = name,
            Collection = Pick("Collection", "The Penumbra collection whose mods they wear.", "As Penumbra assigns", preset.Collection, collections),
            Design = Pick("Design", "The Glamourer design they wear.", "None", preset.Design, designs),
            Profile = Pick("Profile", "The Customize+ profile with their body sizes.", "None", preset.Profile, profiles),
        };
        if (Ui.PrimaryButton("Save", FontAwesomeIcon.Check, problem == null))
        {
            presets.Store.Keep(preset);
            cast.RemoveMade(preset.Id);
            editing = null;
        }
        ImGui.SameLine();
        if (ImGui.Button("Cancel"))
            editing = null;
        ImGui.Separator();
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
