using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Client.Game;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace CrossKeys;

/// <summary>The names are saved, so keep them.</summary>
public enum PanelSide
{
    Left,
    Right,
    Top,
    Bottom,
}

/// <summary>The names are saved, so keep them.</summary>
public enum HintTime
{
    Off,
    InCombat,
    Always,
}

/// <summary>Shows a skill that is lit up and the chosen ally next to the crosshair.</summary>
internal sealed unsafe class AssistPanel(Configuration config, BarSlots slots, Aim aim, Support support)
{
    private const float HintSize = 40;
    private static readonly Vector2 AllySize = new(170, 44);
    private static readonly TimeSpan SearchInterval = TimeSpan.FromMilliseconds(100);

    private DateTime nextSearch;
    private (uint Icon, string Key)? hint;

    internal void Draw(ImDrawListPtr drawList, Vector2 crosshair)
    {
        if (WantsHint() && FindHint() is { } found) DrawHint(drawList, crosshair, config.HintSide, found.Icon, found.Key);
        if (config.ShowAllyPanel && (aim.LockedAlly ?? Service.Targets.Target) is ICharacter ally && aim.IsAlly(ally))
            DrawAlly(drawList, crosshair, config.AllyPanelSide, AllyInfo.Of(ally));
    }

    internal void DrawHint(ImDrawListPtr drawList, Vector2 crosshair, PanelSide side, uint icon, string key)
    {
        var size = new Vector2(HintSize * ImGuiHelpers.GlobalScale * config.PanelScale);
        var min = Place(crosshair, size, side);
        BarOverlay.DrawSlotBack(drawList, min, min + size, 1);
        BarOverlay.DrawIcon(drawList, icon, min, min + size, Theme.Paint(Theme.White));
        SlotOverlay.DrawOutline(drawList, min, min + size, true);
        if (key.Length > 0) SlotOverlay.DrawKey(drawList, min, min + size, key);
    }

    internal void DrawAlly(ImDrawListPtr drawList, Vector2 crosshair, PanelSide side, AllyInfo ally)
    {
        var scale = ImGuiHelpers.GlobalScale * config.PanelScale;
        var size = AllySize * scale;
        var min = Place(crosshair, size, side);
        drawList.AddRectFilled(min, min + size, Theme.Paint(Theme.Window, 0.85f));
        drawList.AddRect(min, min + size, Theme.Paint(Theme.Bronze));

        var gap = 6 * scale;
        var icon = new Vector2(size.Y - (gap * 2));
        ally.DrawIcon(drawList, min + new Vector2(gap), min + new Vector2(gap) + icon);
        var left = min + new Vector2(icon.X + (gap * 2), gap);
        var room = size.X - icon.X - (gap * 3);
        SlotOverlay.DrawText(drawList, left, SlotOverlay.FitFont(ally.Name, ImGui.GetFontSize() * config.PanelScale, room), Theme.Paint(Theme.Text), ally.Name);
        ally.DrawHealth(drawList, new Vector2(left.X, min.Y + size.Y - gap - (7 * scale)), new Vector2(room, 7 * scale));
    }

    private Vector2 Place(Vector2 crosshair, Vector2 size, PanelSide side)
    {
        var distance = config.PanelDistance * ImGuiHelpers.GlobalScale;
        return side switch
        {
            PanelSide.Left => crosshair + new Vector2(-distance - size.X, -size.Y / 2),
            PanelSide.Right => crosshair + new Vector2(distance, -size.Y / 2),
            PanelSide.Top => crosshair + new Vector2(-size.X / 2, -distance - size.Y),
            _ => crosshair + new Vector2(-size.X / 2, distance),
        };
    }

    private bool WantsHint() => config.SkillHint switch
    {
        HintTime.Always => aim.Enemy != null || aim.Locked != null,
        HintTime.InCombat => Service.Condition[ConditionFlag.InCombat] && (aim.Enemy != null || aim.Locked != null),
        _ => false,
    };

    /// <summary>The first skill the game lights up that is ready, together with its key.</summary>
    private (uint Icon, string Key)? FindHint()
    {
        if (DateTime.UtcNow < nextSearch) return hint;
        nextSearch = DateTime.UtcNow + SearchInterval;
        return hint = OwnSlots().Concat(CrossSlotsWithKeys()).Cast<(uint, string)?>().FirstOrDefault();
    }

    private IEnumerable<(uint Icon, string Key)> OwnSlots()
    {
        foreach (var bar in config.Bars.Where(b => b.Enabled))
        {
            for (var i = 0; i < bar.SlotCount; i++)
            {
                if (slots.Get(support.Map(new SlotRef(bar.Id, i))) is not { } live) continue;
                live.Update();
                if (live is { Highlighted: true, Usable: true, CooldownSeconds: 0 })
                    yield return (live.Icon, bar.Keys.GetValueOrDefault(i)?.ShortName ?? string.Empty);
            }
        }
    }

    private List<(uint Icon, string Key)> CrossSlotsWithKeys()
    {
        var found = new List<(uint, string)>();
        foreach (var (index, bind) in config.Binds)
        {
            var slot = CrossSlots.GetSlot(index);
            if (slot == null || slot->CommandType != HotbarSlotType.Action) continue;
            var manager = ActionManager.Instance();
            if (manager->IsActionHighlighted(ActionType.Action, manager->GetAdjustedActionId(slot->CommandId))) found.Add((slot->IconId, bind.ShortName));
        }

        return found;
    }
}
