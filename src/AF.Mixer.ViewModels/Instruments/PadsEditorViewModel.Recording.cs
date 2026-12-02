using System.Globalization;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Audio;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Aufnahme aufs Pad (Seite „Pads“, ab Standard): Aufnahme mit Pegelschwelle aus Eingang oder Summe, Rückblick
/// (die letzten Sekunden, auch ohne laufende Aufnahme) und Resampling des gewählten Pads. Jede Aufnahme wird aufgeräumt
/// (Stille weg, Spitze −1 dBFS, kurze Blenden), im Klang-Ordner des Projekts gespeichert und aufs gewählte Pad gelegt –
/// ist es belegt, aufs nächste freie.
/// </summary>
public sealed partial class PadsEditorViewModel
{
    private const double MaximumRecordingSeconds = 30.0;
    private const double StopAfterSilenceSeconds = 2.0;
    private int _recordingSourceIndex;
    private double _recordingThreshold = -40.0;
    private int _retroSecondsIndex = 1;
    private string _recordingStatus = string.Empty;
    private bool _isAwaitingRecording;
    private bool _shownIsRecording;

    /// <summary>Längen des Rückblicks in Sekunden.</summary>
    public static IReadOnlyList<double> RetroSeconds { get; } = [5.0, 10.0, 30.0, 60.0];

    /// <summary>Quellen der Aufnahme (Eingang, Summe).</summary>
    public IReadOnlyList<string> RecordingSourceNames => [Text("Pads_RecordFromInput"), Text("Pads_RecordFromMaster")];

    /// <summary>Längen des Rückblicks als Text.</summary>
    public IReadOnlyList<string> RetroLengthNames => [.. RetroSeconds.Select(seconds => seconds.ToString("0", Culture) + " s")];

    /// <summary>Gewählte Quelle (0 = Eingang, 1 = Summe).</summary>
    public int RecordingSourceIndex
    {
        get => _recordingSourceIndex;
        set
        {
            if (value >= 0)
            {
                SetProperty(ref _recordingSourceIndex, Math.Clamp(value, 0, 1));
            }
        }
    }

    /// <summary>Pegelschwelle in dBFS (−70 … 0): die Aufnahme beginnt, sobald der Pegel sie überschreitet.</summary>
    public double RecordingThreshold
    {
        get => _recordingThreshold;
        set
        {
            if (SetProperty(ref _recordingThreshold, Math.Clamp(value, -70.0, 0.0)))
            {
                OnPropertyChanged(nameof(RecordingThresholdText));
            }
        }
    }

    /// <summary>Pegelschwelle als Text.</summary>
    public string RecordingThresholdText => _recordingThreshold.ToString("0", Culture) + " dB";

    /// <summary>Gewählte Länge des Rückblicks (Index in <see cref="RetroSeconds"/>).</summary>
    public int RetroSecondsIndex
    {
        get => _retroSecondsIndex;
        set
        {
            if (value >= 0)
            {
                SetProperty(ref _retroSecondsIndex, Math.Clamp(value, 0, RetroSeconds.Count - 1));
            }
        }
    }

    /// <summary>Zustand der Aufnahme („wartet auf Pegel“, „nimmt auf … 2,4 s“ oder leer).</summary>
    public string RecordingStatus
    {
        get => _recordingStatus;
        private set => SetProperty(ref _recordingStatus, value);
    }

    /// <summary>Aufnahme ist bereit oder läuft (Schaltfläche zeigt „Stopp“).</summary>
    public bool IsRecording => Capture()?.Recorder.State is PadsRecorderState.Armed or PadsRecorderState.Recording;

    /// <summary>Aufnahme bereit machen bzw. beenden.</summary>
    public IRelayCommand RecordCommand { get; private set; } = null!;

    /// <summary>Die letzten Sekunden aufs Pad (Rückblick).</summary>
    public IRelayCommand RetroCommand { get; private set; } = null!;

    /// <summary>Das gewählte Pad samt Hüllkurve, Filter und Effekten als neuen Klang aufs nächste freie Pad.</summary>
    public IRelayCommand ResampleCommand { get; private set; } = null!;

    private void InitializeRecording()
    {
        RecordCommand = new RelayCommand(ToggleRecording);
        RetroCommand = new RelayCommand(TakeRetro);
        ResampleCommand = new RelayCommand(ResampleSelectedPad, () => SelectedPad.HasSound);
    }

    private PadsCapture? Capture() => _services?.Capture?.Invoke();

    private PadsRecordingSource RecordingSource => _recordingSourceIndex == 0 ? PadsRecordingSource.Input : PadsRecordingSource.Master;

    private void ToggleRecording()
    {
        if (Capture() is not { } capture)
        {
            _services?.ReportStatus(Text("Pads_RecordUnavailable"));
            return;
        }

        if (capture.Recorder.State is PadsRecorderState.Armed or PadsRecorderState.Recording)
        {
            capture.Recorder.Stop();
            AdoptRecording(capture);
        }
        else
        {
            capture.Source = RecordingSource;
            capture.Recorder.Arm(_recordingThreshold, MaximumRecordingSeconds, StopAfterSilenceSeconds);
            _isAwaitingRecording = true;
        }

        RefreshRecording();
    }

