using System.Numerics;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>The settings page for healing and helping others in action combat.</summary>
internal sealed class AlliesTab(Configuration config, KeyRows keyRows, AssistPanel panel) : SettingsTab(config)
{
    private static readonly AllyInfo Example = new("Your ally", 24, 0.7f, false);

    internal override void Draw()
    {
        Ui.Columns(
            () =>
            {
                DrawSupport();
                Ui.Gap(20);
                DrawPartyWheel();
            },
            () =>
            {
                DrawCycle();
                Ui.Gap(20);
                DrawPanel();
            });
        Ui.Gap();
    }

    private void DrawSupport()
    {
        Ui.Heading("Support mode");
        Ui.Note("While it is on, friendly skills go to the ally you locked, then your target, then the ally at the crosshair. Attacks still go to enemies.");
        keyRows.Draw(CombatKey.Support);
        keyRows.Draw(CombatKey.SelfCast);
        Toggle("Ally at the crosshair comes first", Config.CrosshairAllyFirst, v => Config.CrosshairAllyFirst = v, "Before the ally you targeted");
        Toggle("Lock the ally you heal", Config.AutoLockAlly, v => Config.AutoLockAlly = v, "Until you press the lock key or leave the mode",
            "In support mode the lock keys work on allies.");
        Pick("Replace this hotbar", Config.SupportReplaces, Bars("None"), v => Config.SupportReplaces = v);
        Pick("With this one", Config.SupportBar, Bars("None"), v => Config.SupportBar = v);
        Ui.Gap(4);
        Ui.Note("The keys and the place stay the same, only the skills change. The second hotbar can be hidden.");
    }

    private void DrawPartyWheel()
    {
        Ui.Heading("Party wheel");
        Ui.Note(Config.PartyWheelSkills.Count == 0
            ? "Hold a skill's key to choose who gets it from a wheel of your party. Tick the skills for it on the Skills page."
            : $"Skills that use it: {Config.PartyWheelSkills.Count}. Hold the key, point at someone and let go. The middle is you, and a tap goes to your targeted ally.");
    }

    private void DrawCycle()
    {
        Ui.Heading("Going through allies");
        keyRows.Draw(CombatKey.NextAlly);
        keyRows.Draw(CombatKey.PreviousAlly);
        Toggle("Include yourself", Config.CycleSelf, v => Config.CycleSelf = v);
        Toggle("Include your chocobo and pet", Config.CyclePets, v => Config.CyclePets = v, "Also on the party wheel");
        Toggle("Go back to your ally after an attack", Config.KeepAlly, v => Config.KeepAlly = v, "For healers",
            "Your target stays on the ally while attacks go to the enemy at the crosshair.");
    }

    private void DrawPanel()
    {
        Ui.Heading("Ally panel");
        Toggle("Show your ally at the crosshair", Config.ShowAllyPanel, v => Config.ShowAllyPanel = v, "Name, job and health");
        Pick("Side of the crosshair", Config.AllyPanelSide, CrosshairTab.Sides, v => Config.AllyPanelSide = v);
        Ui.Gap(8);
        if (!Config.ShowAllyPanel || PreviewPanel(110) is not { } area) return;

        // Only the panel itself is shown, because the place next to the crosshair would not fit.
        var middle = (area.Min + area.Max) / 2;
        var width = ((85 * Config.PanelScale) + Config.PanelDistance) * ImGuiHelpers.GlobalScale;
        area.DrawList.PushClipRect(area.Min, area.Max, true);
        panel.DrawAlly(area.DrawList, middle + new Vector2(width, 0), PanelSide.Left, Example);
        area.DrawList.PopClipRect();
    }
}
