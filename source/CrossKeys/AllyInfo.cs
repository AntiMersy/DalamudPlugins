using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;

namespace CrossKeys;

/// <summary>What the party wheel and the ally panel show about someone.</summary>
internal sealed record AllyInfo(string Name, uint Job, float Health, bool Dimmed)
{
    /// <summary>The framed job icons follow each other in the order of the jobs.</summary>
    private const uint FirstJobIcon = 62100;

    internal static AllyInfo Of(ICharacter ally)
        => new(ally.Name.TextValue, ally.ClassJob.RowId, ally.MaxHp > 0 ? (float)ally.CurrentHp / ally.MaxHp : 0, ally.IsDead);

    /// <summary>The job icon, or the first letter for someone without a job, such as the chocobo.</summary>
    internal void DrawIcon(ImDrawListPtr drawList, Vector2 min, Vector2 max)
    {
        BarOverlay.DrawSlotBack(drawList, min, max, 1);
        if (Job != 0)
        {
            BarOverlay.DrawIcon(drawList, FirstJobIcon + Job, min, max, Theme.Paint(Dimmed ? 0x606060u : Theme.White));
        }
        else if (Name.Length > 0)
        {
            var letter = Name[..1];
            drawList.AddText((min + max - ImGui.CalcTextSize(letter)) / 2, Theme.Paint(Dimmed ? Theme.Muted : Theme.Text), letter);
        }

        BarOverlay.DrawSlotBorder(drawList, min, max, 1, false);
    }

    internal void DrawHealth(ImDrawListPtr drawList, Vector2 min, Vector2 size)
    {
        drawList.AddRectFilled(min - Vector2.One, min + size + Vector2.One, Theme.Paint(Theme.Black, 0.7f));
        var color = Health < 0.35f ? Theme.Enemy : Theme.Ally;
        drawList.AddRectFilled(min, min + new Vector2(size.X * Math.Clamp(Health, 0, 1), size.Y), Theme.Paint(color));
    }
}
