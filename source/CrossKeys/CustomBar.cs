using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace CrossKeys;

/// <summary>What a slot does, in the game's own terms.</summary>
public sealed record SlotContent(RaptureHotbarModule.HotbarSlotType Type, uint Id);

/// <summary>A hotbar the player made.</summary>
public sealed class CustomBar
{
    public const int MaxColumns = 24;
    public const int MaxRows = 12;

    /// <summary>The key in <see cref="Contents"/> for contents that are the same on every job.</summary>
    private const uint AllJobs = 0;

    /// <summary>Never reused and never 0, which stands for the cross hotbars.</summary>
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public int Columns { get; set; } = 12;
    public int Rows { get; set; } = 1;
    public float SlotSize { get; set; } = 44;
    public float Spacing { get; set; } = 4;
    public float Opacity { get; set; } = 1;
    public bool ShowEmptySlots { get; set; } = true;
    public bool PerJob { get; set; }

    /// <summary>Outside edit mode, icons cannot be dragged onto, around or off a locked bar.</summary>
    public bool Locked { get; set; }

    /// <summary>The top left corner of the first slot, from the top left of the game window.</summary>
    public Vector2 Position { get; set; } = new(400, 400);

    /// <summary>Slot contents by job, then by slot number.</summary>
    public Dictionary<uint, Dictionary<int, SlotContent>> Contents { get; set; } = [];

    public Dictionary<int, KeyBind> Keys { get; set; } = [];

    internal int SlotCount => Columns * Rows;

    internal Vector2 Size => new(
        (Columns * (SlotSize + Spacing)) - Spacing,
        (Rows * (SlotSize + Spacing)) - Spacing);

    internal Vector2 SlotOffset(int index)
        => new Vector2(index % Columns, index / Columns) * (SlotSize + Spacing);

    internal SlotContent? GetContent(int index, uint job)
        => Contents.TryGetValue(PerJob ? job : AllJobs, out var slots) ? slots.GetValueOrDefault(index) : null;

    internal void SetContent(int index, uint job, SlotContent? content)
    {
        var key = PerJob ? job : AllJobs;
        if (!Contents.TryGetValue(key, out var slots)) Contents[key] = slots = [];
        if (content == null) slots.Remove(index);
        else slots[index] = content;
    }

    /// <summary>Switches between one set of contents and one per job. The current job starts with what is showing.</summary>
    internal void SetPerJob(bool perJob, uint job)
    {
        if (perJob && !Contents.ContainsKey(job) && Contents.TryGetValue(AllJobs, out var shared))
            Contents[job] = new Dictionary<int, SlotContent>(shared);
        PerJob = perJob;
    }
}
