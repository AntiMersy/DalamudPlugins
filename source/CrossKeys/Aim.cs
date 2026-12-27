using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;
using Action = Lumina.Excel.Sheets.Action;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace CrossKeys;

/// <summary>Chooses targets in action combat: what the crosshair is on, the locked target, allies and things to interact with.</summary>
internal sealed unsafe class Aim(Configuration config, BarSlots slots, TabnadoLink tabnado)
{
    private const byte NeutralBattalion = 4;
    private const uint AutoAttack = 7;
    private const float LockRange = 50;
    private const float InteractRange = 12;
    private const float InteractRadius = 0.12f;
    private static readonly TimeSpan LookInterval = TimeSpan.FromMilliseconds(100);

    private static readonly TimeSpan UntargetDelay = TimeSpan.FromMilliseconds(300);

    private DateTime nextLook;
    private DateTime lastAimed;
    private ulong lockedId;
    private bool lockedByAttack;
    private ulong skippedId;
    private ulong enemyId;
    private ulong interactId;

    /// <summary>The target that skills keep going to, or null.</summary>
    internal IGameObject? Locked => Find(lockedId);

    /// <summary>The enemy at the crosshair, or null.</summary>
    internal IGameObject? Enemy => Find(enemyId);

    /// <summary>What the interact key would use, or null.</summary>
    internal IGameObject? Interactable => Find(interactId);

    /// <summary>Looks at what the crosshair is on. Call every frame while action combat is on.</summary>
    internal void Update()
    {
        if (lockedId != 0 && !CanLock(Locked)) lockedId = 0;

        if (DateTime.UtcNow < nextLook) return;

        // After a pause, for example for an open window, the time away starts again.
        if (DateTime.UtcNow - nextLook > UntargetDelay) lastAimed = DateTime.UtcNow;
        nextLook = DateTime.UtcNow + LookInterval;
        enemyId = tabnado.FindEnemy();
        interactId = FindInteractable()?.GameObjectId ?? 0;
        if (enemyId != skippedId) skippedId = 0;

        if (Enemy is { } enemy)
        {
            lastAimed = DateTime.UtcNow;
            if (config.TargetByLooking && lockedId == 0 && skippedId == 0) SetTarget(enemy);
        }
        else if (config.UntargetWhenAimingAway)
        {
            UntargetEnemy();
        }
    }

    /// <summary>Drops the target and the lock at once, whoever the target is.</summary>
    internal void Untarget()
    {
        lockedId = 0;
        Service.Targets.Target = null;
        Service.Targets.SoftTarget = null;

        // Otherwise looking at the same enemy would target it again right away.
        skippedId = enemyId;
    }

    /// <summary>
    /// Lets go of an enemy once the crosshair has been on nobody for a moment, so passing behind a tree does not count.
    /// Allies stay targeted, because they are not chosen with the crosshair. So does an enemy locked with the lock key,
    /// but not one that was only locked by attacking it.
    /// </summary>
    private void UntargetEnemy()
    {
        if (!tabnado.Available || DateTime.UtcNow - lastAimed < UntargetDelay) return;
        if (lockedId != 0 && !lockedByAttack) return;

        lockedId = 0;
        if (Service.Targets.Target is { } target && IsHostile(target)) Service.Targets.Target = null;
        if (Service.Targets.SoftTarget is { } soft && IsHostile(soft)) Service.Targets.SoftTarget = null;
    }

    /// <summary>Forgets everything, for when action combat ends.</summary>
    internal void Reset()
    {
        lockedId = enemyId = interactId = skippedId = 0;
        lastAimed = DateTime.UtcNow;
    }

    /// <summary>Uses a slot on the right target.</summary>
    /// <param name="slot">The slot to use, or null for a mouse button without one, which then only targets.</param>
    internal bool Use(SlotRef? slot, VirtualKey key) => Use(slot, key, slots.Use);

    /// <summary>Uses a slot chosen on the wheel. Its bar may be hidden.</summary>
    internal void UseFromWheel(SlotRef slot)
    {
        Use(slot, VirtualKey.NO_KEY, chosen =>
        {
            slots.UseOwn(chosen);
            return true;
        });
    }

