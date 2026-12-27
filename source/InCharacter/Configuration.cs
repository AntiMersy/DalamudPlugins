using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Dalamud.Configuration;
using Newtonsoft.Json;

namespace InCharacter;

public enum Source
{
    Phrases,
    Local,
    Claude,
    DeepSeek,
    TokenHarbor,
}

/// <summary>How a reply shows what the character does.</summary>
public enum Writing
{
    /// <summary>*smiles* Hello there.</summary>
    Mixed,

    /// <summary>Hello there.</summary>
    Speech,

    /// <summary>smiles. "Hello there.", sent as an emote.</summary>
    Emote,
}

public enum Length
{
    Short,
    Medium,
    Long,
}

public enum Tone
{
    Friendly,
    Playful,
    Shy,
    Cold,
    Bold,
    Mysterious,
    Flirty,
}

/// <summary>What the player wrote about one of their characters.</summary>
public sealed class Character
{
    /// <summary>The name used in roleplay. Empty means the name in the game.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Such as she/her. Empty means it follows the character in the game.</summary>
    public string Pronouns { get; set; } = string.Empty;

    public string About { get; set; } = string.Empty;
    public string Voice { get; set; } = string.Empty;
    public string Scene { get; set; } = string.Empty;
}

/// <summary>What the player chose for one online service.</summary>
/// <param name="ProtectedKey">The encrypted API key.</param>
internal sealed record OnlineSettings(string ProtectedKey, string Model, bool SendTells);

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary>The characters by their id in the game, so each of them has its own page.</summary>
    public Dictionary<ulong, Character> Characters { get; set; } = [];

    // Without this the saved ones would be added to the ones below instead of taking their place.
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<ChatGroup> Channels { get; set; } = [ChatGroup.Say, ChatGroup.Emotes, ChatGroup.Tells, ChatGroup.Party];
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<Tone> Tones { get; set; } = [Tone.Friendly, Tone.Playful, Tone.Shy, Tone.Cold];
    public Writing Writing { get; set; } = Writing.Mixed;
    public Length Length { get; set; } = Length.Medium;

    /// <summary>How many earlier lines go along with the one that is answered.</summary>
    public int ContextLines { get; set; } = 20;

    public Source Source { get; set; } = Source.Phrases;

    /// <summary>New lines get replies by themselves. The online ones have their own switch, because each time costs money.</summary>
    public bool AutoSuggest { get; set; } = true;

    public bool AutoSuggestClaude { get; set; }

    public string LocalAddress { get; set; } = "http://localhost:11434";
    public string LocalModel { get; set; } = string.Empty;

    public string ClaudeModel { get; set; } = ClaudeSource.Models[0].Id;
    public bool SendTellsToClaude { get; set; }

    /// <summary>The API key for Claude, encrypted for this Windows account.</summary>
    public string ProtectedKey { get; set; } = string.Empty;

    /// <summary>The API key for DeepSeek, encrypted in the same way.</summary>
    public string ProtectedDeepSeekKey { get; set; } = string.Empty;

    public bool AutoSuggestDeepSeek { get; set; }
    public bool SendTellsToDeepSeek { get; set; }

    /// <summary>The API key for Token Harbor, encrypted in the same way.</summary>
    public string ProtectedTokenHarborKey { get; set; } = string.Empty;

    public string TokenHarborModel { get; set; } = "deepseek-v4.1-flash";
    public bool AutoSuggestTokenHarbor { get; set; }
    public bool SendTellsToTokenHarbor { get; set; }

    // This is DeepSeek's name for its current Flash model, which is V4.1 Flash. Newer versions take over the same name.
    internal OnlineSettings DeepSeek => new(ProtectedDeepSeekKey, "deepseek-flash", SendTellsToDeepSeek);

    internal OnlineSettings TokenHarbor => new(ProtectedTokenHarborKey, TokenHarborModel, SendTellsToTokenHarbor);

    internal bool Automatic => Source switch
    {
        Source.Claude => AutoSuggestClaude,
        Source.DeepSeek => AutoSuggestDeepSeek,
        Source.TokenHarbor => AutoSuggestTokenHarbor,
        _ => AutoSuggest,
    };

    internal static string Protect(string key)
        => Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key), null, DataProtectionScope.CurrentUser));

    /// <summary>The key itself, or null when there is none or it was saved by another Windows account.</summary>
    internal static string? Unprotect(string key)
    {
        if (key.Length == 0) return null;
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(key), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception e) when (e is CryptographicException or FormatException)
        {
            return null;
        }
    }

    internal void Save() => Service.PluginInterface.SavePluginConfig(this);
}
