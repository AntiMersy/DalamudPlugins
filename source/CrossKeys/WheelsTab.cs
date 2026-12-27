using System;
using System.Linq;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>The settings page for the skill wheels.</summary>
internal sealed class WheelsTab(Configuration config, KeyRows keyRows, SkillWheel wheel) : SettingsTab(config)
{
    private int shown;

    internal override void Draw() => Ui.Columns(DrawOptions, DrawPreview);

    private void DrawOptions()
    {
        Ui.Heading("Skill wheels");
        keyRows.Draw(CombatKey.Wheel);
        for (var i = 0; i < SkillWheel.MaxWheels; i++)
        {
            // One empty row is enough to add the next wheel.
            if (i > Config.ExtraWheels.Count + (Config.WheelBar != 0 ? 1 : 0)) break;
            DrawWheel(i);
        }

        Slider("Wheel size", Config.WheelScale, 0.6f, 1.8f, 1, v => Config.WheelScale = v, "x");
        Toggle("Rows are extra actions", Config.WheelRows, v => Config.WheelRows = v, "Scroll on a part to go through them",
            "Off: the wheel shows the first 8 filled slots.\nOn: it shows the first 8 filled columns. The slots below each other share one part, up to 5.");
        Ui.Gap(6);
        Ui.Note(keyRows.Message.Length > 0
            ? keyRows.Message
            : Config.Bars.Count == 0
                ? "Make a hotbar in My hotbars first. It can hold skills, items, emotes, markers and menus."
                : "Scroll in the middle of an open wheel for the next one. The hotbars themselves can be hidden.");
    }

    private void DrawWheel(int index)
    {
        var current = index == 0 ? Config.WheelBar : Config.ExtraWheels.ElementAtOrDefault(index - 1);
        Pick($"Wheel {index + 1}", current, Bars("None"), v =>
        {
            shown = index;
            if (index == 0) Config.WheelBar = v;
            else if (v == 0 && index <= Config.ExtraWheels.Count) Config.ExtraWheels.RemoveAt(index - 1);
            else if (index <= Config.ExtraWheels.Count) Config.ExtraWheels[index - 1] = v;
            else if (v != 0) Config.ExtraWheels.Add(v);
        });
    }

    private void DrawPreview()
    {
        if (PreviewPanel(340) is not { } area) return;
        var size = area.Max - area.Min;
        var scale = (Math.Min(size.X, size.Y) - (24 * ImGuiHelpers.GlobalScale)) / (SkillWheel.Radius * 2);
        var bar = shown == 0 ? Config.WheelBar : Config.ExtraWheels.ElementAtOrDefault(shown - 1);
        wheel.DrawPreview(area.DrawList, (area.Min + area.Max) / 2, Math.Min(scale, ImGuiHelpers.GlobalScale), bar);
    }
}
