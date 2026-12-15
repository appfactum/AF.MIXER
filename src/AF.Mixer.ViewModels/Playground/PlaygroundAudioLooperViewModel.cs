using System.Collections.ObjectModel;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Ein Eintrag der Eingangswahl (ein Kanal oder ein Stereo-Paar).</summary>
/// <param name="Channel">Erster Kanal (0 = Kanal 1).</param>
/// <param name="IsStereo">Paar aus diesem und dem folgenden Kanal.</param>
/// <param name="Name">Anzeige („Eingang 1“, „Eingang 1/2“).</param>
public sealed record PlaygroundInputItem(int Channel, bool IsStereo, string Name);

/// <summary>
/// Mikrofon-Looper im Play-Bereich eines Audio-Körpers: Eingang mit Pegel, Schwelle und Mithören, „Aufnahme scharf“,
/// Ersetzen oder Dazu, Takt-Kacheln mit Wellenform, Ziel-Platz und Speichern als WAV. Die Aufnahme selbst läuft im
/// Audio-Thread (<see cref="PlaygroundAudioCapture"/>); dieses Modell richtet sie ein und zeigt ihren Stand.
/// </summary>
public sealed class PlaygroundAudioLooperViewModel : ObservableObject, IPlaygroundLooper
{
    // Pegelanzeige: −60 dB … 0 dB; Abfall der Anzeige je Sekunde und Haltezeit der Übersteuerung.
    private const double MeterFloorDecibels = -60.0;
    private const double MeterFallPerSecond = 1.5;
    private const double ClipHoldSeconds = 1.0;
    private const int PeaksPerBar = 128;

    private readonly ILocalizationService _localization;
    private readonly int[] _shownVersions = new int[PlaygroundAudioCapture.MaximumBars];
    private PlaygroundEngine? _engine;
    private PlaygroundBodyViewModel? _body;
    private bool _isRecordingArea;
    private double _configuredTempo;
    private double _clipHoldUntil;
    private int _lockedMask;
    private int _preferredBarCount = 2;
    private int _chosenTarget = -1;

    internal PlaygroundAudioLooperViewModel(ILocalizationService localization)
    {
        _localization = localization;
        for (int slotIndex = 0; slotIndex < PlaygroundDefinition.SlotCount; slotIndex++)
        {
            Targets.Add(new PlaygroundLoopTargetViewModel(slotIndex));
        }

        ToggleBarLockCommand = new RelayCommand<PlaygroundLoopBarViewModel>(ToggleBarLock);
        ClearBarCommand = new RelayCommand<PlaygroundLoopBarViewModel>(ClearBar);
        ClearCommand = new RelayCommand(Clear, () => HasAudio);
        SaveCommand = new RelayCommand(() => SaveRequested?.Invoke(this, EventArgs.Empty), () => CanSave);
        SelectTargetCommand = new RelayCommand<PlaygroundLoopTargetViewModel>(target => SelectTarget(target?.Index ?? -1));
        rebuildBars();
    }

    /// <summary>Wird ausgelöst, wenn „Speichern“ gedrückt wurde.</summary>
    internal event EventHandler? SaveRequested;

    /// <inheritdoc />
    public ObservableCollection<PlaygroundLoopBarViewModel> Bars { get; } = [];

    /// <inheritdoc />
    public ObservableCollection<PlaygroundLoopTargetViewModel> Targets { get; } = [];

    /// <inheritdoc />
    public int BarCount
    {
        get => _preferredBarCount;
        set
        {
            int bars = value switch { <= 1 => 1, <= 2 => 2, <= 4 => 4, _ => 8 };
            if (bars == _preferredBarCount)
            {
                return;
            }

            _preferredBarCount = bars;
            OnPropertyChanged();
            rebuildBars();
            configure();
        }
    }

    /// <inheritdoc />
    public int TargetIndex { get; private set => SetProperty(ref field, value); } = -1;

    /// <summary>Nummer des Ziel-Platzes (ab 1).</summary>
    public int TargetNumber => TargetIndex + 1;

    /// <inheritdoc />
    public IRelayCommand<PlaygroundLoopBarViewModel> ToggleBarLockCommand { get; }

    /// <inheritdoc />
    public IRelayCommand<PlaygroundLoopBarViewModel> ClearBarCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ClearCommand { get; }

    /// <inheritdoc />
    public IRelayCommand SaveCommand { get; }

    /// <inheritdoc />
    public IRelayCommand<PlaygroundLoopTargetViewModel> SelectTargetCommand { get; }

    /// <summary>Eingänge zur Wahl (Kanäle und Stereo-Paare des Interfaces).</summary>
    public ObservableCollection<PlaygroundInputItem> Inputs { get; } = [];

