using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace InCharacter;

internal sealed class SettingsWindow : Window, IDisposable
{
    private static readonly string[] Pages = ["Character", "Replies", "Source", "Chat"];

    private static readonly (Source Source, string Name)[] Sources =
    [
        (Source.Phrases, "Built-in phrases"),
        (Source.Local, "Model on this PC"),
        (Source.Claude, "Claude"),
        (Source.DeepSeek, "DeepSeek V4.1 Flash, key from DeepSeek"),
        (Source.TokenHarbor, "Token Harbor"),
    ];

    private static readonly (Writing Writing, string Name)[] Writings =
    [
        (Writing.Mixed, "*smiles* Hello."),
        (Writing.Speech, "Hello."),
        (Writing.Emote, "/em smiles. \"Hello.\""),
    ];

    private readonly Configuration config;
    private readonly LocalSource local;
    private readonly ChatLog log;
    private readonly CancellationTokenSource closing = new();

    private int page;
    private string key = string.Empty;
    private List<string> models = [];
    private string? modelNote;
    private bool looking;

    internal SettingsWindow(Configuration config, LocalSource local, ChatLog log)
        : base("InCharacter settings###InCharacterSettings", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoNavInputs)
    {
        this.config = config;
        this.local = local;
        this.log = log;
        AllowPinning = false;
        AllowClickthrough = false;
        Size = new Vector2(560, 620);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(480, 420) };
    }

    public override void PreDraw()
    {
        Theme.Push();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(26, 20) * ImGuiHelpers.GlobalScale);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar();
        Theme.Pop();
    }

    public override void OnClose()
    {
        key = string.Empty;
        config.Save();
    }

    public override void Draw()
    {
        if (Ui.TitleBar("Settings")) IsOpen = false;
        page = Ui.Tabs(Pages, page);
        Ui.Gap(6);
        Ui.Page($"##page{page}", page switch
        {
            0 => DrawCharacter,
            1 => DrawReplies,
            2 => DrawSource,
            _ => DrawChat,
        });
    }

    public void Dispose()
    {
        closing.Cancel();
        closing.Dispose();
    }

    private static bool Paragraph(string label, string note, ref string value)
    {
        Ui.Gap(4);
        ImGui.TextUnformatted(label);
        Ui.Note(note);
        var changed = ImGui.InputTextMultiline($"##{label}", ref value, 2000, new Vector2(Ui.Width, ImGui.GetTextLineHeight() * 4.5f));
        return changed;
    }

    private void DrawCharacter()
    {
        if (!Service.Player.IsLoaded)
        {
            Ui.Note("Log in with a character first. Each of your characters has its own page.");
            return;
        }

        var character = Self.Character(config);
        if (config.Source == Source.Phrases) Ui.Note("The built-in phrases only use the pronouns. A model uses everything on this page.");
        Ui.Note($"The game says: {Self.Kind()}. Leave the name and pronouns empty to use {Self.Name(new Character())} and {Self.Pronouns(new Character())}.");

        var name = character.Name;
        if (Ui.TextBox("Name in roleplay", ref name, 60)) character.Name = name;
        var pronouns = character.Pronouns;
        if (Ui.TextBox("Pronouns", ref pronouns, 30)) character.Pronouns = pronouns;
        var about = character.About;
        if (Paragraph("Who they are", "Looks, past, work, likes and dislikes, secrets.", ref about)) character.About = about;
        var voice = character.Voice;
        if (Paragraph("How they talk", "Such as: dry and short, calls everyone \"dear\", never swears.", ref voice)) character.Voice = voice;
        var scene = character.Scene;
        if (Paragraph("What is going on now", "The scene, who the others are to them, and what they want.", ref scene)) character.Scene = scene;
    }

    private void DrawReplies()
    {
        Ui.Heading("How replies look");
        foreach (var (writing, name) in Writings)
        {
            if (Ui.ListItem(name, config.Writing == writing)) config.Writing = writing;
        }

        Ui.Note("The last one is sent as an emote. In tells and in party chat it becomes the first one.");
        Ui.Gap();
        Ui.Heading("Length");
        if (config.Source == Source.Phrases) Ui.Note("The built-in phrases have one length. This counts for a model.");
        foreach (var length in Enum.GetValues<Length>())
        {
            if (length != 0) ImGui.SameLine();
            if (Ui.Choose(length.ToString(), config.Length == length)) config.Length = length;
        }

        Ui.Gap();
        var lines = config.ContextLines;
        if (Ui.Slider("Lines of chat that go along", ref lines, 5, 40)) config.ContextLines = lines;

        var online = config.Source is Source.Claude or Source.DeepSeek or Source.TokenHarbor;
        var automatic = config.Automatic;
        const string note = "While the window is open, 3 seconds after someone wrote.";
        if (!Ui.Toggle("Suggest replies by itself", ref automatic, online ? $"{note} Each time costs money or uses up a free allowance with this source." : note)) return;
        switch (config.Source)
        {
            case Source.Claude:
                config.AutoSuggestClaude = automatic;
                break;
            case Source.DeepSeek:
                config.AutoSuggestDeepSeek = automatic;
                break;
            case Source.TokenHarbor:
                config.AutoSuggestTokenHarbor = automatic;
                break;
            default:
                config.AutoSuggest = automatic;
                break;
        }
    }

    private void DrawSource()
    {
        Ui.Heading("Where replies come from");
        foreach (var (source, name) in Sources)
        {
            if (!Ui.ListItem(name, config.Source == source) || config.Source == source) continue;
            config.Source = source;
            key = string.Empty;
        }

        Ui.Gap();
        switch (config.Source)
        {
            case Source.Phrases:
                Ui.Note("Free, works right away and nothing leaves your PC. It only looks for simple English words, so it does not know your character or what the scene is about.");
                break;
            case Source.Local:
                DrawLocal();
                break;
            case Source.Claude:
                DrawClaude();
                break;
            case Source.DeepSeek:
                DrawDeepSeek();
                break;
            case Source.TokenHarbor:
                DrawTokenHarbor();
                break;
        }
    }

    private void DrawLocal()
    {
        Ui.Note("Free, and the chat stays on your PC. Install Ollama or LM Studio, download a model and keep the program running. The model shares your graphics card with the game, so the game can get slower while it writes.");
        var address = config.LocalAddress;
        if (Ui.TextBox("Address", ref address, 200)) config.LocalAddress = address;
        Ui.Note("Ollama: http://localhost:11434    LM Studio: http://localhost:1234");
        Ui.Combo("Model", config.LocalModel.Length > 0 ? config.LocalModel : "The first one", () =>
        {
            if (ImGui.Selectable("The first one", config.LocalModel.Length == 0)) config.LocalModel = string.Empty;
            foreach (var model in models)
                if (ImGui.Selectable(model, model == config.LocalModel)) config.LocalModel = model;
        });
        Ui.Gap(4);
        ImGui.BeginDisabled(looking);
        if (ImGui.Button("Find my models")) _ = FindModels();
        ImGui.EndDisabled();
        if (modelNote != null) Ui.Note(modelNote);
    }

    private void DrawClaude()
    {
        Ui.Note("The best replies. The lines of chat that go along are sent to Anthropic, together with your character page and the name of the place. Who said something is given by first name only, without the world. Anthropic normally keeps them for up to 30 days.");
        Ui.Note("You need an API key from platform.claude.com, which is paid for each use. A Claude subscription does not include it.");
        if (DrawKey(config.ProtectedKey) is { } changed)
        {
            config.ProtectedKey = changed;
            config.Save();
        }

        Ui.Gap();
        foreach (var (id, name, cost) in ClaudeSource.Models)
        {
            if (Ui.ListItem($"{name}, {cost}", config.ClaudeModel == id)) config.ClaudeModel = id;
        }

        Ui.Gap();
        var tells = config.SendTellsToClaude;
        if (Ui.Toggle("Also use Claude for tells", ref tells, "Off keeps your private messages on your PC.")) config.SendTellsToClaude = tells;
    }

    private void DrawDeepSeek()
    {
        Ui.Note("The lines of chat that go along are sent to DeepSeek in China, together with your character page and the name of the place. DeepSeek's privacy policy lets it use what is sent to train its models. Who said something is given by first name only, without the world.");
        Ui.Note("You need an API key from platform.deepseek.com, with some balance on the account. One press costs about a tenth of a US cent.");
        if (DrawKey(config.ProtectedDeepSeekKey) is { } changed)
        {
            config.ProtectedDeepSeekKey = changed;
            config.Save();
        }

        Ui.Gap();
        var tells = config.SendTellsToDeepSeek;
        if (Ui.Toggle("Also use DeepSeek for tells", ref tells, "Off keeps your private messages on your PC.")) config.SendTellsToDeepSeek = tells;
    }

    private void DrawTokenHarbor()
    {
        Ui.Note("The lines of chat that go along are sent to Token Harbor, which passes them on to the company that runs the model, together with your character page and the name of the place. Who said something is given by first name only, without the world.");
        Ui.Note("You need an API key from tokenharbor.ai.");
        if (DrawKey(config.ProtectedTokenHarborKey) is { } changed)
        {
            config.ProtectedTokenHarborKey = changed;
            config.Save();
        }

        Ui.Gap();
        if (Ui.ListItem("DeepSeek V4.1 Flash, paid from your balance", config.TokenHarborModel == "deepseek-v4.1-flash")) config.TokenHarborModel = "deepseek-v4.1-flash";
        if (Ui.ListItem("DeepSeek V4.1 Flash, free", config.TokenHarborModel == "deepseek-v4.1-flash:free")) config.TokenHarborModel = "deepseek-v4.1-flash:free";
        Ui.Note("Turn on the free models in the dashboard on tokenharbor.ai first. With them, Token Harbor can keep the chat and its staff may read it, and it can be used to train models.");
        var model = config.TokenHarborModel;
        if (Ui.TextBox("Model name", ref model, 100)) config.TokenHarborModel = model;

        Ui.Gap();
        var tells = config.SendTellsToTokenHarbor;
        if (Ui.Toggle("Also use Token Harbor for tells", ref tells, "Off keeps your private messages on your PC.")) config.SendTellsToTokenHarbor = tells;
    }

    /// <summary>The place to enter an API key or take it away.</summary>
    /// <returns>The encrypted key to save, empty to remove it, or null when nothing changed.</returns>
    private string? DrawKey(string saved)
    {
        if (saved.Length > 0)
        {
            ImGui.TextUnformatted(Configuration.Unprotect(saved) == null ? "The saved API key cannot be read. Remove it and enter it again." : "Your API key is saved, encrypted for your Windows account.");
            return ImGui.Button("Remove the key") ? string.Empty : null;
        }

        ImGui.SetNextItemWidth(Ui.Width - (90 * ImGuiHelpers.GlobalScale));
        ImGui.InputTextWithHint("##key", "API key", ref key, 300, ImGuiInputTextFlags.Password);
        ImGui.SameLine();
        ImGui.BeginDisabled(key.Trim().Length == 0);
        var save = ImGui.Button("Save");
        ImGui.EndDisabled();
        if (!save) return null;
        var entered = key.Trim();
        key = string.Empty;
        return Configuration.Protect(entered);
    }

    private void DrawChat()
    {
        Ui.Heading("Channels that are read");
        foreach (var (group, name) in Channels.Groups)
        {
            var on = config.Channels.Contains(group);
            if (!Ui.Toggle(name, ref on)) continue;
            if (on) config.Channels.Add(group);
            else config.Channels.Remove(group);
        }

        Ui.Gap();
        if (ImGui.Button("Forget the chat")) log.Clear();
        Ui.Note("The last 200 lines are kept while you play. They are never saved to a file.");
    }

    private async Task FindModels()
    {
        looking = true;
        modelNote = "Looking...";
        try
        {
            models = await local.Models(closing.Token);
            modelNote = models.Count switch
            {
                0 => "The program is running, but there is no model yet.",
                1 => "Found 1 model.",
                _ => $"Found {models.Count} models.",
            };
        }
        catch (ReplyException e)
        {
            modelNote = e.Message;
        }
        catch (OperationCanceledException)
        {
            modelNote = "It took too long to answer.";
        }
        finally
        {
            looking = false;
        }
    }
}
