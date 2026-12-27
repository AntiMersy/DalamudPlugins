using System.Collections.Generic;
using System.Linq;

namespace CrossKeys;

/// <summary>The rows where a key is chosen for something other than a slot. Shared, because one key is asked for at a time.</summary>
internal sealed class KeyRows(Configuration config, Binder binder, KeyListener keys)
{
    private CombatKey? waiting;

    /// <summary>What to know about the key that was set last, or empty.</summary>
    internal string Message { get; private set; } = string.Empty;

    internal void Draw(CombatKey key)
    {
        var (_, name, help) = CombatKeyNames.All.First(k => k.Key == key);
        var bind = config.CombatKeys.GetValueOrDefault(key);
        var listening = waiting == key && keys.Capture == OnKey;
        if (Ui.Choice(name, bind?.LongName, "Set key", listening ? "Press a key" : null, help, out var removed))
        {
            binder.Stop();
            Message = string.Empty;
            waiting = listening ? null : key;
            keys.Capture = listening ? null : OnKey;
        }

        if (removed) { config.CombatKeys.Remove(key); config.Save(); }
    }

    private void OnKey(KeyBind? bind)
    {
        keys.Capture = null;
        Message = string.Empty;
        if (bind == null || waiting is not { } key) return;
        waiting = null;
        if (bind.Key == config.ActionModeKey)
        {
            Message = $"{bind.LongName} already hides the mouse.";
            return;
        }

        config.SetCombatKey(key, bind);
        if (config.FindSlot(bind) is { } slot)
            Message = $"{bind.LongName} also belongs to {config.SlotName(slot)}, which it won't use {(CombatKeyNames.Always.Contains(key) ? "any more" : "while the mouse is hidden")}.";
    }
}
