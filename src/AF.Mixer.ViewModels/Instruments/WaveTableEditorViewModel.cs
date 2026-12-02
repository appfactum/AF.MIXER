using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Wellen-Editor von AF Wave (Experte): die Wellen einer Tabelle als Leiste, Obertöne der gewählten Welle zeichnen,
/// Zwischenwellen erzeugen, Wellen hinzufügen und entfernen, normalisieren, WAV-Wavetables laden und Tabellen aus
/// eigenem Audio erzeugen. Jede Änderung legt die Tabelle als eigene Tabelle im Klang ab (das Projekt braucht die
/// Original-Datei danach nicht mehr).
/// </summary>
public sealed class WaveTableEditorViewModel : ObservableObject, IBarEditor
{
    /// <summary>Gezeichnete Obertöne.</summary>
    public const int HarmonicCount = 64;

    private const int FramePoints = 256;
    private const int StripPoints = 48;
    private readonly WaveEditorViewModel _editor;
    private int _selectedOscillator;
    private int _selectedFrame;
    private string _stripKey = string.Empty;
    private IReadOnlyList<float[]> _strip = [];
    private double[]? _drawnHarmonics;

    internal WaveTableEditorViewModel(WaveEditorViewModel editor)
    {
        _editor = editor;
        ImportWaveCommand = new RelayCommand(ImportWave, () => editor.FileDialogs is not null);
        FromAudioCommand = new RelayCommand(FromAudio, () => editor.FileDialogs is not null);
        InterpolateCommand = new RelayCommand(Interpolate, () => Table.FrameCount > 2 || Table.FrameCount == 1);
        NormalizeCommand = new RelayCommand(NormalizeFrames);
        AddFrameCommand = new RelayCommand(AddFrame, () => Table.FrameCount < Wavetable.MaximumFrameCount);
        RemoveFrameCommand = new RelayCommand(RemoveFrame, () => Table.FrameCount > 1);
        RevertCommand = new RelayCommand(Revert, () => Settings.CustomTable is not null);
    }

    /// <summary>Bearbeiteter Oszillator 0 … 2.</summary>
    public int SelectedOscillator
    {
        get => _selectedOscillator;
        set
        {
            if (SetProperty(ref _selectedOscillator, Math.Clamp(value, 0, WaveParameters.OscillatorCount - 1)))
            {
                _selectedFrame = 0;
                Refresh();
            }
        }
    }

    /// <summary>Oszillator A gewählt.</summary>
    public bool IsOscillatorA
    {
        get => _selectedOscillator == 0;
        set => SelectIf(value, 0);
    }

    /// <summary>Oszillator B gewählt.</summary>
    public bool IsOscillatorB
    {
        get => _selectedOscillator == 1;
        set => SelectIf(value, 1);
    }

    /// <summary>Oszillator C gewählt.</summary>
    public bool IsOscillatorC
    {
        get => _selectedOscillator == 2;
        set => SelectIf(value, 2);
    }

    /// <summary>Name der Tabelle.</summary>
    public string TableName => _editor.Oscillators[_selectedOscillator].TableName;

    /// <summary>Eigene Tabelle (sonst eine Werkstabelle).</summary>
    public bool IsCustom => Settings.CustomTable is not null;

    /// <summary>Zahl der Wellen.</summary>
    public int FrameCount => Table.FrameCount;

    /// <summary>Höchster Index für den Schieberegler.</summary>
    public int MaximumFrame => Table.FrameCount - 1;

    /// <summary>Gewählte Welle.</summary>
    public int SelectedFrame
    {
        get => Math.Min(_selectedFrame, Table.FrameCount - 1);
        set
        {
            int clamped = Math.Clamp(value, 0, Table.FrameCount - 1);
            if (value >= 0 && SetProperty(ref _selectedFrame, clamped))
            {
                _drawnHarmonics = null;
                OnPropertyChanged(nameof(CurrentFrame));
                OnPropertyChanged(nameof(CurrentFrames));
                OnPropertyChanged(nameof(SelectedFramePosition));
                OnPropertyChanged(nameof(Values));
                OnPropertyChanged(nameof(SelectedFrameText));
                OnPropertyChanged(nameof(HighlightedIndex));
            }
        }
    }

    /// <summary>
    /// Lage der gewählten Welle im Stapel, 0 (vorn) … 1 (hinten) – für die dreidimensionale Anzeige. Setzen wählt die
    /// nächstgelegene Welle (Ziehen in der Anzeige).
    /// </summary>
    public double SelectedFramePosition
    {
        get => Table.FrameCount <= 1 ? 0.0 : (double)SelectedFrame / (Table.FrameCount - 1);
        set
        {
            if (double.IsFinite(value) && Table.FrameCount > 1)
            {
                SelectedFrame = (int)Math.Round(Math.Clamp(value, 0.0, 1.0) * (Table.FrameCount - 1), MidpointRounding.AwayFromZero);
            }
        }
    }

