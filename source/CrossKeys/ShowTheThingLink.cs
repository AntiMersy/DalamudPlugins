using System;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;

namespace CrossKeys;

/// <summary>What the ShowTheThing plugin wants to show for something on a hotbar. An icon is 0 when there is none.</summary>
internal readonly record struct ChosenIcons(uint Icon, uint CornerIcon, Corner Corner, float Size);

/// <summary>Asks the ShowTheThing plugin for icons. Without it everything keeps its own.</summary>
internal static class ShowTheThingLink
{
    private static readonly ICallGateSubscriber<uint, uint, (uint Icon, uint CornerIcon, int Corner, float Size)> GetIcons =
        Service.PluginInterface.GetIpcSubscriber<uint, uint, (uint Icon, uint CornerIcon, int Corner, float Size)>("ShowTheThing.GetIcons");

    private static readonly ICallGateSubscriber<bool> IsEditing =
        Service.PluginInterface.GetIpcSubscriber<bool>("ShowTheThing.IsEditing");

    private static readonly ICallGateSubscriber<uint, uint, string, uint, bool> ChooseIcon =
        Service.PluginInterface.GetIpcSubscriber<uint, uint, string, uint, bool>("ShowTheThing.Choose");

    /// <summary>True while the player is choosing icons, so a click on a slot must not use it.</summary>
    internal static bool Editing => IsEditing.HasFunction && Ask(IsEditing.InvokeFunc, false);

    internal static ChosenIcons Find(SlotContent content)
    {
        if (!GetIcons.HasFunction) return default;
        var (icon, cornerIcon, corner, size) = Ask(() => GetIcons.InvokeFunc((uint)content.Type, content.Id), default);
        return new ChosenIcons(icon, cornerIcon, (Corner)corner, size);
    }

    /// <summary>Opens the window for choosing an icon.</summary>
    internal static void Choose(SlotContent content, string name, uint ownIcon)
        => Ask(() => ChooseIcon.InvokeFunc((uint)content.Type, content.Id, name, ownIcon), false);

    private static T Ask<T>(Func<T> question, T otherwise)
    {
        try
        {
            return question();
        }
        catch (IpcError ex)
        {
            Service.Log.Debug(ex, "ShowTheThing did not answer.");
            return otherwise;
        }
    }
}
