using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>Draws the key names on the real hotbar slots, and lets the player point at a slot to bind it.</summary>
internal sealed class SlotOverlay(Configuration config, Binder binder)
{
    private const uint White = 0xFFFFFFFF;
    private const uint Black = 0xFF000000;
    private const uint Outline = 0x90FFFFFF;
    private const uint Highlight = 0xFF40D0FF;

    internal void Draw()
    {
        if (!Service.ClientState.IsLoggedIn) return;
        if (!binder.Pointing && !(config.Enabled && config.ShowLabels)) return;

        var drawList = ImGui.GetBackgroundDrawList(ImGuiHelpers.MainViewport);
        var mouse = ImGui.GetMousePos();
        int? hovered = null;

        for (var slot = 0; slot < CrossSlots.Count; slot++)
        {
            var bound = config.Binds.TryGetValue(slot, out var bind);
            if (!bound && !binder.Pointing) continue;
            if (!CrossSlots.TryGetRect(slot, out var min, out var max)) continue;

            if (binder.Pointing)
            {
                var isHovered = mouse.X >= min.X && mouse.X < max.X && mouse.Y >= min.Y && mouse.Y < max.Y;
                if (isHovered) hovered = slot;
                drawList.AddRect(min, max, isHovered ? Highlight : Outline, 4, ImDrawFlags.None, isHovered ? 3 : 1);
            }

            if (bound) DrawLabel(drawList, min, max, bind!.ShortName);
        }

        if (binder.Pointing) binder.PointAt(hovered);
    }

    internal static void DrawLabel(ImDrawListPtr drawList, Vector2 min, Vector2 max, string text)
    {
        // Shrink long labels so they never spill onto the neighbouring slot.
        var fontSize = (max.Y - min.Y) * 0.36f;
        var width = ImGui.CalcTextSize(text).X * fontSize / ImGui.GetFontSize();
        var room = max.X - min.X - 4;
        if (width > room) fontSize *= room / width;

        var pos = min + new Vector2(3, 1);
        var font = ImGui.GetFont();
        foreach (var offset in new Vector2[] { new(-1, 0), new(1, 0), new(0, -1), new(0, 1) })
            drawList.AddText(font, fontSize, pos + offset, Black, text);
        drawList.AddText(font, fontSize, pos, White, text);
    }
}
