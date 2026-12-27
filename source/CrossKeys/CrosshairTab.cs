using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>The settings page for the crosshair, the skill hint next to it and the dark screen edges.</summary>
internal sealed class CrosshairTab(Configuration config, AssistPanel panel) : SettingsTab(config)
{
    private const float PreviewTurn = 2.2f;
    private const uint PreviewIcon = 61801;

    private static readonly (Aimed Aimed, string Name)[] States =
    [
        (Aimed.Nobody, "On nobody"),
        (Aimed.Enemy, "On an enemy"),
        (Aimed.Interactable, "On something to use"),
        (Aimed.Ally, "On an ally or player"),
        (Aimed.Locked, "Target locked"),
        (Aimed.Mounted, "On a mount"),
    ];

    private static readonly (CrosshairShape Shape, string Name)[] Shapes =
        Enum.GetValues<CrosshairShape>().Select(s => (s, s.ToString())).ToArray();

    private static readonly (HintTime Time, string Name)[] HintTimes =
        [(HintTime.Off, "Never"), (HintTime.InCombat, "In a fight"), (HintTime.Always, "Always")];

    internal static readonly (PanelSide Side, string Name)[] Sides =
        Enum.GetValues<PanelSide>().Select(s => (s, s.ToString())).ToArray();

    private Aimed? edited;
    private float previewReach = 1;

    internal override void Draw()
    {
        Ui.Columns(DrawOptions, () =>
        {
            DrawPreview();
            DrawLooks();
        }, 0.52f);
        Ui.Gap();
    }

    private void DrawOptions()
    {
        Ui.Heading("Crosshair");
        Toggle("Show the crosshair", Config.ActionModeDot, v => Config.ActionModeDot = v, null,
            "Turn off Show crosshair in /tabnado to see only this one. Its place on the screen is set there too.");
        Slider("Crosshair size", Config.CrosshairSize, 6, 60, 0, v => Config.CrosshairSize = v);
        Slider("Crosshair opacity", Config.CrosshairOpacity * 100, 10, 100, 0, v => Config.CrosshairOpacity = v / 100, "%");
        Toggle("Kick when you use a skill", Config.CrosshairKick, v => Config.CrosshairKick = v);
        Toggle("Show casting below it", Config.ShowCastRing, v => Config.ShowCastRing = v);
        Toggle("Show the name of what you can interact with", Config.ShowInteractName, v => Config.ShowInteractName = v);
        Ui.Gap(20);

        Ui.Heading("Next skill");
        Ui.Note("Shows a skill from your hotbars that the game lights up, such as the next one in a combo, with its key.");
        Pick("Show a lit skill", Config.SkillHint, HintTimes, v => Config.SkillHint = v);
        Pick("Side of the crosshair", Config.HintSide, Sides, v => Config.HintSide = v);
        Slider("Distance to it", Config.PanelDistance, 30, 300, 0, v => Config.PanelDistance = v);
        Slider("Size of the panels", Config.PanelScale, 0.6f, 2, 1, v => Config.PanelScale = v, "x");
        Ui.Gap(20);

        Ui.Heading("Screen edges");
        Toggle("Darken the edges of the screen", Config.DarkEdges, v => Config.DarkEdges = v);
        Ticks("Dark while", Config.EdgesWhile, Situations.Names, "Action combat is on");
        Toggle("Only when all of them are true", Config.EdgesNeedAll, v => Config.EdgesNeedAll = v);
    }

    /// <summary>Shows the crosshair at its real size. It goes through what it can be on until one is chosen.</summary>
    private void DrawPreview()
    {
        if (PreviewPanel(230) is not { } area) return;
        var (drawList, min, max) = area;
        var time = (float)ImGui.GetTime();
        var (aimed, name) = edited is { } chosen ? States.First(s => s.Aimed == chosen) : States[(int)(time / PreviewTurn) % States.Length];
        var center = ((min + max) / 2) - new Vector2(0, 10 * ImGuiHelpers.GlobalScale);
        var size = Config.CrosshairSize * ImGuiHelpers.GlobalScale;
        var look = Config.LookFor(aimed);
        previewReach = Crosshair.Approach(previewReach, aimed);
        drawList.PushClipRect(min, max, true);
        if (Config.ActionModeDot)
        {
            Crosshair.Paint(drawList, center, size, look.Shape, look.Color, previewReach, Config.CrosshairOpacity);
            if (Config.ShowCastRing && aimed == Aimed.Enemy) Crosshair.DrawCastBar(drawList, center, size, time % PreviewTurn / PreviewTurn);
        }

        if (Config.SkillHint != HintTime.Off && aimed is Aimed.Enemy or Aimed.Locked)
            panel.DrawHint(drawList, center, Config.HintSide, PreviewIcon, "1");
        drawList.PopClipRect();

        var text = Config.ActionModeDot ? name : "Turned off";
        var textSize = ImGui.CalcTextSize(text);
        drawList.AddText(new Vector2((min.X + max.X - textSize.X) / 2, max.Y - textSize.Y - (10 * ImGuiHelpers.GlobalScale)), Theme.Paint(Theme.Text), text);
    }

    private void DrawLooks()
    {
        Ui.Gap(16);
        Ui.Heading("Looks");
        Pick("Change the look", edited ?? (Aimed)(-1), States.Select(s => (s.Aimed, s.Name)).Prepend(((Aimed)(-1), "Choose one")).ToArray(),
            v => edited = v < 0 ? null : v);
        if (edited is { } aimed)
        {
            var look = Config.LookFor(aimed);
            Pick("Shape", look.Shape, Shapes, v => Set(aimed, v, look.Color));
            var color = look.Color;
            if (Ui.Color("Color", ref color)) Set(aimed, look.Shape, color);
            if (Ui.Edited) Config.Save();
        }

        Pick("Shape for everything", (CrosshairShape)(-1), Shapes.Prepend(((CrosshairShape)(-1), "Choose one")).ToArray(), SetAll);
        Ticks("Other shape while", Config.ShapeWhile, Situations.Names.Where(n => n.Situation != Situation.ActionCombat), "Never");
        if (Config.ShapeWhile.Count > 0) Pick("The other shape", Config.SituationShape, Shapes, v => Config.SituationShape = v);
        Ui.Gap(6);
        if (!Ui.Searching && Config.Looks.Count > 0 && ImGui.Button("Back to the first look"))
        {
            Config.Looks.Clear();
            Config.Save();
        }
    }

    private void Set(Aimed aimed, CrosshairShape shape, uint color) => Config.Looks[aimed] = new CrosshairLook { Shape = shape, Color = color };

    /// <summary>A locked target keeps its point, because the shape shows where the next skill goes.</summary>
    private void SetAll(CrosshairShape shape)
    {
        if (shape < 0) return;
        foreach (var (aimed, _) in States.Where(s => s.Aimed != Aimed.Locked)) Set(aimed, shape, Config.LookFor(aimed).Color);
    }
}
