using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace ShowTheThing;

internal sealed class SettingsWindow : Window
{
    private static readonly (Corner Corner, string Name)[] Corners =
    [
        (Corner.TopRight, "Top right"),
        (Corner.TopLeft, "Top left"),
        (Corner.BottomRight, "Bottom right"),
        (Corner.BottomLeft, "Bottom left"),
    ];

    private readonly Configuration config;
    private readonly IconRules rules;
    private readonly SlotOverlay overlay;
    private readonly IconPicker picker;

    internal SettingsWindow(Configuration config, IconRules rules, SlotOverlay overlay, IconPicker picker)
        : base("ShowTheThing###ShowTheThingSettings", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoNavInputs)
    {
        this.config = config;
        this.rules = rules;
        this.overlay = overlay;
        this.picker = picker;
        AllowPinning = false;
        AllowClickthrough = false;
        Size = new Vector2(520, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(440, 400) };
    }

    public override void OnClose() => overlay.Editing = false;

    public override void PreDraw()
    {
        Theme.Push();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(26, 20) * ImGuiHelpers.GlobalScale);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar();
        Theme.Pop();
    }

    public override void Draw()
    {
        if (Ui.TitleBar("ShowTheThing")) IsOpen = false;
        Ui.Page("##page", DrawPage);
    }

    private void DrawPage()
    {
        Ui.Gap(4);
        if (Ui.MainButton(overlay.Editing ? "Done" : "Change icons")) overlay.Editing = !overlay.Editing;
        Ui.Note(overlay.Editing
            ? "Click anything on your hotbars to choose its icon."
            : "Then click anything on your hotbars to choose its icon.");
        Ui.Gap();

        DrawToggle("Use my icons", config.Enabled, v => config.Enabled = v);
        DrawToggle("Show what potions remove", config.ShowCures, v => config.ShowCures = v, "Such as poison on an Antidote");
        Ui.Combo("Corner icon", Corners.First(c => c.Corner == config.Corner).Name, DrawCorners);
        var size = config.CornerSize * 100;
        if (Ui.Slider("Corner icon size", ref size, 30, 100, "%")) config.CornerSize = size / 100;
        if (Ui.Edited) config.Save();
        Ui.Gap(20);

        Ui.Heading("Changed icons");
        if (config.Rules.Count == 0) Ui.Note("Nothing yet.");
        foreach (var rule in config.Rules.ToList()) DrawRule(rule);
        Ui.Gap();
    }

    private void DrawToggle(string label, bool value, System.Action<bool> set, string? note = null)
    {
        if (!Ui.Toggle(label, ref value, note)) return;
        set(value);
        config.Save();
    }

    private void DrawCorners()
    {
        foreach (var (corner, name) in Corners)
        {
            if (!ImGui.Selectable(name, corner == config.Corner)) continue;
            config.Corner = corner;
            config.Save();
        }
    }

    private void DrawRule(IconRule rule)
    {
        ImGui.PushID($"{rule.Type}{rule.Id}");
        var scale = ImGuiHelpers.GlobalScale;
        var size = new Vector2(40 * scale);
        var min = ImGui.GetCursorScreenPos();
        var right = ImGui.GetCursorPosX() + Ui.Width;
        ImGui.Dummy(size);
        picker.DrawPreview(ImGui.GetWindowDrawList(), rule, min, min + size);

        ImGui.SameLine(0, 12 * scale);
        var top = ImGui.GetCursorPosY() + ((size.Y - ImGui.GetFrameHeight()) / 2);
        ImGui.SetCursorPosY(top);
        ImGui.AlignTextToFramePadding();
        var buttons = ImGui.CalcTextSize("ChangeRemove").X + (ImGui.GetStyle().FramePadding.X * 4) + ImGui.GetStyle().ItemSpacing.X;
        var nameStart = ImGui.GetCursorScreenPos();
        ImGui.PushClipRect(nameStart, new Vector2(min.X + Ui.Width - buttons - (12 * scale), nameStart.Y + size.Y), true);
        ImGui.TextUnformatted(rule.Name);
        ImGui.PopClipRect();

        ImGui.SetCursorPos(new Vector2(right - buttons, top));
        if (ImGui.Button("Change")) picker.Open(rule.Thing, rule.Name, rule.OwnIcon);
        ImGui.SameLine();
        if (ImGui.Button("Remove")) rules.Remove(rule);
        ImGui.SetCursorScreenPos(new Vector2(min.X, min.Y + size.Y + (6 * scale)));
        ImGui.Dummy(Vector2.Zero);
        ImGui.PopID();
    }
}
