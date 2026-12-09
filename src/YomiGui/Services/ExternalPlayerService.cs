using System.Diagnostics;
using YomiGui.Models;
using YomiGui.Services.Provider;
using YomiGui.Services.Streaming;

namespace YomiGui.Services;

public enum PlayerState
{
    Starting,
    Playing,
    Finished,
    Failed,
    Stopped,
}

public sealed record ExternalPlayback(EpisodeRef Episode, PlayerState State, string Message, int Remaining)
{
    public bool IsActive => State is PlayerState.Starting or PlayerState.Playing;
}

/// <summary>Plays a queue of episodes in the local player, one after another.</summary>
public sealed class ExternalPlayerService(
    StreamResolver resolver,
    StreamRelay relay,
    SettingsStore settings,
    LibraryStore library,
    AppPaths paths,
    ILogger<ExternalPlayerService> logger) : IDisposable
{
    private readonly Lock _gate = new();
    private CancellationTokenSource? _session;
    private Task _worker = Task.CompletedTask;
    private ExternalPlayback? _current;

    public event Action? Changed;

    public ExternalPlayback? Current
    {
        get { lock (_gate) { return _current; } }
    }

    public void Play(IReadOnlyList<EpisodeRef> queue, PlaybackOptions options)
    {
        if (queue.Count == 0) return;
        Start(queue, (episode, started, cancellationToken) => PlayAsync(episode, options, started, cancellationToken));
    }

    /// <summary>
    /// Plays an address the app already serves, such as a torrent stream, in the local player.
    /// The address is resolved on the worker so a slow metadata fetch shows as Starting.
    /// </summary>
    public void PlayStream(EpisodeRef episode, Func<CancellationToken, Task<string>> address)
    {
        ArgumentNullException.ThrowIfNull(episode);
        ArgumentNullException.ThrowIfNull(address);
        Start([episode], (e, started, cancellationToken) => PlayAddressAsync(e, address, started, cancellationToken));
    }

    private void Start(IReadOnlyList<EpisodeRef> queue, Func<EpisodeRef, Action, CancellationToken, Task> play)
    {
        lock (_gate)
        {
            _session?.Cancel();
            var session = _session = new CancellationTokenSource();
            var previous = _worker;
            _current = new ExternalPlayback(queue[0], PlayerState.Starting, "Resolving stream...", queue.Count - 1);
            _worker = Task.Run(() => RunAsync(previous, queue, play, session));
        }

        Changed?.Invoke();
    }

    public void Stop()
    {
        lock (_gate) { _session?.Cancel(); }
    }

    public void Dismiss()
    {
        lock (_gate)
        {
            if (_current is { IsActive: true }) return;
            _current = null;
        }

        Changed?.Invoke();
    }

    public void Dispose() => Stop();

    private async Task RunAsync(Task previous, IReadOnlyList<EpisodeRef> queue, Func<EpisodeRef, Action, CancellationToken, Task> play, CancellationTokenSource session)
    {
        await previous;
        var index = 0;
        try
        {
            for (; index < queue.Count; index++)
            {
                var episode = queue[index];
                var remaining = queue.Count - index - 1;
                Publish(session, new ExternalPlayback(episode, PlayerState.Starting, "Resolving stream...", remaining));

                await play(episode,
                    () => Publish(session, new ExternalPlayback(episode, PlayerState.Playing, "Playing in your local player", remaining)),
                    session.Token);
            }

            Publish(session, new ExternalPlayback(queue[^1], PlayerState.Finished, "Player closed", 0));
        }
        catch (OperationCanceledException)
        {
            Publish(session, new ExternalPlayback(Episode(), PlayerState.Stopped, "Stopped", 0));
        }
        catch (Exception ex)
        {
            if (ex is not YomiException) logger.LogError(ex, "External playback failed");
            Publish(session, new ExternalPlayback(Episode(), PlayerState.Failed, ex.Message, 0));
        }

        EpisodeRef Episode() => queue[Math.Min(index, queue.Count - 1)];
    }

    private async Task PlayAsync(EpisodeRef episode, PlaybackOptions options, Action started, CancellationToken cancellationToken)
    {
        var current = settings.Current;
        var player = LocalPlayer.Locate(current, paths);
        var stream = await resolver.ResolveAsync(episode, options, cancellationToken);
        var session = relay.Open(rebaseTimestamps: true);
        string? subtitleFile = null;
        try
        {
            var subtitle = stream.SubtitleUrl is null ? null : relay.Address(session, stream.SubtitleUrl);
            if (stream.SubtitleUrl is not null && player.Kind == PlayerKind.Vlc)
            {
                // VLC does not load a subtitle from an address reliably, so it gets a file.
                var content = await relay.FetchAsync(session, stream.SubtitleUrl, cancellationToken);
                subtitleFile = subtitle = Path.Combine(Path.GetTempPath(), $"yomi-gui-{session.Token}.vtt");
                await File.WriteAllBytesAsync(subtitleFile, content.Body.ToArray(), cancellationToken);
            }

            var flags = new List<string>(CommandLine.Split(current.PlayerFlags));
            if (current.SkipIntro && player.Kind == PlayerKind.Mpv)
            {
                flags.AddRange(await SkipFlagsAsync(stream.MalId, episode.Episode, cancellationToken));
            }

            var startInfo = new ProcessStartInfo(player.Program);
            var title = $"{episode.Title} Episode {episode.Episode}";
            foreach (var argument in player.Arguments(relay.Address(session, stream.SelectedUrl), subtitle, title, flags))
            {
                startInfo.ArgumentList.Add(argument);
            }

            await RunPlayerAsync(startInfo, episode, started, cancellationToken);
        }
        finally
        {
            relay.Close(session.Token);
            if (subtitleFile is not null) File.Delete(subtitleFile);
        }
    }

    private async Task PlayAddressAsync(EpisodeRef episode, Func<CancellationToken, Task<string>> address, Action started, CancellationToken cancellationToken)
    {
        var current = settings.Current;
        var player = LocalPlayer.Locate(current, paths);
        var url = await address(cancellationToken);
        var flags = CommandLine.Split(current.PlayerFlags);

        var startInfo = new ProcessStartInfo(player.Program);
        foreach (var argument in player.Arguments(url, null, $"{episode.Title} Episode {episode.Episode}", flags))
        {
            startInfo.ArgumentList.Add(argument);
        }

        await RunPlayerAsync(startInfo, episode, started, cancellationToken);
    }

    private async Task RunPlayerAsync(ProcessStartInfo startInfo, EpisodeRef episode, Action started, CancellationToken cancellationToken)
    {
        try
        {
            string? lastError = null;
            var clock = Stopwatch.StartNew();
            var run = ProcessRunner.RunAsync(startInfo, _ => { }, line => { if (line.Length > 0) lastError = line; }, cancellationToken);
            if (!run.IsCompleted)
            {
                library.Record(episode);
                started();
            }

            var exitCode = await run;
            if (exitCode != 0 && clock.Elapsed < TimeSpan.FromSeconds(10))
            {
                throw new YomiException($"The player stopped with code {exitCode}. {lastError}".TrimEnd());
            }
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new YomiException($"The player could not be started: {ex.Message}");
        }
    }

    private static async Task<IReadOnlyList<string>> SkipFlagsAsync(int malId, string episode, CancellationToken cancellationToken)
    {
        var skip = ExecutableFinder.Find("ani-skip") ?? throw new YomiException("ani-skip is not installed. Turn off opening skipping in Settings.");
        var startInfo = new ProcessStartInfo(skip);
        foreach (var argument in new[] { "-i", malId.ToString(System.Globalization.CultureInfo.InvariantCulture), "-e", episode })
        {
            startInfo.ArgumentList.Add(argument);
        }

        var output = new System.Text.StringBuilder();
        await ProcessRunner.RunAsync(startInfo, line => output.Append(line).Append(' '), _ => { }, cancellationToken);
        return CommandLine.Split(output.ToString());
    }

    private void Publish(CancellationTokenSource session, ExternalPlayback playback)
    {
        lock (_gate)
        {
            // A newer request owns the status now.
            if (!ReferenceEquals(session, _session)) return;
            _current = playback;
        }

        Changed?.Invoke();
    }
}
