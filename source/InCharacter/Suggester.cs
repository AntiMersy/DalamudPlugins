using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;

namespace InCharacter;

/// <summary>Knows which line is answered and gets the replies for it.</summary>
internal sealed class Suggester : IDisposable
{
    /// <summary>People often write a few lines in a row, so replies wait until it is quiet.</summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(3);

    private readonly Configuration config;
    private readonly ChatLog log;
    private readonly Dictionary<Source, IReplySource> sources;

    private CancellationTokenSource? running;
    private DateTime? due;

    internal Suggester(Configuration config, ChatLog log, LocalSource local, OnlineSource deepSeek, OnlineSource tokenHarbor)
    {
        this.config = config;
        this.log = log;
        sources = new Dictionary<Source, IReplySource>
        {
            [Source.Phrases] = new PhraseSource(),
            [Source.Local] = local,
            [Source.Claude] = new ClaudeSource(config),
            [Source.DeepSeek] = deepSeek,
            [Source.TokenHarbor] = tokenHarbor,
        };
        log.Added += OnAdded;
        log.Cleared += Forget;
        Service.Framework.Update += OnUpdate;
    }

    /// <summary>The line to answer.</summary>
    internal ChatLine? Target { get; private set; }

    /// <summary>The player chose the line, so newer lines do not take its place.</summary>
    internal bool Pinned { get; private set; }

    /// <summary>What should happen in the reply, in the player's words.</summary>
    internal string Wish { get; set; } = string.Empty;

    internal IReadOnlyList<Reply> Replies { get; private set; } = [];

    /// <summary>The line the replies are for. It stays the same when a newer line comes in.</summary>
    internal ChatLine? Answered { get; private set; }

    internal string? Problem { get; private set; }

    internal bool Busy => running != null;

    /// <summary>Set by the window. Nothing happens by itself while it is closed or the mouse is on the replies.</summary>
    internal bool Watching { get; set; }

    internal void Choose(ChatLine line)
    {
        if (Pinned && Target == line)
        {
            Pinned = false;
            return;
        }

        Aim(line);
        Pinned = true;
    }

    /// <summary>Goes back to answering the newest line.</summary>
    internal void Unpin() => Pinned = false;

    internal void Ask()
    {
        due = null;
        if (Target is not { } target || !Service.Player.IsLoaded) return;
        Stop();
        Problem = null;
        if (config.Tones.Count == 0)
        {
            Problem = "Choose at least one mood.";
            return;
        }

        var character = Self.Character(config);
        var writing = config.Writing == Writing.Emote && !Channels.IsNearby(target.Kind) ? Writing.Mixed : config.Writing;
        var request = new ReplyRequest(
            Self.Name(character),
            Service.Player.CharacterName,
            Self.Kind(),
            Self.Pronouns(character),
            character,
            Self.Place(),
            ChatLog.Conversation(log.Lines, target, config.ContextLines),
            target,
            config.Tones.Order().ToList(),
            writing,
            config.Length,
            Wish);
        var source = sources[config.Source];
        var cancel = running = new CancellationTokenSource();
        _ = Task.Run(() => source.Write(request, cancel.Token), cancel.Token)
            .ContinueWith(task => Service.Framework.RunOnFrameworkThread(() => Finish(task, target, cancel)), TaskScheduler.Default);
    }

    internal void Stop()
    {
        running?.Cancel();
        running = null;
    }

    public void Dispose()
    {
        Service.Framework.Update -= OnUpdate;
        log.Added -= OnAdded;
        log.Cleared -= Forget;
        Stop();
    }

    private void Finish(Task<List<Reply>> task, ChatLine target, CancellationTokenSource cancel)
    {
        // Another request took its place, or the player stopped it.
        var current = running == cancel;
        cancel.Dispose();
        if (!current)
        {
            _ = task.Exception;
            return;
        }

        running = null;
        if (task.IsCompletedSuccessfully)
        {
            Replies = task.Result;
            Answered = target;
            return;
        }

        var error = task.Exception?.GetBaseException();
        var known = task.Exception?.InnerExceptions.OfType<ReplyException>().FirstOrDefault();
        Problem = known?.Message ?? (task.IsCanceled ? "It took too long, so it was stopped. Try again." : "Something went wrong. The log has the details.");
        if (error != null && known?.InnerException != null) Service.Log.Warning(error, "No replies: {Problem}", Problem);
        else if (error != null && known == null) Service.Log.Error(error, "No replies");
    }

    private void OnAdded(ChatLine line)
    {
        if (line.Mine || Pinned) return;
        Aim(line);
        if (config.Automatic) due = DateTime.Now + Quiet;
    }

    private void OnUpdate(IFramework framework)
    {
        if (due is not { } time || DateTime.Now < time || !Watching || Busy) return;
        if (config.Automatic) Ask();
        else due = null;
    }

    private void Aim(ChatLine line)
    {
        if (Target == line) return;
        Target = line;
        Problem = null;
    }

    private void Forget()
    {
        Stop();
        due = null;
        Target = null;
        Pinned = false;
        Replies = [];
        Answered = null;
        Problem = null;
    }
}
