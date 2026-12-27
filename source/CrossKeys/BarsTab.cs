using Dalamud.Bindings.ImGui;

namespace CrossKeys;

/// <summary>The settings page for the player's own hotbars.</summary>
internal sealed class BarsTab(Configuration config, BarOverlay overlay)
{
    private int selected;

    internal void Draw()
    {
        if (ImGui.Button("New hotbar"))
        {
            selected = config.AddBar().Id;
            overlay.Editing = true;
        }

        ImGui.SameLine();
        var editing = overlay.Editing;
        if (ImGui.Checkbox("Edit mode", ref editing)) overlay.Editing = editing;
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Move the hotbars and change their slots. Turn it off to use them.");

        var seconds = config.ShowGlobalCooldownSeconds;
        if (ImGui.Checkbox("Show global cooldown seconds", ref seconds)) { config.ShowGlobalCooldownSeconds = seconds; config.Save(); }

        if (config.Bars.Count == 0)
        {
            ImGui.TextUnformatted("You have no hotbars of your own yet. Press New hotbar to make one.");
            return;
        }

        ImGui.TextDisabled(overlay.Editing
            ? "Drag a hotbar by its name. Click a slot to choose what goes in it."
            : "Drag from the game onto a slot to fill it. Drag an icon off the hotbar to take it off.");
        ImGui.Separator();

        if (config.GetBar(selected) == null) selected = config.Bars[0].Id;
        ImGui.SetNextItemWidth(220);
        if (ImGui.BeginCombo("Hotbar", config.GetBar(selected)!.Name))
        {
            foreach (var bar in config.Bars)
            {
                if (ImGui.Selectable($"{bar.Name}##{bar.Id}", bar.Id == selected)) selected = bar.Id;
            }

            ImGui.EndCombo();
        }

        ImGui.PushItemWidth(220);
        DrawBar(config.GetBar(selected)!);
        ImGui.PopItemWidth();
    }

    private void DrawBar(CustomBar bar)
    {
        var name = bar.Name;
        if (ImGui.InputText("Name", ref name, 32)) bar.Name = name;
        SaveAfterEdit();

        var enabled = bar.Enabled;
        if (ImGui.Checkbox("Show this hotbar", ref enabled)) { bar.Enabled = enabled; config.Save(); }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Its keys stop working while it is off.");

        var showEmpty = bar.ShowEmptySlots;
        if (ImGui.Checkbox("Show empty slots", ref showEmpty)) { bar.ShowEmptySlots = showEmpty; config.Save(); }

        var locked = bar.Locked;
        if (ImGui.Checkbox("Lock slots", ref locked)) { bar.Locked = locked; config.Save(); }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Icons can only be dragged in edit mode, so nothing moves by accident.");

        var perJob = bar.PerJob;
        if (ImGui.Checkbox("Different slots for each job", ref perJob)) { bar.SetPerJob(perJob, BarSlots.CurrentJob); config.Save(); }

        var columns = bar.Columns;
        if (ImGui.SliderInt("Slots across", ref columns, 1, CustomBar.MaxColumns, "%d", ImGuiSliderFlags.AlwaysClamp)) bar.Columns = columns;
        SaveAfterEdit();

        var rows = bar.Rows;
        if (ImGui.SliderInt("Rows", ref rows, 1, CustomBar.MaxRows, "%d", ImGuiSliderFlags.AlwaysClamp)) bar.Rows = rows;
        SaveAfterEdit();

        var size = bar.SlotSize;
        if (ImGui.SliderFloat("Slot size", ref size, 20, 100, "%.0f", ImGuiSliderFlags.AlwaysClamp)) bar.SlotSize = size;
        SaveAfterEdit();

        var spacing = bar.Spacing;
        if (ImGui.SliderFloat("Gap", ref spacing, 0, 40, "%.0f", ImGuiSliderFlags.AlwaysClamp)) bar.Spacing = spacing;
        SaveAfterEdit();

        var opacity = bar.Opacity * 100;
        if (ImGui.SliderFloat("Opacity", ref opacity, 10, 100, "%.0f%%", ImGuiSliderFlags.AlwaysClamp)) bar.Opacity = opacity / 100;
        SaveAfterEdit();

        var position = bar.Position;
        if (ImGui.DragFloat2("Position", ref position, 1, 0, 10000, "%.0f")) bar.Position = position;
        SaveAfterEdit();

        ImGui.Spacing();
        var confirmed = ImGui.GetIO().KeyCtrl;
        ImGui.BeginDisabled(!confirmed);
        if (ImGui.Button("Delete this hotbar"))
        {
            config.Bars.Remove(bar);
            config.Save();
        }

        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Hold Ctrl to delete.");
    }

    private void SaveAfterEdit()
    {
        if (ImGui.IsItemDeactivatedAfterEdit()) config.Save();
    }
}
