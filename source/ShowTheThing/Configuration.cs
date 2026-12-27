using System.Collections.Generic;
using Dalamud.Configuration;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace ShowTheThing;

/// <summary>The icons that were chosen for one thing.</summary>
public sealed class IconRule
{
    public HotbarSlotType Type { get; set; }
    public uint Id { get; set; }

    /// <summary>The name when the icon was chosen, for the list in the settings.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The icon it normally has, for the list in the settings.</summary>
    public uint OwnIcon { get; set; }

    /// <summary>The icon to show instead, or 0 to keep its own.</summary>
    public uint Icon { get; set; }

    /// <summary>The small icon in the corner. Null leaves it to the plugin and 0 shows none.</summary>
    public uint? CornerIcon { get; set; }

    internal Thing Thing => new(Type, Id);
}

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool Enabled { get; set; } = true;
    public List<IconRule> Rules { get; set; } = [];

    /// <summary>Potions show the status effect that they remove.</summary>
    public bool ShowCures { get; set; } = true;

    public Corner Corner { get; set; } = Corner.TopRight;

    /// <summary>The height of the corner icon, as a part of the slot.</summary>
    public float CornerSize { get; set; } = 0.55f;

    internal void Save() => Service.PluginInterface.SavePluginConfig(this);
}
