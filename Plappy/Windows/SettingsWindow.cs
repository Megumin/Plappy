using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Game;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

internal sealed class SettingsWindow : ToolWindow
{
    private readonly Configuration config;
    private readonly Action save, rescan;
    private readonly GlamourerLink glamourer;
    private readonly SlappyLink slappy;
    private readonly HeelsLink heels;
    private readonly PresetEditor presets;
    private List<(Guid Id, string Name)> designs = [];
    private string search = string.Empty;

    public SettingsWindow(Configuration config, Action save, Action rescan, GlamourerLink glamourer, SlappyLink slappy, HeelsLink heels, PresetEditor presets)
        : base("Plappy settings###plappy-settings")
    {
        (this.config, this.save, this.rescan, this.glamourer, this.slappy, this.heels, this.presets) = (config, save, rescan, glamourer, slappy, heels, presets);
        Size = new Vector2(440, 440);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void OnOpen()
    {
        designs = glamourer.Designs();
        presets.Refresh();
    }

    protected override void DrawContent()
    {
        using var _ = Style.Override().Var(ImGuiStyleVar.FrameRounding, 6 * Theme.Current.Metrics.Scale);
        using (Card.Open("Playing", FontAwesomeIcon.Play))
            DrawPlaying();
        ImGui.Spacing();
        using (Card.Open("Finding animations", FontAwesomeIcon.Search))
            DrawFinding();
        ImGui.Spacing();
        using (Card.Open("Previews", FontAwesomeIcon.Image))
            DrawPreviews();
        ImGui.Spacing();
        using (Card.Open("Partner in GPose", FontAwesomeIcon.Camera))
            DrawPartner();
        ImGui.Spacing();
        presets.Draw();
    }

    private void DrawPlaying()
    {
        Check("Use your real emotes and poses", config.RealEmotes, on => config.RealEmotes = on,
            "Your character does the emote or pose for real when you have it, so everyone around sees it. Off, it only plays for people with Plappy.");
        Check("Repeat emotes that play once", config.Repeat, on => config.Repeat = on,
            "An animation on an emote that doesn't loop ends with it. On, it starts over until somebody stops it. Whoever starts an animation decides for everyone. In GPose it always starts over.");
        Check("Line up with Simple Heels", config.LineUp, on => config.LineUp = on,
            "When you join someone, your Simple Heels temporary offset moves you onto their spot, and your sync plugin shows it to everyone. Off, only those taking part see you there.");
        if (config.LineUp && !heels.Ready)
            Ui.Hint("Simple Heels isn't running.");
        Check("Pick the DPS automatically", config.AutoDps, on => config.AutoDps = on,
            "Plappy sees in an animation who gives, who receives and where, and has Slappy & Grabby start that DPS with it. Slappy asks your partner by its own DPS permission. Off, only what you set with Edit roles starts.");
        Check("Mute the animation's sounds", config.MuteSounds, on => config.MuteSounds = on,
            "Animations play without the sounds their mods bring, so you only hear Slappy & Grabby's. Sounds inside a visual effect may still play. The silence stays on your PC: sync plugins don't send it, so nobody else is muted by it, though people who see you through one may miss the mod's sounds on your character while this is on. Switching it during an animation takes a moment to apply.");
        Ui.HintWrapped(slappy.Ready
            ? "Who may play animations with you is set in Slappy & Grabby: Animation sync, for everyone and for each pair."
            : $"Playing with others needs Slappy & Grabby {SlappyLink.Needs} or newer. Its permissions decide who may ask you.");
    }

    private void DrawFinding()
    {
        var folders = config.PartnerFolders;
        if (Ui.LabeledInput("Partner folders", "##partner-folders", ref folders, 200, "Go by the mods' names",
                "Mods in these folders of Penumbra's mod list are partner animations, whatever they are called. # is the number of people: #P is 2P, 3P and so on, and 1P is for one. Commas go between several. Mods anywhere else go by their names."))
            config.PartnerFolders = folders;
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            save();
            rescan();
        }
    }

    private void DrawPreviews()
    {
        Check("Always move the wireframes", config.MoveWires, on => config.MoveWires = on, "Off, a wireframe moves while the mouse is on it.");
        var at = config.PictureAt * 100;
        Ui.Label("Picture taken at", "How far into the animation a GPose picture is taken.");
        if (Ui.Slider("##picture-at", ref at, 0, 100, "0 '%'"))
            config.PictureAt = at / 100;
        SaveAfterEdit();
        var wait = config.PictureWait;
        Ui.Label("Settle time", "Seconds hair and clothes get to settle before a picture.");
        if (Ui.Slider("##picture-wait", ref wait, .2f, 5, "0.0 s"))
            config.PictureWait = wait;
        SaveAfterEdit();
    }

    private void DrawPartner()
    {
        var source = (int)config.Partner;
        if (Ui.LabeledCombo("Copied from", "##partner", ref source, ["You", "Your target"], "Whose body and mods the added partner has. Only adult player characters."))
        {
            config.Partner = (PartnerSource)source;
            save();
        }
        Ui.Label("Design", "A Glamourer design the added partner wears over that.");
        ImGui.SetNextItemWidth(-1);
        var design = designs.Find(each => each.Id == config.Design).Name;
        if (ImGui.BeginCombo("##design", config.Design == Guid.Empty ? "None" : design ?? "A design that is gone"))
        {
            Ui.SearchBox("##design-search", ref search, "Search designs");
            if (ImGui.Selectable("None", config.Design == Guid.Empty))
                SetDesign(Guid.Empty);
            foreach (var each in designs)
                if (each.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) && ImGui.Selectable($"{each.Name}##{each.Id}", each.Id == config.Design))
                    SetDesign(each.Id);
            ImGui.EndCombo();
        }
    }

    private void SetDesign(Guid design)
    {
        config.Design = design;
        save();
    }

    private void Check(string label, bool value, Action<bool> set, string help)
    {
        if (Ui.Checkbox(label, ref value))
        {
            set(value);
            save();
        }
        Ui.Tooltip(help);
    }

    private void SaveAfterEdit()
    {
        if (ImGui.IsItemDeactivatedAfterEdit())
            save();
    }

    public override void OnClose() => save();
}
