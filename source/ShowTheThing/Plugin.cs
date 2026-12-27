using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;

namespace ShowTheThing;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/showthething";

    private readonly IconSwapper swapper;
    private readonly IconFitter fitter;
    private readonly SlotOverlay overlay;
    private readonly SettingsWindow settings;
    private readonly Links links;
    private readonly WindowSystem windows = new("ShowTheThing");

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Service>();
        Theme.Load(pluginInterface.UiBuilder.FontAtlas);
        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        var cures = new Cures();
        var rules = new IconRules(config, cures);
        var picker = new IconPicker(config, rules, cures);
        overlay = new SlotOverlay(config, rules, picker);
        settings = new SettingsWindow(config, rules, overlay, picker);
        windows.AddWindow(settings);
        windows.AddWindow(picker);
        fitter = new IconFitter(rules);
        swapper = new IconSwapper(rules);
        links = new Links(config, rules, overlay, picker);

        pluginInterface.UiBuilder.Draw += Draw;
        pluginInterface.UiBuilder.OpenConfigUi += settings.Toggle;
        pluginInterface.UiBuilder.OpenMainUi += settings.Toggle;
        Service.Commands.AddHandler(Command, new CommandInfo((_, _) => settings.Toggle())
        {
            HelpMessage = "Choose icons for the things on your hotbars.",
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
        links.Dispose();
        swapper.Dispose();
        fitter.Dispose();
        Theme.Unload();
    }

    private void Draw()
    {
        overlay.Draw();
        windows.Draw();
    }
}
