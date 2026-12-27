using System;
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
    private readonly Crosshair crosshair;
    private readonly SkillWheel wheel;
    private readonly PartyWheel partyWheel;
    private readonly ModeEffects effects;
    private readonly Shoulder shoulder;
    private readonly TargetOutline outline;
    private readonly WindowSystem windows = new("CrossKeys");

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Service>();
        Theme.Load(pluginInterface.UiBuilder.FontAtlas);
        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        slots = new BarSlots(config);
        var drag = new GameDrag(slots);
        var tabnado = new TabnadoLink();
        mode = new ActionMode(config, tabnado);
        effects = new ModeEffects(config);
        mode.Toggled = effects.OnToggled;
        shoulder = new Shoulder(config, mode);
        var support = new Support(config);
        var aim = new Aim(config, slots, tabnado, support);
        outline = new TargetOutline(config, mode, aim);
        var panel = new AssistPanel(config, slots, aim, support);
        crosshair = new Crosshair(config, mode, aim, tabnado, panel);
        keys = new KeyListener(config, slots, drag, mode, aim, support);
        binder = new Binder(config, keys);
        var picker = new SlotPicker(config, slots, binder);
        crossOverlay = new SlotOverlay(config, binder);
        barOverlay = new BarOverlay(config, slots, binder, drag, keys, picker, support);
        wheel = new SkillWheel(config, slots, barOverlay, mode);
        keys.Wheel = wheel;
        partyWheel = new PartyWheel(config, aim, mode);
        keys.PartyWheel = partyWheel;
        keys.Updated = () =>
        {
            shoulder.Update();
            outline.Update();
        };
        settings = new SettingsWindow(config, binder, barOverlay, tabnado, keys, wheel, panel);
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
        shoulder.Dispose();
        outline.Dispose();
        mode.Stop();
        slots.Dispose();
        Theme.Unload();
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
        try
        {
            crosshair.Draw();
            wheel.Draw();
            partyWheel.Draw();
            effects.Draw();
        }
        catch (Exception ex)
        {
            mode.Fail(ex);
        }

        windows.Draw();
    }
}