    // Aus der Live-Aktualisierung (30 Hz): Zustand anzeigen, eine von selbst beendete Aufnahme übernehmen.
    private void RefreshRecording()
    {
        if (!_isAwaitingRecording || Capture() is not { } capture)
        {
            RecordingStatus = string.Empty;
            RaiseIsRecordingIfChanged();
            return;
        }

        switch (capture.Recorder.State)
        {
            case PadsRecorderState.Armed:
                RecordingStatus = Text("Pads_RecordArmed");
                break;
            case PadsRecorderState.Recording:
                RecordingStatus = string.Format(Culture, Text("Pads_RecordRunning"), capture.Recorder.RecordedFrames / capture.SampleRate);
                break;
            case PadsRecorderState.Finished:
                AdoptRecording(capture);
                break;
            default:
                _isAwaitingRecording = false;
                RecordingStatus = string.Empty;
                break;
        }

        RaiseIsRecordingIfChanged();
    }

    private void RaiseIsRecordingIfChanged()
    {
        bool isRecording = IsRecording;
        if (isRecording != _shownIsRecording)
        {
            _shownIsRecording = isRecording;
            OnPropertyChanged(nameof(IsRecording));
        }
    }

    private void AdoptRecording(PadsCapture capture)
    {
        _isAwaitingRecording = false;
        RecordingStatus = string.Empty;
        PadSample? sample = capture.Recorder.TakeRecording(RecordingName());
        capture.Recorder.Reset();
        if (sample is null || CleanUp(sample) is not { } cleaned)
        {
            _services?.ReportStatus(Text("Pads_RecordEmpty"));
            return;
        }

        PlaceOnPad(cleaned, preferSelected: true);
    }

    private void TakeRetro()
    {
        if (Capture() is not { } capture)
        {
            _services?.ReportStatus(Text("Pads_RecordUnavailable"));
            return;
        }

        if (capture.TakeRetro(RecordingSource, RetroSeconds[_retroSecondsIndex], RecordingName()) is not { } sample || CleanUp(sample) is not { } cleaned)
        {
            _services?.ReportStatus(Text("Pads_RetroEmpty"));
            return;
        }

        PlaceOnPad(cleaned, preferSelected: true);
    }

    private void ResampleSelectedPad()
    {
        if (!SelectedPad.HasSound)
        {
            return;
        }

        PadsParameters kit = PadsInstrument.PrepareForPlaying(_kit.Clone());
        string name = Pads[_selectedPad].Name + " " + Text("Pads_ResampleSuffix");
        PadSample rendered = PadsAudioTools.Resample(kit, [_selectedPad], name: name);
        if (CleanUp(rendered) is { } cleaned)
        {
            PlaceOnPad(cleaned with { Name = name }, preferSelected: false);
        }
    }

    // Aufräumen: Stille weg, Spitze −1 dBFS, 1 ms Einblenden und 10 ms Ausblenden (gegen Knacken); null bei Stille.
    private static PadSample? CleanUp(PadSample sample)
    {
        PadSample trimmed = PadsAudioTools.TrimSilence(sample, -60.0);
        return trimmed.Length < 32 ? null : PadsAudioTools.Fade(PadsAudioTools.Normalize(trimmed, -1.0), 1.0, 10.0);
    }

    private string RecordingName() => string.Format(CultureInfo.InvariantCulture, "{0} {1:HHmmss}", Text("Pads_RecordingName"), DateTime.Now);

    // Speichert den Klang im Klang-Ordner und legt ihn aufs gewählte Pad (wenn leer und gewünscht) oder aufs nächste freie.
    private void PlaceOnPad(PadSample sample, bool preferSelected)
    {
        if (_services is null)
        {
            return;
        }

        int target = preferSelected && !SelectedPad.HasSound ? _selectedPad : FreePadAfter(_selectedPad);
        if (target < 0)
        {
            _services.ReportStatus(Text("Pads_SliceNoFreePads"));
            return;
        }

        string path = PadsSampleStore.Save(sample, _services.SampleFolder(), sample.Name);
        string name = Path.GetFileNameWithoutExtension(path);
        ChangeKit("record" + target.ToString(CultureInfo.InvariantCulture), kit =>
        {
            PadSettings pad = kit.Pads[target];
            pad.Name = name;
            pad.Layers = [new PadLayerSettings { Source = PadLayerSource.File, FilePath = path }];
            pad.LayerMode = PadLayerMode.Velocity;
        });
        SelectedPadIndex = target;
        _services.ReportStatus(string.Format(Culture, Text("Pads_RecordedToPad"), name, NoteName(_kit.Pads[target].NoteNumber)));
    }

    // Nächstes freies Pad nach einem Pad (ringsum über alle Bänke); −1, wenn alle belegt sind.
    private int FreePadAfter(int padIndex)
    {
        for (int offset = 1; offset < PadsParameters.PadCount; offset++)
        {
            int candidate = (padIndex + offset) % PadsParameters.PadCount;
            if (!_kit.Pads[candidate].HasSound)
            {
                return candidate;
            }
        }

        return -1;
    }
}
