using System;
using System.Numerics;
using Dalamud.Interface.Utility;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;

namespace CrossKeys;

/// <summary>Asks the Tabnado plugin what the crosshair is on. Without Tabnado nothing is found and nothing is targeted.</summary>
internal sealed class TabnadoLink
{
    private readonly ICallGateSubscriber<int, bool> mouseTarget =
        Service.PluginInterface.GetIpcSubscriber<int, bool>("Tabnado.MouseTarget");

    private readonly ICallGateSubscriber<ulong> findEnemy =
        Service.PluginInterface.GetIpcSubscriber<ulong>("Tabnado.FindAtCrosshair");

    private readonly ICallGateSubscriber<Vector2> aimPoint =
        Service.PluginInterface.GetIpcSubscriber<Vector2>("Tabnado.AimPoint");

    internal bool Available => findEnemy.HasFunction && aimPoint.HasFunction && mouseTarget.HasFunction;

    /// <summary>Where the crosshair is, from the top left of the game window. The middle without Tabnado.</summary>
    internal Vector2 AimPoint
    {
        get
        {
            var middle = ImGuiHelpers.MainViewport.Size / 2;
            return aimPoint.HasFunction ? Ask(aimPoint.InvokeFunc, middle) : middle;
        }
    }

    /// <summary>The id of what Tabnado would target at the crosshair, or 0.</summary>
    internal ulong FindEnemy() => findEnemy.HasFunction ? Ask(findEnemy.InvokeFunc, 0ul) : 0;

    /// <summary>Targets the way that is set in Tabnado for this button. Call before the button uses its slot.</summary>
    /// <param name="button">1 for the left mouse button, 2 for the right one.</param>
    /// <returns>True when Tabnado chose a target.</returns>
    internal bool Target(int button) => mouseTarget.HasFunction && Ask(() => mouseTarget.InvokeFunc(button), false);

    private static T Ask<T>(Func<T> question, T otherwise)
    {
        try
        {
            return question();
        }
        catch (IpcError ex)
        {
            // Tabnado can be unloaded at any moment. The skill must still work.
            Service.Log.Debug(ex, "Tabnado did not answer.");
            return otherwise;
        }
    }
}
