using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>A settings page. Its rows save a change right away.</summary>
internal abstract class SettingsTab(Configuration config)
{
    protected Configuration Config { get; } = config;

    internal abstract void Draw();

    protected void Toggle(string label, bool value, Action<bool> set, string? note = null, string? help = null)
    {
        if (!Ui.Toggle(label, ref value, note, help)) return;
        set(value);
        Config.Save();
    }

    protected void Slider(string label, float value, float min, float max, int decimals, Action<float> set, string unit = "")
    {
        if (Ui.Slider(label, ref value, min, max, unit, decimals)) set(value);
        if (Ui.Edited) Config.Save();
    }

    protected void Pick<T>(string label, T value, IReadOnlyList<(T Value, string Name)> choices, Action<T> set)
        where T : struct
    {
        var current = choices.Where(c => c.Value.Equals(value)).Select(c => c.Name).FirstOrDefault() ?? "None";
        Ui.Combo(label, current, () =>
        {
            for (var i = 0; i < choices.Count; i++)
            {
                if (!ImGui.Selectable($"{choices[i].Name}##{i}", choices[i].Value.Equals(value))) continue;
                set(choices[i].Value);
                Config.Save();
            }
        });
    }

    protected void Ticks<T>(string label, List<T> ticked, IEnumerable<(T Value, string Name)> choices, string none)
    {
        if (Ui.Ticks(label, ticked, choices, none)) Config.Save();
    }

    /// <summary>The player's own hotbars, for a list to pick from.</summary>
    protected List<(int Value, string Name)> Bars(string none)
        => Config.Bars.Select(b => (b.Id, b.Name)).Prepend((0, none)).ToList();

    /// <summary>An area that looks a little like the game, to show things on. Null while searching.</summary>
    protected static (ImDrawListPtr DrawList, Vector2 Min, Vector2 Max)? PreviewPanel(float height)
    {
        if (Ui.Searching) return null;
        var min = ImGui.GetCursorScreenPos();
        var size = new Vector2(Ui.Width, height * ImGuiHelpers.GlobalScale);
        ImGui.Dummy(size);
        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(min, min + size, Theme.Paint(Theme.Scene));
        drawList.AddRect(min, min + size, Theme.Paint(Theme.Bronze));
        return (drawList, min, min + size);
    }
}
