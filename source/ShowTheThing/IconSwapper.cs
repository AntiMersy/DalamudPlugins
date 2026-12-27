using System;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace ShowTheThing;

/// <summary>
/// Changes the icon at the step where the game copies a slot to the screen. The slot itself stays as it is, so nothing
/// is saved in the game and everything is back to normal without the plugin.
/// </summary>
internal sealed unsafe class IconSwapper : IDisposable
{
    private readonly IconRules rules;
    private readonly Hook<RaptureHotbarModule.Delegates.PrepareSlotForRender> hook;

    internal IconSwapper(IconRules rules)
    {
        this.rules = rules;
        hook = Service.Hooks.HookFromAddress<RaptureHotbarModule.Delegates.PrepareSlotForRender>(
            RaptureHotbarModule.Addresses.PrepareSlotForRender.Value, Prepare);
        hook.Enable();
    }

    public void Dispose() => hook.Dispose();

    private void Prepare(RaptureHotbarModule* module, HotbarSlot* slot, HotbarUIIntermediate* shown)
    {
        hook.Original(module, slot, shown);
        if (slot == null || shown == null || shown->IconId == 0) return;
        var icon = rules.GetIcon(Thing.From(slot));
        if (icon != 0) shown->IconId = icon;
    }
}