    /// <summary>Nächste Welle wählen (Mausrad in der Anzeige).</summary>
    public IRelayCommand NextFrameCommand => _nextFrameCommand ??= new RelayCommand(() => SelectedFrame = Math.Min(Table.FrameCount - 1, SelectedFrame + 1));

    /// <summary>Vorige Welle wählen (Mausrad in der Anzeige).</summary>
    public IRelayCommand PreviousFrameCommand => _previousFrameCommand ??= new RelayCommand(() => SelectedFrame = Math.Max(0, SelectedFrame - 1));

    private RelayCommand? _nextFrameCommand;
    private RelayCommand? _previousFrameCommand;

    /// <summary>„Welle 12 von 64“.</summary>
    public string SelectedFrameText => string.Format(_editor.Culture, _editor.Text("Wave_FrameOf"), SelectedFrame + 1, Table.FrameCount);

    /// <summary>Alle Wellen klein (Leiste).</summary>
    public IReadOnlyList<float[]> Frames
    {
        get
        {
            string key = Settings.CustomTable?.Identifier ?? Settings.Table;
            if (key != _stripKey)
            {
                _stripKey = key;
                _strip = WaveDisplay.Stack(Table, Wavetable.MaximumFrameCount, StripPoints);
            }

            return _strip;
        }
    }

    /// <summary>Die gewählte Welle groß.</summary>
    public float[] CurrentFrame => Table.FrameCount == 1
        ? WaveDisplay.Frame(Table, 0.0, FramePoints)
        : WaveDisplay.Frame(Table, (double)SelectedFrame / (Table.FrameCount - 1), FramePoints, isStepped: true);

    /// <summary>Nur die gewählte Welle (für die große Anzeige).</summary>
    public IReadOnlyList<float[]> CurrentFrames => [CurrentFrame];

    /// <inheritdoc />
    public IReadOnlyList<double> Values
    {
        get
        {
            if (_drawnHarmonics is not null)
            {
                return _drawnHarmonics;
            }

            double[] magnitudes = Table.HarmonicMagnitudes(SelectedFrame, HarmonicCount);
            double peak = Math.Max(1e-9, magnitudes.Max());
            return [.. magnitudes.Select(value => value / peak)];
        }
    }

    /// <inheritdoc />
    public bool IsBipolar => false;

    /// <inheritdoc />
    public int HighlightedIndex => -1;

    /// <summary>WAV-Wavetable laden (Serum, Vital: 2048 Werte je Welle).</summary>
    public IRelayCommand ImportWaveCommand { get; }

    /// <summary>Tabelle aus eigenem Audio erzeugen (Gesang, Instrument).</summary>
    public IRelayCommand FromAudioCommand { get; }

    /// <summary>Zwischenwellen: überblendet zwischen erster, gewählter und letzter Welle.</summary>
    public IRelayCommand InterpolateCommand { get; }

    /// <summary>Jede Welle auf gleiche Lautstärke.</summary>
    public IRelayCommand NormalizeCommand { get; }

    /// <summary>Die gewählte Welle verdoppeln.</summary>
    public IRelayCommand AddFrameCommand { get; }

    /// <summary>Die gewählte Welle entfernen.</summary>
    public IRelayCommand RemoveFrameCommand { get; }

    /// <summary>Zurück zur Werkstabelle.</summary>
    public IRelayCommand RevertCommand { get; }

    private WaveOscillatorSettings Settings => _editor.Sound.Oscillators[_selectedOscillator];

    private Wavetable Table => WavetableLibrary.Get(Settings.Table, Settings.CustomTable);

    /// <inheritdoc />
    public void SetValue(int index, double value)
    {
        if ((uint)index >= HarmonicCount)
        {
            return;
        }

        double[] harmonics = [.. Values];
        harmonics[index] = Math.Round(Math.Clamp(value, 0.0, 1.0), 3);
        _drawnHarmonics = harmonics;
        OnPropertyChanged(nameof(Values));
    }

    /// <inheritdoc />
    public void EndEdit()
    {
        if (_drawnHarmonics is not { } harmonics)
        {
            return;
        }

        float[] frame = WavetableSynthesis.FromHarmonics(HarmonicCount, harmonic => harmonics[harmonic - 1]);
        int selected = SelectedFrame;
        StoreFrames("tables.harmonics", frames => frames[selected] = frame);
        _drawnHarmonics = null;
    }

