using Dalamud.Game.Player;
using Lumina.Excel.Sheets;

namespace InCharacter;

/// <summary>What the game knows about the character that is logged in.</summary>
internal static class Self
{
    internal static Character Character(Configuration config)
    {
        var id = Service.Player.ContentId;
        if (config.Characters.TryGetValue(id, out var character)) return character;
        return config.Characters[id] = new Character();
    }

    internal static string Name(Character character)
        => character.Name.Trim() is { Length: > 0 } name ? name : Prompt.FirstName(Service.Player.CharacterName);

    internal static string Pronouns(Character character)
        => character.Pronouns.Trim() is { Length: > 0 } pronouns ? pronouns : IsFemale ? "she/her" : "he/him";

    /// <summary>Such as: Miqo'te, Keeper of the Moon.</summary>
    internal static string Kind()
    {
        var race = Service.Player.Race.ValueNullable;
        var tribe = Service.Player.Tribe.ValueNullable;
        if (race == null || tribe == null) return string.Empty;
        return IsFemale
            ? $"{race.Value.Feminine.ExtractText()}, {tribe.Value.Feminine.ExtractText()}"
            : $"{race.Value.Masculine.ExtractText()}, {tribe.Value.Masculine.ExtractText()}";
    }

    internal static string Place()
        => Service.Data.GetExcelSheet<TerritoryType>().GetRowOrDefault(Service.ClientState.TerritoryType)?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;

    private static bool IsFemale => Service.Player.Sex == Sex.Female;
}
