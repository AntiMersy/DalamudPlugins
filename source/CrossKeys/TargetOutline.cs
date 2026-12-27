using System;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace CrossKeys;

/// <summary>Draws the game's own outline around the enemy at the crosshair, or the locked one.</summary>
internal sealed unsafe class TargetOutline(Configuration config, ActionMode mode, Aim aim) : IDisposable
{
    private ulong outlined;

    /// <summary>Call every frame. The game drops the outline by itself in some moments, so it is set each time.</summary>
    internal void Update()
    {
        var target = !mode.Active || !config.OutlineTarget ? null : aim.Locked ?? aim.Enemy;
        if (outlined != 0 && outlined != target?.GameObjectId) Clear();
        if (target == null) return;
        outlined = target.GameObjectId;
        Set(target, aim.Locked != null ? ObjectHighlightColor.Yellow : ObjectHighlightColor.Red);
    }

    public void Dispose() => Clear();

    private void Clear()
    {
        if (outlined != 0 && Service.Objects.SearchById(outlined) is { } old) Set(old, ObjectHighlightColor.None);
        outlined = 0;
    }

    private static void Set(IGameObject target, ObjectHighlightColor color) => ((GameObject*)target.Address)->Highlight(color);
}
