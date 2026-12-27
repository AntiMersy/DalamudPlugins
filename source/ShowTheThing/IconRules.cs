using System.Collections.Generic;
using System.Linq;

namespace ShowTheThing;

/// <summary>Decides which icons a thing on a hotbar shows.</summary>
internal sealed class IconRules
{
    private readonly Configuration config;
    private readonly Cures cures;
    private Dictionary<Thing, IconRule> rules = [];
    private HashSet<uint> chosen = [];

    internal IconRules(Configuration config, Cures cures)
    {
        this.config = config;
        this.cures = cures;
        Refresh();
    }

    internal IconRule? Find(Thing thing) => rules.GetValueOrDefault(thing);

    /// <summary>The icon to show instead of its own, or 0.</summary>
    internal uint GetIcon(Thing thing) => config.Enabled && rules.TryGetValue(thing, out var rule) ? rule.Icon : 0;

    /// <summary>The small icon for the corner, or 0.</summary>
    internal uint GetCornerIcon(Thing thing)
    {
        if (!config.Enabled) return 0;
        return Find(thing)?.CornerIcon ?? (config.ShowCures ? cures.GetIcon(thing) : 0);
    }

    /// <summary>Whether an icon was chosen for anything, so it can be on a hotbar where the game would not put it.</summary>
    internal bool IsChosen(uint icon) => chosen.Contains(icon);

    internal void SetIcon(IconRule rule, uint icon)
    {
        rule.Icon = icon;
        Keep(rule);
    }

    internal void SetCornerIcon(IconRule rule, uint? icon)
    {
        rule.CornerIcon = icon;
        Keep(rule);
    }

    internal void Remove(IconRule rule)
    {
        config.Rules.Remove(rule);
        Refresh();
        config.Save();
    }

    /// <summary>Saves a rule, or takes it off the list when it no longer changes anything.</summary>
    private void Keep(IconRule rule)
    {
        config.Rules.Remove(rule);
        if (rule.Icon != 0 || rule.CornerIcon != null) config.Rules.Add(rule);
        Refresh();
        config.Save();
    }

    private void Refresh()
    {
        rules = config.Rules.GroupBy(r => r.Thing).ToDictionary(g => g.Key, g => g.Last());
        chosen = config.Rules.Select(r => r.Icon).Where(i => i != 0).ToHashSet();
    }
}
