using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;

namespace CrossKeys;

/// <summary>The settings page for action combat.</summary>
internal sealed class ActionTab(Configuration config, Binder binder, TabnadoLink tabnado)
{
    private static readonly (VirtualKey Key, string Name)[] ModeKeys =
    [
        (VirtualKey.CONTROL, "Ctrl"),
        (VirtualKey.MENU, "Alt"),
        (VirtualKey.SHIFT, "Shift"),
        (VirtualKey.CAPITAL, "Caps Lock"),
        (VirtualKey.OEM_3, "` (below Escape)"),
        (VirtualKey.MBUTTON, "Middle mouse"),
        (VirtualKey.XBUTTON1, "Mouse 4"),
        (VirtualKey.XBUTTON2, "Mouse 5"),
    ];

    private static readonly KeyBind[] MouseBinds =
    [
        new(VirtualKey.LBUTTON, false, false, false),
        new(VirtualKey.RBUTTON, false, false, false),
        new(VirtualKey.LBUTTON, false, true, false),
        new(VirtualKey.RBUTTON, false, true, false),
    ];

    internal void Draw()
    {
        var enabled = config.ActionModeEnabled;
        if (ImGui.Checkbox("Use action combat", ref enabled)) { config.ActionModeEnabled = enabled; config.Save(); }

        ImGui.TextUnformatted(config.ActionModeHold
            ? "Hold the key to hide the mouse and look around. Let go to get the mouse back."
            : "Tap the key to hide the mouse and look around. Tap it again to get the mouse back.");
        ImGui.Separator();

        ImGui.PushItemWidth(220);
        var current = ModeKeys.FirstOrDefault(k => k.Key == config.ActionModeKey).Name ?? config.ActionModeKey.ToString();
        if (ImGui.BeginCombo("Key", current))
        {
            foreach (var (key, name) in ModeKeys)
            {
                if (ImGui.Selectable(name, key == config.ActionModeKey)) { config.ActionModeKey = key; config.Save(); }
            }

            ImGui.EndCombo();
        }

        var hold = config.ActionModeHold;
        if (ImGui.Checkbox("Hold the key instead of tapping it", ref hold)) { config.ActionModeHold = hold; config.Save(); }

        ImGui.Spacing();
        foreach (var bind in MouseBinds) DrawMouseBind(bind);
        ImGui.TextDisabled(binder.Fixed != null
            ? "Click the hotbar slot you want. Escape cancels."
            : binder.Message.Length > 0 ? binder.Message : "Each button uses one hotbar slot while the mouse is hidden.");
        ImGui.TextDisabled(tabnado.Available
            ? "Tabnado is on: the buttons also target. Change how in /tabnado."
            : "With Tabnado 1.8.0 or newer, the buttons can also target.");
        ImGui.Separator();

        var sensitivity = config.ActionModeSensitivity;
        if (ImGui.SliderFloat("Mouse speed", ref sensitivity, 0.1f, 4, "%.1f", ImGuiSliderFlags.AlwaysClamp)) config.ActionModeSensitivity = sensitivity;
        if (ImGui.IsItemDeactivatedAfterEdit()) config.Save();
        ImGui.PopItemWidth();

        var invertX = config.ActionModeInvertX;
        if (ImGui.Checkbox("Flip left and right", ref invertX)) { config.ActionModeInvertX = invertX; config.Save(); }

        var invertY = config.ActionModeInvertY;
        if (ImGui.Checkbox("Flip up and down", ref invertY)) { config.ActionModeInvertY = invertY; config.Save(); }

        var dot = config.ActionModeDot;
        if (ImGui.Checkbox("Show a dot in the middle of the screen", ref dot)) { config.ActionModeDot = dot; config.Save(); }

        var legacy = config.ActionModeLegacyMovement;
        if (ImGui.Checkbox("Run where the camera looks", ref legacy)) { config.ActionModeLegacyMovement = legacy; config.Save(); }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Uses the game's Legacy movement while the mode is on, then puts your own setting back.");
    }

    private void DrawMouseBind(KeyBind bind)
    {
        ImGui.PushID(bind.ShortName);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted($"{bind.LongName}:");
        ImGui.SameLine(140);
        var slot = config.FindSlot(bind);
        var picking = binder.Fixed == bind;
        if (ImGui.Button(picking ? "Click a slot..." : slot is { } s ? config.SlotName(s) : "Choose a slot"))
        {
            if (picking) binder.Stop();
            else binder.StartPicking(bind);
        }

        if (slot is { } bound)
        {
            ImGui.SameLine();
            if (ImGui.Button("Remove")) config.ClearBind(bound);
        }

        ImGui.PopID();
    }
}
