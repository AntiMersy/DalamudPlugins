using System.Collections.Generic;
using System.Linq;
using Dalamud.Configuration;
using Dalamud.Game.ClientState.Keys;

namespace CrossKeys;

/// <summary>Whether action combat is on after logging in. The names are saved, so keep them.</summary>
public enum StartState
{
    Off,
    On,
    AsLeft,
}

public sealed record ClickAction(KeyBind Bind, CombatKey Key);

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool Enabled { get; set; } = true;

    /// <summary>Hide a bound key from the game, so it does not also use a normal hotbar slot.</summary>
    public bool BlockGameKeys { get; set; } = true;

    public bool ShowLabels { get; set; } = true;
    public bool FlashSlots { get; set; } = true;
    public bool ShowGlobalCooldownSeconds { get; set; } = true;

    public bool ActionModeEnabled { get; set; } = true;
    public VirtualKey ActionModeKey { get; set; } = VirtualKey.CONTROL;
    public bool ActionModeHold { get; set; }
    public float ActionModeSensitivity { get; set; } = 1;
    public bool ActionModeInvertX { get; set; }
    public bool ActionModeInvertY { get; set; }
    public bool ActionModeDot { get; set; } = true;
    public bool ActionModeLegacyMovement { get; set; } = true;

    /// <summary>In tapping mode, holding the key gives the mouse back until it is let go.</summary>
    public bool HoldFreesMouse { get; set; } = true;

    public bool FreeMouseForWindows { get; set; } = true;

    /// <summary>Names of game windows that can stay open during action combat.</summary>
    public List<string> IgnoredWindows { get; set; } = [];

    public Dictionary<CombatKey, KeyBind> CombatKeys { get; set; } = [];

    /// <summary>Mouse buttons that do one of the things a key can do, instead of using a slot.</summary>
    public List<ClickAction> Clicks { get; set; } = [];

    /// <summary>Attacks on keyboard keys go to the enemy at the crosshair too, not only those on mouse buttons.</summary>
    public bool KeysTarget { get; set; } = true;

    public bool TargetByLooking { get; set; }
    public bool UntargetWhenAimingAway { get; set; } = true;
    public bool AutoLock { get; set; }

    /// <summary>The lock key moves the lock to another enemy at the crosshair instead of removing it.</summary>
    public bool LockSwitches { get; set; }

    public bool LockTurnsCamera { get; set; }
    public bool KeepAlly { get; set; }
    public bool GroundAtCrosshair { get; set; } = true;
    public float CrosshairSize { get; set; } = 16;
    public bool ShowCastRing { get; set; } = true;
    public bool ShowInteractName { get; set; } = true;
    public bool DarkEdges { get; set; }

    /// <summary>The bar shown as a wheel, or 0 for none.</summary>
    public int WheelBar { get; set; }

    /// <summary>More bars that can be shown as wheels, after <see cref="WheelBar"/>.</summary>
    public List<int> ExtraWheels { get; set; } = [];

    /// <summary>Slots below each other share one part of the wheel.</summary>
    public bool WheelRows { get; set; }

    public float WheelScale { get; set; } = 1;

    /// <summary>Friendly skills that open the party wheel, by action.</summary>
    public HashSet<uint> PartyWheelSkills { get; set; } = [];

    /// <summary>Skills that keep the target the game would give them, by action.</summary>
    public HashSet<uint> SkipAiming { get; set; } = [];

    /// <summary>Ground skills that are placed with a second press, by action.</summary>
    public HashSet<uint> PlaceByHand { get; set; } = [];

    public bool MacrosTarget { get; set; }
    public bool StartAutoAttack { get; set; }
    public bool OutlineTarget { get; set; }

    /// <summary>The bar whose place <see cref="SupportBar"/> takes in support mode, or 0 for none.</summary>
    public int SupportReplaces { get; set; }

    public int SupportBar { get; set; }

    /// <summary>In support mode the ally at the crosshair comes before the targeted one.</summary>
    public bool CrosshairAllyFirst { get; set; }

    public bool AutoLockAlly { get; set; }
    public bool CycleSelf { get; set; }
    public bool CyclePets { get; set; } = true;
    public bool ShowAllyPanel { get; set; } = true;
    public PanelSide AllyPanelSide { get; set; } = PanelSide.Left;
    public HintTime SkillHint { get; set; }
    public PanelSide HintSide { get; set; } = PanelSide.Right;
    public float PanelDistance { get; set; } = 70;
    public float PanelScale { get; set; } = 1;

    public bool InteractWithPeople { get; set; } = true;
    public bool InteractWithObjects { get; set; } = true;
    public bool InteractFallback { get; set; }
    public bool PlayerMenu { get; set; } = true;

    /// <summary>How the crosshair looks, where the player changed it.</summary>
    public Dictionary<Aimed, CrosshairLook> Looks { get; set; } = [];

    public float CrosshairOpacity { get; set; } = 1;
    public bool CrosshairKick { get; set; } = true;

    /// <summary>In these situations the crosshair has <see cref="SituationShape"/> instead of its usual shape.</summary>
    public List<Situation> ShapeWhile { get; set; } = [];

    public CrosshairShape SituationShape { get; set; } = CrosshairShape.Circle;

    /// <summary>When the screen edges are dark. Empty means while action combat is on.</summary>
    public List<Situation> EdgesWhile { get; set; } = [];

    public bool EdgesNeedAll { get; set; }

    /// <summary>To the right in meters, or to the left when negative.</summary>
    public float ShoulderOffset { get; set; }

    public bool ShoulderAlways { get; set; }

    /// <summary>The closest the camera comes in action combat, or 0 for the game's own limit.</summary>
    public float MinZoom { get; set; }

    public List<Situation> TurnOnWhile { get; set; } = [];
    public List<Situation> TurnOffWhile { get; set; } = [];
    public StartState StartState { get; set; }
    public bool WasOn { get; set; }
    public bool WeaponFollowsMode { get; set; }
    public bool CloseWindowsWithMode { get; set; }
    public bool PulseCursor { get; set; }

    public bool SoundForMode { get; set; }
    public bool SoundForLock { get; set; }
    public bool SoundForAlly { get; set; }
    public bool SoundForWheel { get; set; }
    public int SoundNumber { get; set; } = 1;

    public bool GuideSeen { get; set; }

    /// <summary>Set while action combat has changed the game's movement setting, so it is put back even after a crash.</summary>
    public bool RestoreStandardMovement { get; set; }

    /// <summary>Keys for the game's cross hotbars, by slot number. See <see cref="CrossSlots"/>.</summary>
    public Dictionary<int, KeyBind> Binds { get; set; } = [];

    public List<CustomBar> Bars { get; set; } = [];
    public int NextBarId { get; set; } = 1;

    internal CrosshairLook LookFor(Aimed aimed) => Looks.GetValueOrDefault(aimed) ?? CrosshairLook.Default(aimed);

    /// <summary>Puts every setting back to how it starts, except keys, hotbars and what must be undone in the game.</summary>
    internal void ResetSettings()
    {
        string[] kept = [nameof(Version), nameof(Binds), nameof(Bars), nameof(NextBarId), nameof(CombatKeys), nameof(Clicks), nameof(RestoreStandardMovement), nameof(GuideSeen)];
        var fresh = new Configuration();
        foreach (var property in typeof(Configuration).GetProperties().Where(p => p.CanWrite && !kept.Contains(p.Name)))
            property.SetValue(this, property.GetValue(fresh));
        Save();
    }

    internal CustomBar? GetBar(int id) => Bars.FirstOrDefault(b => b.Id == id);

    internal CustomBar AddBar()
    {
        var bar = new CustomBar { Id = NextBarId++ };
        bar.Name = $"Hotbar {bar.Id}";
        bar.Position += new System.Numerics.Vector2(0, 60 * (Bars.Count % 8));
        Bars.Add(bar);
        Save();
        return bar;
    }

    internal CombatKey? FindCombatKey(KeyBind bind)
    {
        foreach (var (key, keyBind) in CombatKeys)
        {
            if (keyBind == bind) return key;
        }

        return null;
    }

    internal CombatKey? FindClick(KeyBind bind) => Clicks.Find(c => c.Bind == bind)?.Key;

    /// <summary>Gives a mouse button something to do. It gives up its slot, because it can only do one thing.</summary>
    internal void SetClick(KeyBind bind, CombatKey? key)
    {
        Clicks.RemoveAll(c => c.Bind == bind);
        if (key is { } chosen)
        {
            if (FindSlot(bind) is { } slot) KeysOf(slot.Bar)?.Remove(slot.Index);
            Clicks.Add(new ClickAction(bind, chosen));
        }

        Save();
    }

    /// <summary>Gives a combat key its bind and takes that bind off any other combat key.</summary>
    internal void SetCombatKey(CombatKey key, KeyBind bind)
    {
        if (FindCombatKey(bind) is { } other) CombatKeys.Remove(other);
        CombatKeys[key] = bind;
        Save();
    }

    internal string SlotName(SlotRef slot)
        => slot.IsCross ? CrossSlots.Name(slot.Index) : $"{GetBar(slot.Bar)?.Name} slot {slot.Index + 1}";

    internal KeyBind? GetBind(SlotRef slot) => KeysOf(slot.Bar)?.GetValueOrDefault(slot.Index);

    /// <summary>Finds the slot a key press belongs to. Keys of bars that are turned off are ignored.</summary>
    internal SlotRef? FindSlot(KeyBind bind)
    {
        foreach (var (slot, slotBind) in Binds)
        {
            if (slotBind == bind) return SlotRef.Cross(slot);
        }

        foreach (var bar in Bars.Where(b => b.Enabled))
        {
            foreach (var (index, slotBind) in bar.Keys)
            {
                if (index < bar.SlotCount && slotBind == bind) return new SlotRef(bar.Id, index);
            }
        }

        return null;
    }

    /// <summary>Binds a key to a slot. A key works on one slot only, so any other slot loses it.</summary>
    /// <returns>The slot that lost the key, or null.</returns>
    internal SlotRef? SetBind(SlotRef slot, KeyBind bind)
    {
        if (KeysOf(slot.Bar) is not { } keys) return null;

        SlotRef? previous = null;
        foreach (var bar in Bars.Select(b => b.Id).Prepend(0))
        {
            var others = KeysOf(bar)!;
            foreach (var index in others.Where(b => b.Value == bind).Select(b => b.Key).ToList())
            {
                if (new SlotRef(bar, index) == slot) continue;
                others.Remove(index);
                previous = new SlotRef(bar, index);
            }
        }

        keys[slot.Index] = bind;
        Save();
        return previous;
    }

    internal void ClearBind(SlotRef slot)
    {
        if (KeysOf(slot.Bar)?.Remove(slot.Index) == true) Save();
    }

    internal void Save() => Service.PluginInterface.SavePluginConfig(this);

    private Dictionary<int, KeyBind>? KeysOf(int bar) => bar == 0 ? Binds : GetBar(bar)?.Keys;
}
