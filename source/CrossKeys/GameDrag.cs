using System;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace CrossKeys;

/// <summary>Lets the player drag something out of a game window or hotbar and drop it on one of their own bars.</summary>
internal sealed unsafe class GameDrag(BarSlots slots)
{
    private const uint MacrosPerSet = 100;
    private const uint MacroSetStep = 256;

    private static readonly string[] HotbarAddons =
    [
        "_ActionBar", "_ActionBar01", "_ActionBar02", "_ActionBar03", "_ActionBar04",
        "_ActionBar05", "_ActionBar06", "_ActionBar07", "_ActionBar08", "_ActionBar09",
    ];

    private SlotContent? content;
    private uint lastItem;
    private bool buttonWasDown;

    /// <summary>True while the game is dragging something a slot can hold.</summary>
    internal bool Active { get; private set; }

    /// <summary>The slot under the mouse, set while the bars are drawn.</summary>
    internal SlotRef? Hovered { get; set; }

    /// <summary>A drop can end with a click on the slot. That click must not use it.</summary>
    internal DateTime IgnoreClicksUntil { get; private set; }

    /// <summary>Runs before the game handles the mouse, so a drop on our bar never reaches the game.</summary>
    internal void Update(bool buttonDown)
    {
        var pressed = buttonDown && !buttonWasDown;
        var released = !buttonDown && buttonWasDown;
        buttonWasDown = buttonDown;

        var stage = AtkStage.Instance();
        if (stage == null) return;

        var manager = &stage->DragDropManager;
        if (!manager->IsDragging)
        {
            // The game can end the drag before this runs. A button that was let go just now still means a drop.
            if (released && Active && content != null && Hovered is { } target) slots.SetContent(target, content);
            Active = false;
            content = null;
            lastItem = (uint)Service.GameGui.HoveredItem;
            return;
        }

        if (!Active)
        {
            content = Read(manager);
            Active = content != null;
        }

        var dropped = manager->ReclickToDrop ? pressed : released;
        if (!dropped || content == null || Hovered is not { } slot) return;

        // Without this the game would see a drop on empty ground, which removes the icon from its own
        // hotbar or offers to throw the item away.
        manager->CancelDragDrop(true, true);
        IgnoreClicksUntil = DateTime.UtcNow.AddMilliseconds(400);
        slots.SetContent(slot, content);
    }

    private SlotContent? Read(AtkDragDropManager* manager)
    {
        var source = manager->DragDrop1 != null ? manager->DragDrop1 : manager->DragDrop2;
        if (source == null) return null;

        var dragType = source->DragDropType;
        if (dragType is >= DragDropType.ActionBar_Macro and <= DragDropType.ActionBar_QuickPanel)
            return FindHotbarSlot(source);

        var first = manager->PayloadContainer.Int1;
        var id = manager->PayloadContainer.Int2;
        var type = UIGlobals.GetHotbarSlotTypeFromDragDropType(dragType);
        switch (type)
        {
            case HotbarSlotType.Empty:
                return null;

            // Items are dragged by bag position. The item the mouse was on when the drag began is the same one.
            case HotbarSlotType.Item or HotbarSlotType.InventoryItem or HotbarSlotType.Crystal:
                return lastItem == 0 ? null : new SlotContent(HotbarSlotType.Item, lastItem);
            case HotbarSlotType.EventItem or HotbarSlotType.KeyItem:
                return lastItem == 0 ? null : new SlotContent(HotbarSlotType.EventItem, lastItem);

            case HotbarSlotType.Macro:
                return first is 0 or 1 && id is >= 0 and < (int)MacrosPerSet
                    ? new SlotContent(type, ((uint)first * MacroSetStep) + (uint)id)
                    : null;

            default:
                return id > 0 ? new SlotContent(type, (uint)id) : null;
        }
    }

    private static SlotContent? FindHotbarSlot(AtkDragDropInterface* source)
    {
        var module = RaptureHotbarModule.Instance();
        if (module == null) return null;

        foreach (var name in HotbarAddons)
        {
            var addon = (AddonActionBarBase*)Service.GameGui.GetAddonByName(name).Address;
            if (addon == null) continue;
            for (var i = 0; i < addon->ActionBarSlotVector.Count; i++)
            {
                if (IsSource(addon->ActionBarSlotVector[i].ComponentDragDrop, source))
                    return ToContent(module->GetSlotById(addon->RaptureHotbarId, (uint)i));
            }
        }

        for (var i = 0; i < CrossSlots.Count; i++)
        {
            if (IsSource(CrossSlots.GetComponent(i), source)) return ToContent(CrossSlots.GetSlot(i));
        }

        return null;
    }

    private static bool IsSource(AtkComponentDragDrop* component, AtkDragDropInterface* source)
        => component != null
           && (&component->AtkDragDropInterface == source
               || (source->ComponentNode != null && component->OwnerNode == source->ComponentNode));

    internal static SlotContent? ToContent(HotbarSlot* slot)
        => slot == null || slot->CommandType == HotbarSlotType.Empty ? null : new SlotContent(slot->CommandType, slot->CommandId);
}