    private bool Use(SlotRef? slot, VirtualKey key, Func<SlotRef, bool> run)
    {
        var before = Service.Targets.Target;
        var action = slot is { } s ? GetAction(s) : null;
        var isMouse = key is VirtualKey.LBUTTON or VirtualKey.RBUTTON;
        if (WantsEnemy(action, isMouse)) TargetEnemy(isMouse ? key : null);

        var used = slot is { } filled && run(filled);
        if (used && config.GroundAtCrosshair) PlaceGroundSkill();

        // The skill already has its target, so the ally can be selected again for the next heal.
        if (config.KeepAlly && action is { CanTargetHostile: true } && before != null && Allies().Any(a => a.GameObjectId == before.GameObjectId))
            Service.Targets.Target = before;
        return used;
    }

    /// <summary>Puts a ground skill that waits for a place where the crosshair is. True when there was one.</summary>
    internal static bool PlaceGroundSkill()
    {
        var manager = ActionManager.Instance();
        if (manager == null || manager->AreaTargetingActionId == 0) return false;

        // The game's cursor is held at the crosshair.
        manager->AreaTargetingExecuteAtCursor = true;
        return true;
    }

    internal void ToggleLock()
    {
        var aimed = CanLock(Enemy) ? Enemy : null;
        if (lockedId != 0 && (!config.LockSwitches || aimed == null || aimed.GameObjectId == lockedId))
        {
            lockedId = 0;
            return;
        }

        var target = aimed ?? (CanLock(Service.Targets.Target) && IsHostile(Service.Targets.Target!) ? Service.Targets.Target : null);
        if (target != null) Lock(target);
    }

    /// <summary>Moves the lock to the next enemy on screen, going right or left.</summary>
    internal void CycleLock(int step)
    {
        var enemies = new List<(IGameObject Enemy, float X)>();
        foreach (var candidate in Service.Objects)
        {
            if (CanLock(candidate) && IsHostile(candidate) && Service.GameGui.WorldToScreen(candidate.Position, out var screen, out var inView) && inView)
                enemies.Add((candidate, screen.X));
        }

        var current = lockedId != 0 ? lockedId : Service.Targets.Target?.GameObjectId ?? 0;
        if (Next(enemies.OrderBy(e => e.X).Select(e => e.Enemy.GameObjectId).ToList(), current, step) is { } next && Find(next) is { } enemy)
            Lock(enemy);
    }

    internal void CycleAlly(int step)
    {
        var allies = Allies().ToList();
        if (Next(allies.ConvertAll(a => a.GameObjectId), Service.Targets.Target?.GameObjectId ?? 0, step) is { } next)
            Service.Targets.Target = allies.First(a => a.GameObjectId == next);
    }

    internal void Interact()
    {
        if (Interactable is { } thing) TargetSystem.Instance()->InteractWithObject((GameObject*)thing.Address);
    }

    /// <summary>The entry after the current one, going around at the ends. Starts at an end when the current one is not listed.</summary>
    internal static ulong? Next(List<ulong> ids, ulong current, int step)
    {
        if (ids.Count == 0) return null;
        var index = ids.IndexOf(current);
        if (index < 0) return step > 0 ? ids[0] : ids[^1];
        return ids[(index + step + ids.Count) % ids.Count];
    }

    private void TargetEnemy(VirtualKey? mouse)
    {
        // Attacking someone else moves a lock that came from an attack. A lock from the lock key holds.
        if (Locked is { } locked && !(lockedByAttack && Find(tabnado.FindEnemy()) != null))
        {
            SetTarget(locked);
            return;
        }

        var found = false;
        if (mouse is { } button)
        {
            found = tabnado.Target(button == VirtualKey.LBUTTON ? 1 : 2);
        }
        else if (Find(tabnado.FindEnemy()) is { } enemy)
        {
            SetTarget(enemy);
            found = true;
        }

        if (!found) return;
        skippedId = 0;
        if (config.AutoLock && Service.Targets.Target is { } target && CanLock(target) && IsHostile(target))
        {
            lockedId = target.GameObjectId;
            lockedByAttack = true;
        }
    }

