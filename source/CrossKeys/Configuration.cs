using System.Collections.Generic;
using System.Linq;
using Dalamud.Configuration;

namespace CrossKeys;

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool Enabled { get; set; } = true;

    /// <summary>Hide a bound key from the game, so it does not also use a normal hotbar slot.</summary>
    public bool BlockGameKeys { get; set; } = true;

    public bool ShowLabels { get; set; } = true;
    public bool FlashSlots { get; set; } = true;

    /// <summary>Bindings by slot number, see <see cref="CrossSlots"/>.</summary>
    public Dictionary<int, KeyBind> Binds { get; set; } = [];

    /// <summary>Binds a key to a slot. A key works on one slot only, so any other slot loses it.</summary>
    /// <returns>The slot that lost the key, or null.</returns>
    public int? SetBind(int slot, KeyBind bind)
    {
        int? previous = null;
        foreach (var other in Binds.Where(b => b.Key != slot && b.Value == bind).Select(b => b.Key).ToList())
        {
            Binds.Remove(other);
            previous = other;
        }

        Binds[slot] = bind;
        Save();
        return previous;
    }

    public void ClearBind(int slot)
    {
        if (Binds.Remove(slot)) Save();
    }

    public void Save() => Service.PluginInterface.SavePluginConfig(this);
}
