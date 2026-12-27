using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Abspielen, Stopp und Schleife in Piano-Roll, Drum-Editor und Audio-Editor: spielt den Clip, den man gerade bearbeitet,
/// während der Song steht. Änderungen sind sofort zu hören. Startet der Song, hört der Clip auf.
/// </summary>
public sealed class ClipAuditionViewModel : ObservableObject
{
    private readonly Func<PlaybackEngine?> _engineProvider;
    private readonly Func<ClipViewModel?> _editedClipProvider;
    private readonly Action _stopSong;
    private readonly Action<bool> _loopingChanged;
    private readonly Action<TrackViewModel> _started;
    private PlaybackEngine? _playingEngine;
    private TrackViewModel? _playingTrack;
    private double _playingStartBeat;

    /// <summary>Erzeugt die Clip-Wiedergabe.</summary>
    /// <param name="engineProvider">Aktuelle Engine.</param>
    /// <param name="editedClipProvider">Clip im sichtbaren Editor.</param>
    /// <param name="stopSong">Hält den Song an.</param>
    /// <param name="isLooping">Schleife ein (gespeicherte Einstellung).</param>
    /// <param name="loopingChanged">Schleife umgeschaltet (speichern).</param>
    /// <param name="started">Ein Clip dieser Spur beginnt zu spielen.</param>
    internal ClipAuditionViewModel(Func<PlaybackEngine?> engineProvider, Func<ClipViewModel?> editedClipProvider, Action stopSong, bool isLooping, Action<bool> loopingChanged, Action<TrackViewModel> started)
    {
        _engineProvider = engineProvider;
        _editedClipProvider = editedClipProvider;
        _stopSong = stopSong;
        IsLooping = isLooping;
        _loopingChanged = loopingChanged;
        _started = started;
        ToggleCommand = new AsyncRelayCommand(toggleAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions);
    }

    /// <summary>Spielt den Clip im Editor von vorn oder hält ihn an.</summary>
    public IAsyncRelayCommand ToggleCommand { get; }

    /// <summary>True, solange der Clip spielt.</summary>
    public bool IsPlaying { get; private set => SetProperty(ref field, value); }

    /// <summary>Den Clip wiederholen; aus = einmal bis zum Ende.</summary>
    public bool IsLooping
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                if (_engineProvider() is { } engine)
                {
                    engine.IsClipAuditionLooping = value;
                }

                _loopingChanged?.Invoke(value);
            }
        }
    }

    /// <summary>Stelle in Schlägen ab Clip-Anfang; −1, wenn gerade nicht dieser Clip spielt.</summary>
    /// <param name="clip">Clip.</param>
    public double BeatOf(ClipViewModel? clip)
        => IsPlaying && clip is not null && isPlayingClip(clip) ? _playingEngine?.ClipAuditionBeat ?? -1.0 : -1.0;

    /// <summary>Hält den Clip an.</summary>
    public void Stop()
    {
        _playingEngine?.StopClipAudition();
        IsPlaying = false;
        _playingTrack = null;
    }

    /// <summary>Übernimmt den Stand der Engine (einmal je Bild): Ende erreicht, Song gestartet oder anderer Clip im Editor.</summary>
    internal void Refresh()
    {
        if (!IsPlaying || ToggleCommand.IsRunning)
        {
            return;
        }

        if (!ReferenceEquals(_playingEngine, _engineProvider()) || (_editedClipProvider() is { } clip && !isPlayingClip(clip)))
        {
            Stop();
        }
        else if (_playingEngine?.IsClipAuditionActive != true)
        {
            IsPlaying = false;
            _playingTrack = null;
        }
    }

    /// <summary>Noten im Editor geändert (auch schon während des Ziehens): sofort hörbar.</summary>
    /// <param name="clip">Bearbeiteter Clip.</param>
    internal void NotifyNotesEdited(ClipViewModel? clip)
    {
        if (IsPlaying && clip is { IsAudio: false } && isPlayingClip(clip))
        {
            _playingEngine?.RefreshClipAudition(clip.Track.Runtime, clip.Definition);
        }
    }

    // Derselbe Clip auch nach „Rückgängig“: Dann ist es ein neues Objekt an derselben Stelle derselben Spur.
    private bool isPlayingClip(ClipViewModel clip) => ReferenceEquals(clip.Track, _playingTrack) && Math.Abs(clip.StartBeat - _playingStartBeat) < 1e-6;

    private async Task toggleAsync()
    {
        if (IsPlaying)
        {
            Stop();
            return;
        }

        if (_engineProvider() is not { } engine || _editedClipProvider() is not { } clip)
        {
            return;
        }

        if (engine.IsPlaying)
        {
            _stopSong();
        }

        _playingEngine = engine;
        _playingTrack = clip.Track;
        _playingStartBeat = clip.StartBeat;
        engine.IsClipAuditionLooping = IsLooping;
        IsPlaying = true;
        _started(clip.Track);
        await engine.StartClipAuditionAsync(clip.Track.Runtime, clip.Definition).ConfigureAwait(true);
    }
}