    /// <summary>Skills that only work on friends must not lose their target to an enemy.</summary>
    private bool WantsEnemy(Action? action, bool isMouse)
    {
        if (action is { } a)
            return a.CanTargetHostile ? isMouse || config.KeysTarget : isMouse && !a.CanTargetParty && !a.CanTargetAlly && !a.CanTargetAlliance;
        return isMouse;
    }

    private Action? GetAction(SlotRef slot)
    {
        uint id = 0;
        if (slot.IsCross)
        {
            var cross = CrossSlots.GetSlot(slot.Index);
            if (cross != null && cross->CommandType == HotbarSlotType.Action) id = cross->CommandId;
        }
        else if (slots.GetContent(slot) is { Type: HotbarSlotType.Action } content)
        {
            id = content.Id;
        }

        return id == 0 ? null : Service.Data.GetExcelSheet<Action>().GetRowOrDefault(ActionManager.Instance()->GetAdjustedActionId(id));
    }

    private void Lock(IGameObject target)
    {
        lockedId = target.GameObjectId;
        lockedByAttack = false;
        skippedId = 0;
        SetTarget(target);
    }

    private static void SetTarget(IGameObject target)
    {
        if (Service.Targets.Target?.Address != target.Address) Service.Targets.Target = target;
    }

    /// <summary>The party in order, then trust members, the chocobo and the pet.</summary>
    private static IEnumerable<IGameObject> Allies()
    {
        var self = Service.Objects.LocalPlayer?.GameObjectId;
        return Service.Party.Select(m => m.GameObject)
            .Concat(Service.Buddies.Select(b => b.GameObject))
            .Append(Service.Buddies.CompanionBuddy?.GameObject)
            .Append(Service.Buddies.PetBuddy?.GameObject)
            .OfType<IGameObject>()
            .Where(o => o.GameObjectId != self && o.IsTargetable)
            .DistinctBy(o => o.GameObjectId);
    }

    private IGameObject? FindInteractable()
    {
        if (Service.Objects.LocalPlayer is not { } player) return null;
        var size = ImGuiHelpers.MainViewport.Size;
        var aim = tabnado.AimPoint + ImGuiHelpers.MainViewport.Pos;

        IGameObject? best = null;
        var bestDistance = size.Y * InteractRadius;
        foreach (var thing in Service.Objects)
        {
            if (thing.ObjectKind is not (ObjectKind.EventNpc or ObjectKind.EventObj or ObjectKind.Treasure or ObjectKind.Aetheryte
                    or ObjectKind.GatheringPoint or ObjectKind.HousingEventObject or ObjectKind.ReactionEventObject)
                || !thing.IsTargetable || Vector3.Distance(thing.Position, player.Position) > InteractRange) continue;

            // People are aimed at by the chest, not the feet.
            var middle = thing.Position + new Vector3(0, thing.ObjectKind == ObjectKind.EventNpc ? 1 : 0.3f, 0);
            if (!Service.GameGui.WorldToScreen(middle, out var screen, out var inView) || !inView) continue;
            var distance = Vector2.Distance(screen, aim);
            if (distance >= bestDistance) continue;
            best = thing;
            bestDistance = distance;
        }

        return best;
    }

    private static bool CanLock(IGameObject? target)
        => target is ICharacter { IsDead: false, IsTargetable: true }
           && Service.Objects.LocalPlayer is { } player
           && Vector3.Distance(target.Position, player.Position) <= LockRange;

    /// <summary>
    /// Whether the player can attack it. The game's hostile flag alone is not enough: enemies that have not noticed
    /// anyone yet, and training dummies, can be neutral.
    /// </summary>
    private static bool IsHostile(IGameObject target)
    {
        if (target is not ICharacter) return false;
        var character = (Character*)target.Address;
        return character->IsHostile
               || character->Battalion == NeutralBattalion
               || ActionManager.CanUseActionOnTarget(AutoAttack, (GameObject*)target.Address);
    }

    private static IGameObject? Find(ulong id) => id == 0 ? null : Service.Objects.SearchById(id);
}
