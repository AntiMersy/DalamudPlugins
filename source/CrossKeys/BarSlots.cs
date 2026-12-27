using System;
using System.Collections.Generic;

namespace CrossKeys;

/// <summary>Keeps the game side of every filled slot on the player's own bars.</summary>
internal sealed class BarSlots(Configuration config) : IDisposable
{
    private readonly Dictionary<SlotRef, LiveSlot> live = [];

    internal static uint CurrentJob => Service.PlayerState.IsLoaded ? Service.PlayerState.ClassJob.RowId : 0;

    /// <summary>Returns the slot as it is set up now, or null when it is empty.</summary>
    internal LiveSlot? Get(SlotRef slot)
    {
        var bar = config.GetBar(slot.Bar);
        var content = bar != null && slot.Index < bar.SlotCount ? bar.GetContent(slot.Index, CurrentJob) : null;

        if (live.TryGetValue(slot, out var current))
        {
            if (current.Content == content) return current;
            current.Dispose();
            live.Remove(slot);
        }

        return content == null ? null : live[slot] = new LiveSlot(content);
    }

    internal SlotContent? GetContent(SlotRef slot) => config.GetBar(slot.Bar)?.GetContent(slot.Index, CurrentJob);

    internal void SetContent(SlotRef slot, SlotContent? content)
    {
        config.GetBar(slot.Bar)?.SetContent(slot.Index, CurrentJob, content);
        config.Save();
    }

    internal void Swap(SlotRef a, SlotRef b)
    {
        var first = GetContent(a);
        SetContent(a, GetContent(b));
        SetContent(b, first);
    }

    /// <summary>Uses a slot once. False when that bar is not available, so the key can be left to the game.</summary>
    internal bool Use(SlotRef slot)
    {
        if (slot.IsCross) return CrossSlots.Use(slot.Index, config.FlashSlots);
        if (config.GetBar(slot.Bar) is not { Enabled: true }) return false;
        UseOwn(slot);
        return true;
    }

    /// <summary>Uses a slot on one of the player's own bars, also when that bar is hidden.</summary>
    internal void UseOwn(SlotRef slot) => Get(slot)?.Use(config.FlashSlots);

    public void Dispose()
    {
        foreach (var slot in live.Values) slot.Dispose();
        live.Clear();
    }
}
