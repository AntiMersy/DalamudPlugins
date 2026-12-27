using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;

namespace CrossKeys;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/crosskeys";

    private readonly KeyListener keys;
    private readonly BarSlots slots;
    private readonly ActionMode mode;
    private readonly Binder binder;
    private readonly SlotOverlay crossOverlay;
    private readonly BarOverlay barOverlay;
    private readonly SettingsWindow settings;
    private readonly WindowSystem windows = new("CrossKeys");

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Service>();
        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        slots = new BarSlots(config);
        var drag = new GameDrag(slots);
        mode = new ActionMode(config);
        var tabnado = new TabnadoLink();
        keys = new KeyListener(config, slots, drag, mode, tabnado);
        binder = new Binder(config, keys);
        var picker = new SlotPicker(config, slots, binder);
        crossOverlay = new SlotOverlay(config, binder);
        barOverlay = new BarOverlay(config, slots, binder, drag, keys, picker);
        settings = new SettingsWindow(config, binder, barOverlay, tabnado);
        windows.AddWindow(settings);
        windows.AddWindow(picker);

        pluginInterface.UiBuilder.Draw += Draw;
        pluginInterface.UiBuilder.OpenConfigUi += settings.Toggle;
        pluginInterface.UiBuilder.OpenMainUi += settings.Toggle;
        Service.Commands.AddHandler(Command, new CommandInfo((_, _) => settings.Toggle())
        {
            HelpMessage = "Choose keys for the cross hotbar, make your own hotbars and set up action combat.",
        });
    }

    public void Dispose()
    {
        Service.Commands.RemoveHandler(Command);
        var ui = Service.PluginInterface.UiBuilder;
        ui.OpenMainUi -= settings.Toggle;
        ui.OpenConfigUi -= settings.Toggle;
        ui.Draw -= Draw;
        windows.RemoveAllWindows();
        keys.Dispose();
        mode.Stop();
        slots.Dispose();
    }

    private void Draw()
    {
        if (Service.ClientState.IsLoggedIn)
        {
            binder.BeginFrame();
            crossOverlay.Draw();
            if (mode.Active) barOverlay.Cancel();
            barOverlay.Draw();
            binder.EndFrame();
        }
        else
        {
            barOverlay.Cancel();
        }

        mode.Draw();
        windows.Draw();
    }
}
