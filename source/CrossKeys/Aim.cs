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
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;
using Action = Lumina.Excel.Sheets.Action;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace CrossKeys;

/// <summary>Chooses targets in action combat: what the crosshair is on, the locked target, allies and things to interact with.</summary>
internal sealed unsafe class Aim(Configuration config, BarSlots slots, TabnadoLink tabnado, Support support)
{
    private const byte NeutralBattalion = 4;
    private const uint AutoAttack = 7;
    private const float LockRange = 50;
    private const float InteractRange = 12;
    private const float InteractRadius = 0.12f;
    private const uint AutoAttackCommand = 1;
    private const float AllyRange = 30;
    private const float AllyHeight = 1.8f;

    /// <summary>How far beside an ally still counts, as a part of their height on screen, and the least in pixels.</summary>
    private const float AllyWidth = 0.2f;

    private const float AllyLeeway = 30;
    private static readonly TimeSpan LookInterval = TimeSpan.FromMilliseconds(100);

    private static readonly TimeSpan MenuDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan UntargetDelay = TimeSpan.FromMilliseconds(300);

    private DateTime nextLook;
    private DateTime lastAimed;
    private ulong lockedId;
    private bool lockedByAttack;
    private ulong skippedId;
    private ulong enemyId;
    private ulong interactId;
    private ulong allyId;
    private ulong lockedAllyId;
    private DateTime allySince;

    /// <summary>When a skill was last used, for the crosshair's kick.</summary>
    internal DateTime LastUse { get; private set; }

    /// <summary>True while the self cast key is held.</summary>
    internal bool SelfCast { get; set; }

    /// <summary>The player or party member at the crosshair, or null.</summary>
    internal ICharacter? Ally => Find(allyId) as ICharacter;

    /// <summary>The ally that support mode keeps healing, or null.</summary>
    internal ICharacter? LockedAlly => Find(lockedAllyId) as ICharacter;

    /// <summary>A player whose menu can be opened. They have to be aimed at for a moment, so passing by does not count.</summary>
    internal ICharacter? PlayerWithMenu
        => config.PlayerMenu && DateTime.UtcNow - allySince > MenuDelay && Ally is { ObjectKind: ObjectKind.Pc } player ? player : null;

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
        if (lockedAllyId != 0 && (!support.On || !CanLock(LockedAlly))) lockedAllyId = 0;

        if (DateTime.UtcNow < nextLook) return;

