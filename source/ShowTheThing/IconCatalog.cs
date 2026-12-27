using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Interface.Textures;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using Action = Lumina.Excel.Sheets.Action;

namespace ShowTheThing;

internal readonly record struct IconEntry(uint Icon, string Name);

/// <summary>Lists the game's icons by what they belong to.</summary>
internal static class IconCatalog
{
    private const uint JobIcons = 62100;
    private const int MostStacks = 16;

    internal static readonly (string Title, Func<IEnumerable<IconEntry>> Load)[] Pages =
    [
        ("Status effects", Statuses),
        ("Macro icons", () => From<MacroIcon>(r => ((uint)r.Icon, "Macro icon"))),
        ("Actions", () => From<Action>(r => (r.Icon, r.Name.ExtractText()))),
        ("Items", () => From<Item>(r => (r.Icon, r.Name.ExtractText()))),
        ("Emotes", () => From<Emote>(r => (r.Icon, r.Name.ExtractText()))),
        ("Mounts", () => From<Mount>(r => (r.Icon, r.Singular.ExtractText()))),
        ("Minions", () => From<Companion>(r => (r.Icon, r.Singular.ExtractText()))),
        ("Jobs", () => From<ClassJob>(r => (r.RowId == 0 ? 0 : JobIcons + r.RowId, r.Name.ExtractText()))),
        ("Menus", Menus),
        ("Markers", () => From<Marker>(r => ((uint)r.Icon, r.Name.ExtractText()))),
        ("Weather", () => From<Weather>(r => ((uint)r.Icon, r.Name.ExtractText()))),
    ];

    /// <summary>Loads a page. Icons that several things share are listed once, with the first name.</summary>
    internal static List<IconEntry> Load(int page)
        => Pages[page].Load().Where(e => e.Icon != 0 && e.Name.Length > 0).DistinctBy(e => e.Icon).ToList();

    /// <summary>The icons that exist from this number on.</summary>
    internal static List<IconEntry> ByNumber(uint first, int count)
        => Enumerable.Range(0, count).Select(i => first + (uint)i).Where(Exists).Select(i => new IconEntry(i, string.Empty)).ToList();

    private static bool Exists(uint icon) => icon != 0 && Service.Textures.TryGetIconPath(new GameIconLookup(icon), out _);

    private static IEnumerable<IconEntry> From<T>(Func<T, (uint Icon, string Name)> read)
        where T : struct, IExcelRow<T>
        => Service.Data.GetExcelSheet<T>().Select(read).Select(e => new IconEntry(e.Icon, e.Name));

    /// <summary>First every effect, then the icons with a number for effects that stack.</summary>
    private static IEnumerable<IconEntry> Statuses()
    {
        var sheet = Service.Data.GetExcelSheet<Status>();
        var single = sheet.Select(s => new IconEntry(s.Icon, s.Name.ExtractText()));
        var stacked = from status in sheet
                      where status.Icon != 0 && status.MaxStacks > 1
                      from stack in Enumerable.Range(2, Math.Min((int)status.MaxStacks, MostStacks) - 1)
                      let icon = status.Icon + (uint)stack - 1
                      where Exists(icon)
                      select new IconEntry(icon, $"{status.Name.ExtractText()} x{stack}");
        return single.Concat(stacked);
    }

    private static IEnumerable<IconEntry> Menus()
        => From<MainCommand>(r => ((uint)r.Icon, r.Name.ExtractText()))
            .Concat(From<GeneralAction>(r => ((uint)r.Icon, r.Name.ExtractText())))
            .Concat(From<BuddyAction>(r => ((uint)r.Icon, r.Name.ExtractText())))
            .Concat(From<PetAction>(r => ((uint)r.Icon, r.Name.ExtractText())));
}
