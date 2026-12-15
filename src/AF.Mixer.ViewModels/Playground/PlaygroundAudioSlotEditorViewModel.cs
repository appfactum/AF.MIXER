using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Ein Eintrag der Auswahl „Dehnung“.</summary>
/// <param name="Mode">Verfahren.</param>
/// <param name="Name">Anzeige.</param>
public sealed record PlaygroundStretchModeItem(AudioStretchMode Mode, string Name);

/// <summary>
/// Reiter „Sequenz“ eines Audio-Körpers: Wellenform der Datei mit dem Ausschnitt des Loops, Länge in Takten,
/// Start-Versatz, Pegel, Tempo der Datei, Tonart folgen und Verfahren der Dehnung.
/// </summary>
public sealed class PlaygroundAudioSlotEditorViewModel : ObservableObject
{
    /// <summary>Punkte der Wellenform (Min/Max-Paare) über die ganze Datei.</summary>
    public const int PeakCount = 400;

    private readonly PlaygroundViewModel _owner;
    private readonly ILocalizationService _localization;
    private PlaygroundSlotViewModel? _slot;
    private double _fileBeats;

    internal PlaygroundAudioSlotEditorViewModel(PlaygroundViewModel owner, ILocalizationService localization)
    {
        _owner = owner;
        _localization = localization;
        StretchModes = [.. Enum.GetValues<AudioStretchMode>().Select(mode => new PlaygroundStretchModeItem(mode, localization["Play_AudioStretch" + mode]))];
    }

    /// <summary>True, wenn ein Audio-Platz geöffnet ist.</summary>
    public bool HasAudio => _slot?.Definition.IsAudio == true;

    /// <summary>Farbe des Körpers (Ressourcenschlüssel) für die Wellenform.</summary>
    public string ColorResourceKey => _slot?.Body.ColorResourceKey ?? string.Empty;

    /// <summary>Min/Max-Paare der Datei (−1 … 1), leer ohne Datei.</summary>
    public IReadOnlyList<float> Peaks { get; private set => SetProperty(ref field, value); } = [];

    /// <summary>Beginn des Loops als Anteil der Datei (0 … 1).</summary>
    public double RegionStart { get; private set => SetProperty(ref field, value); }

    /// <summary>Länge des Loops als Anteil der Datei (0 … 1, kann über das Ende hinausreichen).</summary>
    public double RegionLength { get; private set => SetProperty(ref field, value); }

