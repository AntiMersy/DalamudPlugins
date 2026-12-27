using Dalamud.Bindings.ImGui;

namespace CrossKeys;

/// <summary>The settings page for the player's own hotbars.</summary>
internal sealed class BarsTab(Configuration config, BarOverlay overlay)
{
    private int selected;

    internal void Draw() => Ui.Columns(DrawList, DrawSelected, 0.32f);

    private void DrawList()
    {
        if (Ui.MainButton("New hotbar"))
        {
            selected = config.AddBar().Id;
            overlay.Editing = true;
        }

        Ui.Gap(4);
        if (config.GetBar(selected) == null) selected = config.Bars.Count > 0 ? config.Bars[0].Id : 0;
        foreach (var bar in config.Bars)
        {
            ImGui.PushID(bar.Id);
            if (Ui.ListItem(bar.Name, bar.Id == selected, !bar.Enabled)) selected = bar.Id;
            ImGui.PopID();
        }

        Ui.Gap(4);
        var editing = overlay.Editing;
        if (Ui.Toggle("Edit mode", ref editing, "Move hotbars and change slots", "Turn it off to use the hotbars.")) overlay.Editing = editing;

        var seconds = config.ShowGlobalCooldownSeconds;
        if (Ui.Toggle("Global cooldown seconds", ref seconds)) { config.ShowGlobalCooldownSeconds = seconds; config.Save(); }
    }

    private void DrawSelected()
    {
        if (config.GetBar(selected) is not { } bar)
        {
            Ui.Note("You have no hotbars of your own yet. Press New hotbar to make one.");
            return;
        }

        Ui.Note(overlay.Editing
            ? "Drag a hotbar by its name. Click a slot to choose what goes in it."
            : "Drag from the game onto a slot to fill it. Drag an icon off the hotbar to take it off.");
        ImGui.PushID(bar.Id);
        DrawBar(bar);
        ImGui.PopID();
        Ui.Gap();
    }

    private void DrawBar(CustomBar bar)
    {
        var name = bar.Name;
        if (Ui.TextBox("Name", ref name, 32)) bar.Name = name;
        SaveAfterEdit();

        var columns = bar.Columns;
        if (Ui.Slider("Slots across", ref columns, 1, CustomBar.MaxColumns)) bar.Columns = columns;
        SaveAfterEdit();

        var rows = bar.Rows;
        if (Ui.Slider("Rows", ref rows, 1, CustomBar.MaxRows)) bar.Rows = rows;
        SaveAfterEdit();

        var size = bar.SlotSize;
        if (Ui.Slider("Slot size", ref size, 20, 100)) bar.SlotSize = size;
        SaveAfterEdit();

        var spacing = bar.Spacing;
        if (Ui.Slider("Gap", ref spacing, 0, 40)) bar.Spacing = spacing;
        SaveAfterEdit();

        var opacity = bar.Opacity * 100;
        if (Ui.Slider("Opacity", ref opacity, 10, 100, "%")) bar.Opacity = opacity / 100;
        SaveAfterEdit();

        var position = bar.Position;
        if (Ui.Position("Position", ref position)) bar.Position = position;
        SaveAfterEdit();

        var enabled = bar.Enabled;
        if (Ui.Toggle("Show this hotbar", ref enabled, "Its keys stop working while it is off")) { bar.Enabled = enabled; config.Save(); }

        var showEmpty = bar.ShowEmptySlots;
        if (Ui.Toggle("Show empty slots", ref showEmpty)) { bar.ShowEmptySlots = showEmpty; config.Save(); }

        var locked = bar.Locked;
        if (Ui.Toggle("Lock slots", ref locked, "Icons can only be dragged in edit mode")) { bar.Locked = locked; config.Save(); }

        var perJob = bar.PerJob;
        if (Ui.Toggle("Different slots for each job", ref perJob)) { bar.SetPerJob(perJob, BarSlots.CurrentJob); config.Save(); }

        Ui.Gap();
        var confirmed = ImGui.GetIO().KeyCtrl;
        ImGui.BeginDisabled(!confirmed);
        if (ImGui.Button("Delete this hotbar"))
        {
            config.Bars.Remove(bar);
            config.Save();
        }

        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Theme.Tooltip("Hold Ctrl to delete.");
    }

    private void SaveAfterEdit()
    {
        if (Ui.Edited) config.Save();
    }
}