        // After a pause, for example for an open window, the time away starts again.
        if (DateTime.UtcNow - nextLook > UntargetDelay) lastAimed = DateTime.UtcNow;
        nextLook = DateTime.UtcNow + LookInterval;
        enemyId = tabnado.FindEnemy();
        interactId = FindInteractable()?.GameObjectId ?? 0;
        var ally = FindAlly();
        if (ally != allyId) allySince = DateTime.UtcNow;
        allyId = ally;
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
        lockedId = lockedAllyId = 0;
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
        lockedId = enemyId = interactId = skippedId = allyId = lockedAllyId = 0;
        lastAimed = DateTime.UtcNow;
    }

    /// <summary>Uses a slot on the right target.</summary>
    /// <param name="slot">The slot to use, or null for a mouse button without one, which then only targets.</param>
    internal bool Use(SlotRef? slot, VirtualKey key)
    {
        var used = Choose(slot, key);
        if (used) LastUse = DateTime.UtcNow;
        return used;
    }

    private bool Choose(SlotRef? slot, VirtualKey key)
    {
        var id = slot is { } s ? GetActionId(s) : 0;
        if (slot is { } plain && HasRule(config.SkipAiming, id)) return slots.Use(plain);

        var before = Service.Targets.Target;
        var action = GetAction(id);
        if (IsFriendly(action) && FriendFor(id) is { } friend)
        {
            if (config.AutoLockAlly && support.On && IsAlly(friend)) lockedAllyId = friend.GameObjectId;
            UseOn(id, friend);
            return true;
        }

        var isMouse = key is VirtualKey.LBUTTON or VirtualKey.RBUTTON;
        if (WantsEnemy(slot, action, isMouse)) TargetEnemy(isMouse ? key : null);

        var used = slot is { } filled && slots.Use(filled);
        if (used && config.GroundAtCrosshair && !HasRule(config.PlaceByHand, id)) PlaceGroundSkill();
        if (used && config.StartAutoAttack && action is { CanTargetHostile: true }) StartAutoAttack();

        // The skill already has its target, so the ally can be selected again for the next heal.
        if (config.KeepAlly && action is { CanTargetHostile: true } && before != null && IsAlly(before))
            Service.Targets.Target = before;
        return used;
    }

    /// <summary>Uses a skill on someone without changing the target.</summary>
    internal void UseOn(uint id, IGameObject target)
    {
        var manager = ActionManager.Instance();
        manager->UseAction(ActionType.Action, manager->GetAdjustedActionId(id), target.GameObjectId);
        LastUse = DateTime.UtcNow;
    }

    /// <summary>Uses a skill on the targeted ally if that is wanted and there is one, otherwise on the player.</summary>
    internal void UseOnFriend(uint id, bool onTarget)
    {
        var target = onTarget && Service.Targets.Target is { } ally && CanUseOn(id, ally) ? ally : Service.Objects.LocalPlayer;
        if (target != null) UseOn(id, target);
    }

    /// <summary>Who a friendly skill goes to, or null to leave it to the game.</summary>
    private IGameObject? FriendFor(uint id)
    {
        if (SelfCast) return Service.Objects.LocalPlayer;
        if (!support.On) return null;
        var target = Service.Targets.Target;
        IGameObject?[] order = config.CrosshairAllyFirst ? [LockedAlly, Ally, target] : [LockedAlly, target, Ally];
        return order.FirstOrDefault(o => o != null && !IsHostile(o) && CanUseOn(id, o));
    }

    private static bool CanUseOn(uint id, IGameObject target)
        => ActionManager.CanUseActionOnTarget(ActionManager.Instance()->GetAdjustedActionId(id), (GameObject*)target.Address);

    internal static bool IsFriendly(Action? action)
        => action is { CanTargetHostile: false, TargetArea: false } a && (a.CanTargetParty || a.CanTargetAlly || a.CanTargetAlliance);

    /// <summary>Whether a list of skills has this one, also when it now shows as an upgraded skill.</summary>
    internal static bool HasRule(HashSet<uint> rules, uint id)
        => id != 0 && rules.Count > 0 && (rules.Contains(id) || rules.Contains(ActionManager.Instance()->GetAdjustedActionId(id)));

    /// <summary>Targets the enemy at the crosshair, and attacks it if asked to.</summary>
    internal void TargetAtCrosshair(bool attack)
    {
        TargetEnemy(null);
        if (attack) StartAutoAttack();
    }

    private static void StartAutoAttack()
    {
        if (Weapon.IsAutoAttacking || Service.Targets.Target is not { } target || !IsHostile(target)) return;
        ActionManager.Instance()->UseAction(ActionType.GeneralAction, AutoAttackCommand, target.GameObjectId);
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
        PlayLockSound();
        if (support.On && (lockedAllyId != 0 || Ally != null))
        {
            var ally = allyId;
            lockedAllyId = lockedAllyId == 0 || (config.LockSwitches && ally != 0 && ally != lockedAllyId) ? ally : 0;
            return;
        }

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
        PlayLockSound();
        if (support.On)
        {
            var allies = Allies(config.CycleSelf).ToList();
            if (Next(allies.ConvertAll(a => a.GameObjectId), lockedAllyId, step) is { } friend) lockedAllyId = friend;
            return;
        }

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
        var allies = Allies(config.CycleSelf).ToList();
        if (Next(allies.ConvertAll(a => a.GameObjectId), Service.Targets.Target?.GameObjectId ?? 0, step) is not { } next) return;
        if (config.SoundForAlly) Sound.Play(config.SoundNumber);
        Service.Targets.Target = allies.First(a => a.GameObjectId == next);
    }

    internal void Interact()
    {
        var thing = Interactable ?? (config.InteractFallback ? Service.Targets.Target : null);
        if (thing != null) TargetSystem.Instance()->InteractWithObject((GameObject*)thing.Address);
    }

    /// <summary>Opens the menu of the player at the crosshair, the same one as a right click on them.</summary>
    internal void OpenPlayerMenu()
    {
        if (PlayerWithMenu is not { } player) return;
        var hud = AgentHUD.Instance();
        if (hud != null) hud->OpenContextMenuFromTarget((GameObject*)player.Address);
    }

    private void PlayLockSound()
    {
        if (config.SoundForLock) Sound.Play(config.SoundNumber);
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
    private bool WantsEnemy(SlotRef? slot, Action? action, bool isMouse)
    {
        if (!isMouse && config.MacrosTarget && slot is { IsCross: false } s && slots.GetContent(s) is { Type: HotbarSlotType.Macro }) return true;
        if (action is { } a)
            return a.CanTargetHostile ? isMouse || config.KeysTarget : isMouse && !a.CanTargetParty && !a.CanTargetAlly && !a.CanTargetAlliance;
        return isMouse;
    }

    /// <summary>The action in a slot as it was put there, or 0 for anything else.</summary>
    internal uint GetActionId(SlotRef slot)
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

        return id;
    }

    private static Action? GetAction(uint id)
    {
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
    internal IEnumerable<IGameObject> Allies(bool withSelf)
    {
        var self = Service.Objects.LocalPlayer;
        var allies = Service.Party.Select(m => m.GameObject).Concat(Service.Buddies.Select(b => b.GameObject));
        if (withSelf) allies = allies.Prepend(self);
        if (config.CyclePets) allies = allies.Append(Service.Buddies.CompanionBuddy?.GameObject).Append(Service.Buddies.PetBuddy?.GameObject);
        return allies.OfType<IGameObject>()
            .Where(o => (withSelf || o.GameObjectId != self?.GameObjectId) && o.IsTargetable)
            .DistinctBy(o => o.GameObjectId);
    }

    internal bool IsAlly(IGameObject target) => Allies(true).Any(a => a.GameObjectId == target.GameObjectId);

    /// <summary>The player or ally whose body on screen is closest to the crosshair, or 0.</summary>
    private ulong FindAlly()
    {
        if (Service.Objects.LocalPlayer is not { } self) return 0;
        var aim = tabnado.AimPoint + ImGuiHelpers.MainViewport.Pos;
        var allies = Allies(false).Select(a => a.GameObjectId).ToHashSet();
        ulong best = 0;
        var bestDistance = float.MaxValue;
        foreach (var thing in Service.Objects)
        {
            if (thing.ObjectKind != ObjectKind.Pc && !allies.Contains(thing.GameObjectId)) continue;
            if (thing.GameObjectId == self.GameObjectId || !thing.IsTargetable || Vector3.Distance(thing.Position, self.Position) > AllyRange) continue;
            if (!Service.GameGui.WorldToScreen(thing.Position, out var feet, out _)
                || !Service.GameGui.WorldToScreen(thing.Position + new Vector3(0, AllyHeight, 0), out var head, out var inView) || !inView) continue;
            var room = Math.Max(AllyLeeway * ImGuiHelpers.GlobalScale, Vector2.Distance(feet, head) * AllyWidth);
            var distance = DistanceToLine(aim, feet, head);
            if (distance > room || distance >= bestDistance) continue;
            best = thing.GameObjectId;
            bestDistance = distance;
        }

        return best;
    }

    internal static float DistanceToLine(Vector2 point, Vector2 from, Vector2 to)
    {
        var line = to - from;
        var part = line == Vector2.Zero ? 0 : Math.Clamp(Vector2.Dot(point - from, line) / line.LengthSquared(), 0, 1);
        return Vector2.Distance(point, from + (line * part));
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
                || !(thing.ObjectKind == ObjectKind.EventNpc ? config.InteractWithPeople : config.InteractWithObjects)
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
