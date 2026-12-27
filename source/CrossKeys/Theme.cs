using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>The black and gold look shared by the windows, the hotbars, the crosshair and the wheel.</summary>
internal static class Theme
{
    private const float SmallText = 14;

    // Colours without alpha. Paint adds it.
    internal static readonly uint Window = Rgb(0x0E0D0B);
    internal static readonly uint Panel = Rgb(0x141210);
    internal static readonly uint Raised = Rgb(0x1D1912);
    internal static readonly uint RowLine = Rgb(0x29251E);
    internal static readonly uint Bronze = Rgb(0x5A4C33);
    internal static readonly uint Gold = Rgb(0xD2AE6D);
    internal static readonly uint PaleGold = Rgb(0xE7D3A8);
    internal static readonly uint Text = Rgb(0xEFE8DB);
    internal static readonly uint Muted = Rgb(0xA0978A);
    internal static readonly uint Enemy = Rgb(0xE0564A);
    internal static readonly uint Ally = Rgb(0x7FD6A2);
    internal static readonly uint Scene = Rgb(0x2B2822);
    internal static readonly uint White = Rgb(0xFFFFFF);
    internal static readonly uint Black = Rgb(0x000000);

    private static readonly (ImGuiCol Target, uint Color)[] Colors =
    [
        (ImGuiCol.WindowBg, Paint(Window, 0.97f)),
        (ImGuiCol.ChildBg, 0),
        (ImGuiCol.PopupBg, Paint(Panel)),
        (ImGuiCol.Border, Paint(Bronze)),
        (ImGuiCol.BorderShadow, 0),
        (ImGuiCol.Text, Paint(Text)),
        (ImGuiCol.TextDisabled, Paint(Muted)),
        (ImGuiCol.TextSelectedBg, Paint(Gold, 0.35f)),
        (ImGuiCol.FrameBg, Paint(Panel)),
        (ImGuiCol.FrameBgHovered, Paint(Raised)),
        (ImGuiCol.FrameBgActive, Paint(RowLine)),
        (ImGuiCol.Button, Paint(Raised)),
        (ImGuiCol.ButtonHovered, Paint(RowLine)),
        (ImGuiCol.ButtonActive, Paint(Bronze)),
        (ImGuiCol.Header, Paint(Gold, 0.16f)),
        (ImGuiCol.HeaderHovered, Paint(Gold, 0.1f)),
        (ImGuiCol.HeaderActive, Paint(Gold, 0.24f)),
        (ImGuiCol.SliderGrab, Paint(Gold)),
        (ImGuiCol.SliderGrabActive, Paint(PaleGold)),
        (ImGuiCol.CheckMark, Paint(Gold)),
        (ImGuiCol.ScrollbarBg, 0),
        (ImGuiCol.ScrollbarGrab, Paint(Bronze, 0.8f)),
        (ImGuiCol.ScrollbarGrabHovered, Paint(Gold, 0.7f)),
        (ImGuiCol.ScrollbarGrabActive, Paint(Gold)),
        (ImGuiCol.ResizeGrip, Paint(Bronze, 0.6f)),
        (ImGuiCol.ResizeGripHovered, Paint(Gold, 0.7f)),
        (ImGuiCol.ResizeGripActive, Paint(Gold)),
    ];

    private static readonly ImGuiStyleVar[] SquareCorners =
    [
        ImGuiStyleVar.WindowRounding, ImGuiStyleVar.ChildRounding, ImGuiStyleVar.PopupRounding,
        ImGuiStyleVar.FrameRounding, ImGuiStyleVar.GrabRounding, ImGuiStyleVar.ScrollbarRounding,
    ];

    /// <summary>The game's own serif font. It only has Latin letters, so it is for titles and never for the player's text.</summary>
    internal static IFontHandle Title { get; private set; } = null!;

    internal static IFontHandle Heading { get; private set; } = null!;
    internal static IFontHandle Small { get; private set; } = null!;

    internal static void Load()
    {
        var atlas = Service.PluginInterface.UiBuilder.FontAtlas;
        Title = atlas.NewGameFontHandle(new GameFontStyle(GameFontFamilyAndSize.Jupiter23));
        Heading = atlas.NewGameFontHandle(new GameFontStyle(GameFontFamilyAndSize.Jupiter16));
        Small = atlas.NewDelegateFontHandle(e => e.OnPreBuild(tk => tk.AddDalamudDefaultFont(SmallText)));
    }

    internal static void Unload()
    {
        Title.Dispose();
        Heading.Dispose();
        Small.Dispose();
    }

    /// <summary>Applies the look to what is drawn next. Every call needs one <see cref="Pop"/>.</summary>
    internal static void Push()
    {
        var scale = ImGuiHelpers.GlobalScale;
        foreach (var (target, color) in Colors) ImGui.PushStyleColor(target, color);
        foreach (var corner in SquareCorners) ImGui.PushStyleVar(corner, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, 10 * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 8) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(12, 6) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 6) * scale);
    }

    internal static void Pop()
    {
        ImGui.PopStyleVar(SquareCorners.Length + 7);
        ImGui.PopStyleColor(Colors.Length);
    }

    /// <summary>Shows a tooltip in this look, also from places that have not applied it.</summary>
    internal static void Tooltip(string text)
    {
        Push();
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 24);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
        Pop();
    }

    internal static uint Paint(uint color, float alpha = 1)
        => (color & 0xFFFFFF) | ((uint)(Math.Clamp(alpha, 0, 1) * 255) << 24);

    /// <summary>Turns the usual red, green, blue order into the one ImGui uses.</summary>
    internal static uint Rgb(uint color)
        => ((color & 0xFF) << 16) | (color & 0xFF00) | (color >> 16);
}
