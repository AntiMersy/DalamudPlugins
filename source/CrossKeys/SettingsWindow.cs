using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace CrossKeys;

internal sealed class SettingsWindow : Window
{
    private const float SlotSize = 44;
    private const float Step = 46;
    private const float DiamondWidth = Step * 3;
    private const float DiamondGap = 10;

    // Left, up, right, down: the order the game stores each group of four in.
    private static readonly Vector2[] DiamondOffsets = [new(0, 0.5f), new(1, 0), new(2, 0.5f), new(1, 1)];

    private readonly Configuration config;
    private readonly Binder binder;
    private readonly BarOverlay overlay;
    private readonly BarsTab barsTab;
    private readonly ActionTab actionTab;

    internal SettingsWindow(Configuration config, Binder binder, BarOverlay overlay, TabnadoLink tabnado, KeyListener keys)
        : base("CrossKeys", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoNavInputs)
    {
        this.config = config;
        this.binder = binder;
        this.overlay = overlay;
        barsTab = new BarsTab(config, overlay);
        actionTab = new ActionTab(config, binder, tabnado, keys);

        // Escape ends binding, so it must not close the window as well.
        RespectCloseHotkey = false;
    }

    public override void OnClose()
    {
        binder.Stop();
        overlay.Editing = false;
    }

    public override void Draw()
    {
        if (!ImGui.BeginTabBar("##tabs")) return;
        if (ImGui.BeginTabItem("Keys"))
        {
            DrawKeys();
            ImGui.EndTabItem();
        }

        if (ImGui.BeginTabItem("My hotbars"))
        {
            barsTab.Draw();
            ImGui.EndTabItem();
        }

        if (ImGui.BeginTabItem("Action combat"))
        {
            actionTab.Draw();
            ImGui.EndTabItem();
        }

        ImGui.EndTabBar();
    }

    private void DrawKeys()
    {
        DrawOptions();
        ImGui.Separator();
        DrawInstructions();
        ImGui.Spacing();

        DrawRow([("Upper left", CrossSlots.WxhbLeft), ("Upper right", CrossSlots.WxhbRight)]);
        ImGui.Spacing();
        DrawRow([("LT", 0), ("RT", 8)]);
        ImGui.Spacing();
        ImGui.TextDisabled(binder.Message.Length > 0 ? binder.Message : " ");
    }

    private void DrawOptions()
    {
        var enabled = config.Enabled;
        if (ImGui.Checkbox("Use my keys", ref enabled)) { config.Enabled = enabled; config.Save(); }

        var block = config.BlockGameKeys;
        if (ImGui.Checkbox("Bound keys skip the game's normal hotbars", ref block)) { config.BlockGameKeys = block; config.Save(); }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Off: a bound key also does its normal job in the game.\nMouse buttons always keep their normal job.");

        var labels = config.ShowLabels;
        if (ImGui.Checkbox("Show key names on the hotbar", ref labels)) { config.ShowLabels = labels; config.Save(); }

        var flash = config.FlashSlots;
        if (ImGui.Checkbox("Flash the slot when it is used", ref flash)) { config.FlashSlots = flash; config.Save(); }
    }

    private void DrawInstructions()
    {
        if (ImGui.Button(binder.Pointing ? "Done" : "Bind on the hotbars"))
        {
            if (binder.Pointing) binder.Stop();
            else binder.StartPointing();
        }

        if (binder.Pointing)
            ImGui.TextUnformatted("Point at a cross hotbar slot or one of your own and press a key. Escape ends this.");
        else if (binder.Target is { } slot)
            ImGui.TextUnformatted($"Press a key for {config.SlotName(slot)}. Escape cancels.");
        else
            ImGui.TextUnformatted("Or click a slot here, then press a key. Right-click removes the key.");
    }

    private void DrawRow((string Title, int First)[] halves)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var start = ImGui.GetCursorPos();
        var titleHeight = ImGui.GetTextLineHeightWithSpacing();
        var halfWidth = (DiamondWidth * 2 + DiamondGap) * scale;

        for (var i = 0; i < halves.Length; i++)
        {
            var (title, first) = halves[i];
            var origin = start + new Vector2(i * (halfWidth + 30 * scale), 0);
            ImGui.SetCursorPos(origin + new Vector2((halfWidth - ImGui.CalcTextSize(title).X) / 2, 0));
            ImGui.TextUnformatted(title);

            for (var index = 0; index < 8; index++)
            {
                var slot = first + index;
                if (!IsShown(slot, first)) continue;

                var offset = DiamondOffsets[index % 4] * Step;
                if (index >= 4) offset.X += DiamondWidth + DiamondGap;
                ImGui.SetCursorPos(origin + new Vector2(0, titleHeight) + offset * scale);
                DrawSlot(slot, SlotSize * scale);
            }
        }

        ImGui.SetCursorPos(start);
        ImGui.Dummy(new Vector2(halfWidth * 2 + 30 * scale, titleHeight + Step * 2 * scale));
    }

    private bool IsShown(int slot, int first)
        => slot < CrossSlots.WxhbLeft || slot - first >= 4 || config.Binds.ContainsKey(slot) || CrossSlots.WxhbShowsDPad(first);

    private unsafe void DrawSlot(int slot, float size)
    {
        ImGui.InvisibleButton($"##slot{slot}", new Vector2(size));
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var hovered = ImGui.IsItemHovered();
        if (ImGui.IsItemClicked(ImGuiMouseButton.Left)) binder.StartSlot(SlotRef.Cross(slot));
        if (ImGui.IsItemClicked(ImGuiMouseButton.Right)) config.ClearBind(SlotRef.Cross(slot));

        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(min, max, ImGui.GetColorU32(ImGuiCol.FrameBg), 4);

        var contents = CrossSlots.GetSlot(slot);
        if (contents != null && contents->IconId != 0)
        {
            var icon = Service.Textures.GetFromGameIcon(new GameIconLookup(contents->IconId)).GetWrapOrEmpty();
            drawList.AddImage(icon.Handle, min, max);
        }

        var selected = binder.Target == SlotRef.Cross(slot);
        var border = selected ? ImGuiCol.CheckMark : hovered ? ImGuiCol.ButtonHovered : ImGuiCol.Border;
        drawList.AddRect(min, max, ImGui.GetColorU32(border), 4, ImDrawFlags.None, selected ? 3 : 1);

        var bound = config.Binds.TryGetValue(slot, out var bind);
        if (bound) SlotOverlay.DrawLabel(drawList, min, max, bind!.ShortName);
        if (hovered) ImGui.SetTooltip($"{CrossSlots.Name(slot)}\n{(bound ? bind!.LongName : "No key")}");
    }
}
