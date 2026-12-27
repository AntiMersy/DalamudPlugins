using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>Draws the key names on the game's cross hotbars, and lets the player point at a slot to bind it.</summary>
internal sealed class SlotOverlay(Configuration config, Binder binder)
{
    internal const uint Outline = 0x90FFFFFF;
    internal const uint Highlight = 0xFF40D0FF;
    private const uint White = 0xFFFFFFFF;
    private const uint Black = 0xFF000000;

    internal void Draw()
    {
        if (!binder.Pointing && !(config.Enabled && config.ShowLabels)) return;

        var drawList = ImGui.GetBackgroundDrawList(ImGuiHelpers.MainViewport);
        for (var index = 0; index < CrossSlots.Count; index++)
        {
            var slot = SlotRef.Cross(index);
            var bind = config.GetBind(slot);
            if (bind == null && !binder.Pointing) continue;
            if (!CrossSlots.TryGetRect(index, out var min, out var max)) continue;

            if (binder.Pointing) DrawOutline(drawList, min, max, binder.Offer(slot, min, max));
            if (bind != null) DrawLabel(drawList, min, max, bind.ShortName);
        }
    }

    internal static void DrawOutline(ImDrawListPtr drawList, Vector2 min, Vector2 max, bool selected)
        => drawList.AddRect(min, max, selected ? Highlight : Outline, 4, ImDrawFlags.None, selected ? 3 : 1);

    internal static void DrawLabel(ImDrawListPtr drawList, Vector2 min, Vector2 max, string text)
    {
        // Shrink long labels so they never spill onto the neighbouring slot.
        var fontSize = FitFont(text, (max.Y - min.Y) * 0.36f, max.X - min.X - 4);
        DrawText(drawList, min + new Vector2(3, 1), fontSize, White, text);
    }

    internal static float FitFont(string text, float fontSize, float room)
    {
        var width = ImGui.CalcTextSize(text).X * fontSize / ImGui.GetFontSize();
        return width > room ? fontSize * room / width : fontSize;
    }

    internal static void DrawText(ImDrawListPtr drawList, Vector2 pos, float fontSize, uint color, string text)
    {
        var font = ImGui.GetFont();
        foreach (var offset in new Vector2[] { new(-1, 0), new(1, 0), new(0, -1), new(0, 1) })
            drawList.AddText(font, fontSize, pos + offset, Black, text);
        drawList.AddText(font, fontSize, pos, color, text);
    }
}