    /// <summary>Gewählter Eingang.</summary>
    public PlaygroundInputItem? SelectedInput
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && _engine is { } engine && value is not null)
            {
                engine.AudioCapture.InputChannel = value.Channel;
                engine.AudioCapture.IsStereo = value.IsStereo;
            }
        }
    }

    /// <summary>Aufnahme scharf: nur dann wird mitgeschnitten.</summary>
    public bool IsArmed
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && _engine is { } engine)
            {
                engine.AudioCapture.IsArmed = value && _isRecordingArea;
            }
        }
    }

    /// <summary>Mithören (Vorgabe aus, gegen Rückkopplung über Lautsprecher).</summary>
    public bool IsMonitoring
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && _engine is { } engine)
            {
                engine.AudioCapture.IsMonitoring = value && _isRecordingArea;
            }
        }
    }

    /// <summary>„Dazu“ statt „Ersetzen“: neue Durchläufe kommen zum Takt hinzu.</summary>
    public bool IsOverdub
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsReplace));
                if (_engine is { } engine)
                {
                    engine.AudioCapture.IsOverdub = value;
                }
            }
        }
    }

    /// <summary>„Ersetzen“ (Vorgabe): ein gespielter Durchlauf ersetzt den Takt.</summary>
    public bool IsReplace
    {
        get => !IsOverdub;
        set => IsOverdub = !value;
    }

    /// <summary>Schwelle in dBFS (−70 … −10), je Audio-Körper gespeichert.</summary>
    public double ThresholdDecibels
    {
        get => _body?.Definition.InputThresholdDecibels ?? -40.0;
        set
        {
            double clamped = Math.Clamp(Math.Round(value), -70.0, -10.0);
            if (_body is { } body && Math.Abs(body.Definition.InputThresholdDecibels - clamped) > 0.01)
            {
                body.Definition.InputThresholdDecibels = clamped;
                ThresholdChanged?.Invoke(this, EventArgs.Empty);
            }

            if (_engine is { } engine)
            {
                engine.AudioCapture.ThresholdDecibels = clamped;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(ThresholdLevel));
            OnPropertyChanged(nameof(ThresholdText));
        }
    }

    /// <summary>Wird ausgelöst, wenn die Schwelle geändert wurde (Projekt geändert).</summary>
    internal event EventHandler? ThresholdChanged;

    /// <summary>Schwelle auf der Pegelanzeige (0 … 1).</summary>
    public double ThresholdLevel => levelOf(ThresholdDecibels);

    /// <summary>Schwelle als Text.</summary>
    public string ThresholdText => string.Format(_localization.CurrentCulture, "{0:0} dB", ThresholdDecibels);

    /// <summary>Eingangspegel 0 … 1 (−60 … 0 dBFS).</summary>
    public double InputLevel { get; private set => SetProperty(ref field, value); }

    /// <summary>True, solange der Eingang vor kurzem übersteuert hat.</summary>
    public bool IsClipping { get; private set => SetProperty(ref field, value); }

    /// <summary>True, wenn der Loop Aufnahme enthält.</summary>
    public bool HasAudio { get; private set => SetProperty(ref field, value); }

    /// <summary>True, wenn gespeichert werden kann (Aufnahme und freier Platz).</summary>
    public bool CanSave => HasAudio && TargetIndex >= 0;

    /// <summary>True, wenn das Interface Eingänge hat.</summary>
    public bool HasInputs => Inputs.Count > 0;

    /// <summary>Latenz, um die der Mitschnitt verschoben wird, als Text.</summary>
    public string LatencyText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Richtet die Aufnahme für den Körper ein (null oder außerhalb des Play-Bereichs: aus).</summary>
    internal void Attach(PlaygroundBodyViewModel? body, bool isPlayArea, PlaygroundEngine? engine, double tempo, double sampleRate, int blockSize, double latencyFrames, int inputChannels)
    {
        bool changed = !ReferenceEquals(body, _body) || isPlayArea != _isRecordingArea || !ReferenceEquals(engine, _engine);
        _body = body;
        _isRecordingArea = isPlayArea && body is not null && engine is not null;
        _engine = engine;
        rebuildInputs(inputChannels);
        if (engine is not null)
        {
            engine.AudioCapture.LatencyFrames = (long)latencyFrames;
            engine.AudioCapture.ThresholdDecibels = ThresholdDecibels;
            engine.AudioCapture.IsArmed = IsArmed && _isRecordingArea;
            engine.AudioCapture.IsMonitoring = IsMonitoring && _isRecordingArea;
            engine.AudioCapture.IsOverdub = IsOverdub;
        }

        LatencyText = string.Format(_localization.CurrentCulture, _localization["Play_MicLatency"], latencyFrames / Math.Max(1.0, sampleRate) * 1000.0);
        if (changed || Math.Abs(tempo - _configuredTempo) > 0.005)
        {
            _configuredTempo = tempo;
            configure(sampleRate, blockSize);
        }

        OnPropertyChanged(nameof(ThresholdDecibels));
        OnPropertyChanged(nameof(ThresholdLevel));
        OnPropertyChanged(nameof(ThresholdText));
        refreshTargets();
    }

    /// <summary>Nach einer Änderung an den Plätzen: Zielauswahl neu bestimmen.</summary>
    internal void RefreshTargets() => refreshTargets();

    /// <summary>Wählt einen freien Platz als Ziel.</summary>
    public void SelectTarget(int slotIndex)
    {
        if (_body is null || (uint)slotIndex >= (uint)_body.Slots.Count || _body.Slots[slotIndex].HasLoop)
        {
            return;
        }

        _chosenTarget = slotIndex;
        refreshTargets();
    }

    /// <summary>Schützt einen Takt vor dem Überschreiben oder gibt ihn frei.</summary>
    public void ToggleBarLock(PlaygroundLoopBarViewModel? bar)
    {
        if (bar is null)
        {
            return;
        }

        _lockedMask ^= 1 << bar.Index;
        bar.IsLocked = (_lockedMask & (1 << bar.Index)) != 0;
        _engine?.AudioCapture.SetLockedBars(_lockedMask);
    }

    /// <summary>Leert einen Takt.</summary>
    public void ClearBar(PlaygroundLoopBarViewModel? bar)
    {
        if (bar is not null)
        {
            _engine?.AudioCapture.ClearBar(bar.Index);
        }
    }

    /// <summary>Leert den ganzen Loop.</summary>
    public void Clear() => _engine?.AudioCapture.Clear();

    /// <summary>Kopie der Aufnahme (links, rechts) zum Speichern.</summary>
    internal (float[] Left, float[] Right) Snapshot() => _engine?.AudioCapture.Snapshot() ?? ([], []);

    /// <summary>Nach dem Speichern: Loop leeren, nächstes freies Ziel.</summary>
    internal void Saved()
    {
        _chosenTarget = -1;
        Clear();

        // Der Loop ist ab dem nächsten Block leer: Anzeige gleich mitziehen.
        foreach (PlaygroundLoopBarViewModel bar in Bars)
        {
            bar.Peaks = [];
            bar.RaiseHasNotes();
        }

        HasAudio = false;
        refreshTargets();
        OnPropertyChanged(nameof(CanSave));
    }

    /// <summary>Einmal je Bild: Pegel, Wellenformen neu aufgenommener Takte, Abspielkopf.</summary>
    internal void Refresh(double beat, double elapsedSeconds)
    {
        if (_engine is not { } engine || !_isRecordingArea)
        {
            InputLevel = 0;
            return;
        }

        PlaygroundAudioCapture capture = engine.AudioCapture;
        float peak = capture.TakeInputPeak();
        double level = levelOf(20.0 * Math.Log10(Math.Max(1e-6, peak)));
        InputLevel = Math.Max(level, InputLevel - (MeterFallPerSecond * elapsedSeconds));
        double now = Environment.TickCount64 / 1000.0;
        if (peak >= 0.99f)
        {
            _clipHoldUntil = now + ClipHoldSeconds;
        }

        IsClipping = now < _clipHoldUntil;
        int bars = capture.BarCount;
        double lengthBeats = Math.Max(1, bars) * PlaygroundEngine.BeatsPerBar;
        double position = ((beat % lengthBeats) + lengthBeats) % lengthBeats;
        int currentBar = (int)(position / PlaygroundEngine.BeatsPerBar);
        int recordingBar = capture.RecordingBar;
        bool isPassPlayed = capture.IsPassPlayed;
        long currentAbsoluteBar = (long)Math.Floor(beat / PlaygroundEngine.BeatsPerBar);
        for (int barIndex = 0; barIndex < Bars.Count && barIndex < bars; barIndex++)
        {
            PlaygroundLoopBarViewModel bar = Bars[barIndex];
            bar.IsCurrent = barIndex == currentBar;
            bar.Playhead = (position / PlaygroundEngine.BeatsPerBar) - barIndex;
            bar.IsRecordingPlayed = IsArmed && barIndex == recordingBar && isPassPlayed;
            long recorded = capture.RecordedPass(barIndex);
            bar.IsFreshAudio = recorded >= 0 && currentAbsoluteBar - recorded <= bars;
            int version = capture.BarVersion(barIndex);
            if (version != _shownVersions[barIndex])
            {
                _shownVersions[barIndex] = version;
                bar.Peaks = recorded >= 0 ? peaksOf(capture, barIndex) : [];
                bar.RaiseHasNotes();
            }
        }

        HasAudio = capture.HasAudio;
        OnPropertyChanged(nameof(CanSave));
        ClearCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
    }

    // Aufnahme neu einrichten (leer) – nach Körper-, Tempo- oder Längenwechsel.
    private void configure(double sampleRate = 0, int blockSize = 0)
    {
        if (_engine is not { } engine)
        {
            return;
        }

        double rate = sampleRate > 0 ? sampleRate : engine.SampleRate;
        int block = blockSize > 0 ? blockSize : engine.MaximumBlockSize;
        engine.AudioCapture.Configure(_isRecordingArea ? _body?.Runtime : null, BarCount, Math.Max(20.0, _configuredTempo), rate, block);
        engine.AudioCapture.SetLockedBars(_lockedMask & ((1 << BarCount) - 1));
        Array.Clear(_shownVersions);
        foreach (PlaygroundLoopBarViewModel bar in Bars)
        {
            bar.Peaks = [];
            bar.RaiseHasNotes();
        }

        HasAudio = false;
        OnPropertyChanged(nameof(CanSave));
    }

    private void rebuildBars()
    {
        Bars.Clear();
        for (int barIndex = 0; barIndex < _preferredBarCount; barIndex++)
        {
            Bars.Add(new PlaygroundLoopBarViewModel(barIndex) { IsLocked = (_lockedMask & (1 << barIndex)) != 0 });
        }
    }

    // Eingänge des Interfaces: jeder Kanal einzeln, dazu die Paare 1/2, 3/4 …
    private void rebuildInputs(int channelCount)
    {
        int count = Math.Clamp(channelCount, 0, 32);
        int expected = count + (count / 2);
        if (Inputs.Count == expected)
        {
            return;
        }

        PlaygroundInputItem? previous = SelectedInput;
        Inputs.Clear();
        for (int channel = 0; channel < count; channel++)
        {
            Inputs.Add(new PlaygroundInputItem(channel, false, string.Format(_localization.CurrentCulture, _localization["Play_MicInputMono"], channel + 1)));
        }

        for (int channel = 0; channel + 1 < count; channel += 2)
        {
            Inputs.Add(new PlaygroundInputItem(channel, true, string.Format(_localization.CurrentCulture, _localization["Play_MicInputStereo"], channel + 1, channel + 2)));
        }

        SelectedInput = Inputs.FirstOrDefault(item => item == previous) ?? Inputs.FirstOrDefault();
        OnPropertyChanged(nameof(HasInputs));
    }

    private void refreshTargets()
    {
        int target = -1;
        if (_body is { } body)
        {
            target = (uint)_chosenTarget < (uint)body.Slots.Count && !body.Slots[_chosenTarget].HasLoop
                ? _chosenTarget
                : PlaygroundViewModel.FirstEmptySlot(body)?.Index ?? -1;
        }

        for (int slotIndex = 0; slotIndex < Targets.Count; slotIndex++)
        {
            Targets[slotIndex].IsFilled = _body is { } current && slotIndex < current.Slots.Count && current.Slots[slotIndex].HasLoop;
            Targets[slotIndex].IsTarget = slotIndex == target;
        }

        TargetIndex = target;
        OnPropertyChanged(nameof(TargetNumber));
        OnPropertyChanged(nameof(CanSave));
        SaveCommand.NotifyCanExecuteChanged();
    }

    private static double levelOf(double decibels) => Math.Clamp((decibels - MeterFloorDecibels) / -MeterFloorDecibels, 0.0, 1.0);

    // Min/Max-Paare eines Takts aus dem Loop.
    private static float[] peaksOf(PlaygroundAudioCapture capture, int barIndex)
    {
        float[] left = capture.LoopLeft;
        float[] right = capture.LoopRight;
        int barFrames = capture.BarFrames;
        float[] peaks = new float[PeaksPerBar * 2];
        int start = barIndex * barFrames;
        for (int peakIndex = 0; peakIndex < PeaksPerBar; peakIndex++)
        {
            int from = start + (peakIndex * barFrames / PeaksPerBar);
            int to = start + ((peakIndex + 1) * barFrames / PeaksPerBar);
            float minimum = 0f;
            float maximum = 0f;
            for (int frameIndex = from; frameIndex < to && frameIndex < left.Length; frameIndex++)
            {
                float value = 0.5f * (left[frameIndex] + right[frameIndex]);
                minimum = MathF.Min(minimum, value);
                maximum = MathF.Max(maximum, value);
            }

            peaks[peakIndex * 2] = minimum;
            peaks[(peakIndex * 2) + 1] = maximum;
        }

        return peaks;
    }
}
