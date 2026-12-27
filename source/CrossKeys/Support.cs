namespace CrossKeys;

/// <summary>
/// Support mode: friendly skills go to the ally at the crosshair, and one hotbar can stand in for another.
/// </summary>
internal sealed class Support(Configuration config)
{
    internal bool On { get; private set; }

    internal void Toggle()
    {
        On = !On;
        if (config.SoundForMode) Sound.Play(config.SoundNumber);
    }

    /// <summary>The slot whose contents count now. The keys stay the ones of the hotbar on screen.</summary>
    internal SlotRef Map(SlotRef slot)
    {
        if (!On || slot.IsCross || slot.Bar != config.SupportReplaces) return slot;
        return config.GetBar(config.SupportBar) is { } bar && slot.Index < bar.SlotCount ? new SlotRef(bar.Id, slot.Index) : slot;
    }
}