    /// <summary>Dateiname.</summary>
    public string FileName { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Länge der Datei in Schlägen (im Tempo der Datei).</summary>
    public double FileBeats => _fileBeats;

    /// <summary>Beginn in der Datei in Schlägen (Schritt 1/4 Schlag).</summary>
    public double StartOffsetBeats
    {
        get => _slot?.Definition.StartOffsetBeats ?? 0.0;
        set
        {
            double clamped = Math.Clamp(Math.Round(value * 4.0) / 4.0, 0.0, Math.Max(0.0, _fileBeats - 0.25));
            update(definition => definition.StartOffsetBeats = clamped);
        }
    }

    /// <summary>Pegel in dB (−24 … +12).</summary>
    public double GainDecibels
    {
        get => _slot?.Definition.GainDecibels ?? 0.0;
        set => update(definition => definition.GainDecibels = Math.Clamp(Math.Round(value * 2.0) / 2.0, -24.0, 12.0));
    }

    /// <summary>Tempo der Datei in BPM (bei geschätztem Tempo hier richtigstellen).</summary>
    public double SourceTempo
    {
        get => _slot?.Definition.SourceTempoBeatsPerMinute ?? 120.0;
        set => update(definition =>
        {
            definition.SourceTempoBeatsPerMinute = Math.Clamp(Math.Round(value * 10.0) / 10.0, 40.0, 300.0);
            definition.IsTempoEstimated = false;
            definition.IsLengthUncertain = false;
        });
    }

    /// <summary>Text des Tempos.</summary>
    public string SourceTempoText => string.Format(_localization.CurrentCulture, "{0:0.#} BPM", SourceTempo);

    /// <summary>True, wenn die Datei eine Tonart hat (sonst ist „Tonart folgen“ gesperrt).</summary>
    public bool HasKey => _slot?.Definition.SourceKeyRootPitchClass is not null;

    /// <summary>Tonart der Datei als Text (leer ohne).</summary>
    public string KeyText => _slot?.Definition.SourceKeyRootPitchClass is { } root
        ? PlaygroundMusic.KeyName(root, _slot.Definition.SourceIsMinor, _localization.CurrentCulture)
        : _localization["Play_AudioNoKey"];

    /// <summary>Auf die Tonart des Spielplatzes transponieren.</summary>
    public bool FollowsKey
    {
        get => _slot?.Definition.FollowsKey ?? false;
        set => update(definition => definition.FollowsKey = value && definition.SourceKeyRootPitchClass is not null);
    }

    /// <summary>Verfahren der Dehnung zur Auswahl.</summary>
    public IReadOnlyList<PlaygroundStretchModeItem> StretchModes { get; }

    /// <summary>Gewähltes Verfahren.</summary>
    public PlaygroundStretchModeItem? SelectedStretchMode
    {
        get => _slot is null ? null : StretchModes.FirstOrDefault(item => item.Mode == _slot.Definition.StretchMode);
        set
        {
            if (value is not null)
            {
                update(definition => definition.StretchMode = value.Mode);
            }
        }
    }

    /// <summary>Öffnet einen Platz (null oder Noten-Platz: leer).</summary>
    internal void Open(PlaygroundSlotViewModel? slot)
    {
        _slot = slot is { Definition.IsAudio: true } ? slot : null;
        Peaks = [];
        _fileBeats = 0;
        FileName = _slot is null ? string.Empty : Path.GetFileName(_slot.Definition.AudioFilePath);
        if (_slot is not null)
        {
            try
            {
                AudioSource source = AudioSourceCache.Shared.Load(_owner.ResolveAudioPath(_slot.Definition.AudioFilePath));
                Peaks = peaksOf(source);
                _fileBeats = source.DurationSeconds * Math.Max(1.0, _slot.Definition.SourceTempoBeatsPerMinute) / 60.0;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Peaks = [];
            }
        }

        raiseAll();
    }

    // Änderung übernehmen: Engine (neu rechnen), Platz-Karte, Projekt.
    private void update(Action<PlaygroundSlotDefinition> change)
    {
        if (_slot is not { } slot)
        {
            return;
        }

        change(slot.Definition);
        _owner.SlotContentChanged(slot);
        raiseAll();
    }

    private void raiseAll()
    {
        if (_slot is { } slot && _fileBeats > 0)
        {
            RegionStart = Math.Clamp(slot.Definition.StartOffsetBeats / _fileBeats, 0.0, 1.0);
            RegionLength = slot.Definition.LengthBeats / _fileBeats;
        }
        else
        {
            RegionStart = 0;
            RegionLength = 0;
        }

        OnPropertyChanged(nameof(HasAudio));
        OnPropertyChanged(nameof(ColorResourceKey));
        OnPropertyChanged(nameof(RegionText));
        OnPropertyChanged(nameof(FileBeats));
        OnPropertyChanged(nameof(StartOffsetBeats));
        OnPropertyChanged(nameof(GainDecibels));
        OnPropertyChanged(nameof(SourceTempo));
        OnPropertyChanged(nameof(SourceTempoText));
        OnPropertyChanged(nameof(HasKey));
        OnPropertyChanged(nameof(KeyText));
        OnPropertyChanged(nameof(FollowsKey));
        OnPropertyChanged(nameof(SelectedStretchMode));
    }

    // Min/Max-Paare über die ganze Datei (linker und rechter Kanal zusammen).
    private static float[] peaksOf(AudioSource source)
    {
        float[] peaks = new float[PeakCount * 2];
        int frames = source.FrameCount;
        if (frames == 0)
        {
            return peaks;
        }

        for (int peakIndex = 0; peakIndex < PeakCount; peakIndex++)
        {
            int start = (int)((long)peakIndex * frames / PeakCount);
            int end = Math.Max(start + 1, (int)((long)(peakIndex + 1) * frames / PeakCount));
            float minimum = 0f;
            float maximum = 0f;
            for (int frameIndex = start; frameIndex < end && frameIndex < frames; frameIndex++)
            {
                float value = 0.5f * (source.Left[frameIndex] + source.Right[frameIndex]);
                minimum = MathF.Min(minimum, value);
                maximum = MathF.Max(maximum, value);
            }

            peaks[peakIndex * 2] = minimum;
            peaks[(peakIndex * 2) + 1] = maximum;
        }

        return peaks;
    }

    /// <summary>Text der Region („Takt 1 – 3 der Datei“) für die Anzeige.</summary>
    public string RegionText => _slot is { } slot
        ? string.Format(_localization.CurrentCulture, _localization["Play_AudioRegion"], (slot.Definition.StartOffsetBeats / 4.0) + 1.0, _fileBeats / 4.0)
        : string.Empty;
}
