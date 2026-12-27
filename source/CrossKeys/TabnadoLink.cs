using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;

namespace CrossKeys;

/// <summary>Lets the Tabnado plugin choose the target for a mouse button. Does nothing when Tabnado is not there.</summary>
internal sealed class TabnadoLink
{
    private readonly ICallGateSubscriber<int, bool> mouseTarget =
        Service.PluginInterface.GetIpcSubscriber<int, bool>("Tabnado.MouseTarget");

    internal bool Available => mouseTarget.HasFunction;

    /// <summary>Call before the button uses its slot, so the skill goes to the new target.</summary>
    /// <param name="button">1 for the left mouse button, 2 for the right one.</param>
    internal void Target(int button)
    {
        if (!Available) return;
        try
        {
            mouseTarget.InvokeFunc(button);
        }
        catch (IpcError ex)
        {
            // Tabnado can be unloaded at any moment. The skill must still work.
            Service.Log.Debug(ex, "Tabnado did not answer.");
        }
    }
}
