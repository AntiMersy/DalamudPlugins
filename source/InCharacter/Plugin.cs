using System;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;

namespace InCharacter;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/incharacter";

    private readonly ChatLog log;
    private readonly LocalSource local;
    private readonly OnlineSource deepSeek;
    private readonly OnlineSource tokenHarbor;
    private readonly Suggester suggester;
    private readonly ReplyWindow replies;
    private readonly SettingsWindow settings;
    private readonly WindowSystem windows = new("InCharacter");

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Service>();
        Theme.Load(pluginInterface.UiBuilder.FontAtlas);
        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        log = new ChatLog(config);
        local = new LocalSource(config);
        deepSeek = new OnlineSource(OnlineService.DeepSeek, () => config.DeepSeek);
        tokenHarbor = new OnlineSource(OnlineService.TokenHarbor, () => config.TokenHarbor);
        suggester = new Suggester(config, log, local, deepSeek, tokenHarbor);
        settings = new SettingsWindow(config, local, log);
        replies = new ReplyWindow(config, log, suggester, settings.Toggle);
        windows.AddWindow(replies);
        windows.AddWindow(settings);

        pluginInterface.UiBuilder.Draw += windows.Draw;
        pluginInterface.UiBuilder.OpenConfigUi += settings.Toggle;
        pluginInterface.UiBuilder.OpenMainUi += replies.Toggle;
        Service.Commands.AddHandler(Command, new CommandInfo(OnCommand)
        {
            HelpMessage = "Get roleplay replies to pick from. Add \"settings\" to set up your character.",
        });
    }

    public void Dispose()
    {
        Service.Commands.RemoveHandler(Command);
        var ui = Service.PluginInterface.UiBuilder;
        ui.OpenMainUi -= replies.Toggle;
        ui.OpenConfigUi -= settings.Toggle;
        ui.Draw -= windows.Draw;
        windows.RemoveAllWindows();
        settings.Dispose();
        suggester.Dispose();
        log.Dispose();
        local.Dispose();
        deepSeek.Dispose();
        tokenHarbor.Dispose();
        Theme.Unload();
    }

    private void OnCommand(string command, string arguments)
    {
        if (arguments.Trim().Equals("settings", StringComparison.OrdinalIgnoreCase)) settings.Toggle();
        else replies.Toggle();
    }
}
