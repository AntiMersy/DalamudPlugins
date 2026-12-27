using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;

namespace CrossKeys;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/crosskeys";

    private readonly KeyListener keys;
    private readonly SlotOverlay overlay;
    private readonly SettingsWindow settings;
    private readonly WindowSystem windows = new("CrossKeys");

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Service>();
        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        keys = new KeyListener(config);
        var binder = new Binder(config, keys);
        overlay = new SlotOverlay(config, binder);
        settings = new SettingsWindow(config, binder);
        windows.AddWindow(settings);

        pluginInterface.UiBuilder.Draw += overlay.Draw;
        pluginInterface.UiBuilder.Draw += windows.Draw;
        pluginInterface.UiBuilder.OpenConfigUi += settings.Toggle;
        pluginInterface.UiBuilder.OpenMainUi += settings.Toggle;
        Service.Commands.AddHandler(Command, new CommandInfo((_, _) => settings.Toggle())
        {
            HelpMessage = "Choose the keyboard keys for the cross hotbar.",
        });
    }

    public void Dispose()
    {
        Service.Commands.RemoveHandler(Command);
        var ui = Service.PluginInterface.UiBuilder;
        ui.OpenMainUi -= settings.Toggle;
        ui.OpenConfigUi -= settings.Toggle;
        ui.Draw -= windows.Draw;
        ui.Draw -= overlay.Draw;
        windows.RemoveAllWindows();
        keys.Dispose();
    }
}
