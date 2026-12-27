using System;
using Dalamud.Plugin.Ipc;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace ShowTheThing;

/// <summary>Lets CrossKeys show the same icons on its own hotbars, and choose them with a click there.</summary>
internal sealed class Links : IDisposable
{
    private readonly ICallGateProvider<uint, uint, (uint Icon, uint CornerIcon, int Corner, float Size)> getIcons =
        Service.PluginInterface.GetIpcProvider<uint, uint, (uint Icon, uint CornerIcon, int Corner, float Size)>("ShowTheThing.GetIcons");

    private readonly ICallGateProvider<bool> isEditing =
        Service.PluginInterface.GetIpcProvider<bool>("ShowTheThing.IsEditing");

    private readonly ICallGateProvider<uint, uint, string, uint, bool> choose =
        Service.PluginInterface.GetIpcProvider<uint, uint, string, uint, bool>("ShowTheThing.Choose");

    internal Links(Configuration config, IconRules rules, SlotOverlay overlay, IconPicker picker)
    {
        getIcons.RegisterFunc((type, id) =>
        {
            var thing = Thing.From((HotbarSlotType)type, id);
            return (rules.GetIcon(thing), rules.GetCornerIcon(thing), (int)config.Corner, config.CornerSize);
        });
        isEditing.RegisterFunc(() => overlay.Editing);
        choose.RegisterFunc((type, id, name, ownIcon) =>
        {
            picker.Open(Thing.From((HotbarSlotType)type, id), name, ownIcon);
            return true;
        });
    }

    public void Dispose()
    {
        getIcons.UnregisterFunc();
        isEditing.UnregisterFunc();
        choose.UnregisterFunc();
    }
}