    internal void Refresh()
    {
        _drawnHarmonics = null;
        _selectedFrame = Math.Min(_selectedFrame, Math.Max(0, Table.FrameCount - 1));
        OnPropertyChanged(string.Empty);
        ImportWaveCommand.NotifyCanExecuteChanged();
        FromAudioCommand.NotifyCanExecuteChanged();
        InterpolateCommand.NotifyCanExecuteChanged();
        AddFrameCommand.NotifyCanExecuteChanged();
        RemoveFrameCommand.NotifyCanExecuteChanged();
        RevertCommand.NotifyCanExecuteChanged();
    }

    private void SelectIf(bool isSelected, int oscillator)
    {
        if (isSelected)
        {
            SelectedOscillator = oscillator;
        }
    }

    private List<float[]> CopyFrames()
    {
        Wavetable table = Table;
        return [.. Enumerable.Range(0, table.FrameCount).Select(index => table.Frame(index).ToArray())];
    }

    private void StoreFrames(string mergeKey, Action<List<float[]>> edit)
    {
        List<float[]> frames = CopyFrames();
        edit(frames);
        if (frames.Count == 0)
        {
            return;
        }

        string name = IsCustom && !string.IsNullOrWhiteSpace(Settings.CustomTable!.Name) ? Settings.CustomTable.Name : TableName;
        StoreTable(mergeKey, WaveCustomTable.FromFrames(name, frames));
    }

    private void StoreTable(string mergeKey, WaveCustomTable table)
    {
        int oscillator = _selectedOscillator;
        _editor.Change(mergeKey, sound =>
        {
            sound.Oscillators[oscillator].CustomTable = table;
            sound.Oscillators[oscillator].Table = table.Identifier;
        });
    }

    private void ImportWave()
    {
        if (_editor.FileDialogs?.ShowOpenSoundFileDialog(SoundFileKind.Wavetable) is not string path)
        {
            return;
        }

        try
        {
            StoreTable("tables.import", WavetableLibrary.ImportWave(path));
            _selectedFrame = 0;
            Refresh();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            _editor.ReportStatus(string.Format(_editor.Culture, _editor.Text("Wave_ImportFailed"), Path.GetFileName(path)));
        }
    }

    private void FromAudio()
    {
        if (_editor.FileDialogs?.ShowOpenSoundFileDialog(SoundFileKind.Wavetable) is not string path)
        {
            return;
        }

        try
        {
            SampleData sample = WaveFileReader.Read(path);
            StoreTable("tables.audio", WavetableLibrary.FromAudio(sample.Name, sample.Samples, sample.SampleRate));
            _selectedFrame = 0;
            Refresh();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            _editor.ReportStatus(string.Format(_editor.Culture, _editor.Text("Wave_ImportFailed"), Path.GetFileName(path)));
        }
    }

    private void Interpolate()
    {
        int selected = SelectedFrame;
        StoreFrames("tables.interpolate", frames =>
        {
            int count = frames.Count == 1 ? 64 : frames.Count;
            List<float[]> keys = frames.Count == 1 ? [frames[0], frames[0]] : [frames[0]];
            if (selected > 0 && selected < frames.Count - 1)
            {
                keys.Add(frames[selected]);
            }

            if (frames.Count > 1)
            {
                keys.Add(frames[^1]);
            }

            float[][] morphed = WavetableSynthesis.Morph(count, keys);
            frames.Clear();
            frames.AddRange(morphed);
        });
    }

    private void NormalizeFrames()
        => StoreFrames("tables.normalize", frames =>
        {
            foreach (float[] frame in frames)
            {
                float peak = Math.Max(1e-6f, frame.Max(MathF.Abs));
                for (int index = 0; index < frame.Length; index++)
                {
                    frame[index] /= peak;
                }
            }
        });

    private void AddFrame()
    {
        int selected = SelectedFrame;
        StoreFrames("tables.add", frames => frames.Insert(selected + 1, (float[])frames[selected].Clone()));
        SelectedFrame = selected + 1;
    }

    private void RemoveFrame()
    {
        int selected = SelectedFrame;
        StoreFrames("tables.remove", frames => frames.RemoveAt(selected));
        SelectedFrame = Math.Max(0, selected - 1);
    }

    private void Revert()
    {
        int oscillator = _selectedOscillator;
        string factory = WavetableFactoryTables.Find(Settings.Table) is not null ? Settings.Table : WavetableFactoryTables.DefaultIdentifier;
        _editor.Change("tables.revert", sound =>
        {
            sound.Oscillators[oscillator].CustomTable = null;
            sound.Oscillators[oscillator].Table = factory;
        });
    }
}
