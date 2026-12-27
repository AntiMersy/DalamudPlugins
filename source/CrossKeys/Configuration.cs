using System.Collections.Generic;
using System.Linq;
using Dalamud.Configuration;
using Dalamud.Game.ClientState.Keys;

namespace CrossKeys;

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

    /// <summary>Set while action combat has changed the game's movement setting, so it is put back even after a crash.</summary>
    public bool RestoreStandardMovement { get; set; }

    /// <summary>Keys for the game's cross hotbars, by slot number. See <see cref="CrossSlots"/>.</summary>
    public Dictionary<int, KeyBind> Binds { get; set; } = [];

    public List<CustomBar> Bars { get; set; } = [];
    public int NextBarId { get; set; } = 1;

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
