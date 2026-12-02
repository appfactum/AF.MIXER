using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Stems;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Art Chops: Wellenform mit Chops, Finden, 32 Pads in zwei Bänken, Werte je Chop, Tastatur-Modus.</summary>
public sealed partial class SamplerEditorViewModel
{
    /// <summary>Pads je Bank.</summary>
    public const int PadsPerBank = 16;

    private const int WaveformColumns = 6_000;
    private static readonly int[] FindCounts = [8, 16, 32];
    private readonly List<SamplerChopPadViewModel> _chopPads = [];
    private int _selectedChop;
    private int _selectedBank;
    private ChopFindMode _findMode = ChopFindMode.Best;
    private bool _isManualFind;
    private int _findCount = 16;
    private double _gridBeats = 4.0;
    private int _randomSeed = 1;
    private double _viewStart;
    private double _viewLength = 1.0;
    private IReadOnlyList<double> _songPeaks = [];
    private IReadOnlyList<IReadOnlyList<double>> _stemPeaks = [];
    private string _songPeaksKey = string.Empty;
    private string _stemPeaksKey = string.Empty;
    private readonly int[] _lastHits = new int[SamplerParameters.MaximumChops];

    /// <summary>Die 16 Pads der gewählten Bank (zwei Reihen zu acht).</summary>
    public IReadOnlyList<SamplerChopPadViewModel> BankPads => [.. _chopPads.Skip(_selectedBank * PadsPerBank).Take(PadsPerBank)];

    /// <summary>Alle 32 Pads.</summary>
    public IReadOnlyList<SamplerChopPadViewModel> ChopPads => _chopPads;

    /// <summary>Bank A (1–16) und B (17–32).</summary>
    public IReadOnlyList<SamplerChoiceViewModel> BankChoices { get; private set; } = [];

    /// <summary>Gewählte Bank 0 oder 1.</summary>
    public int SelectedBank
    {
        get => _selectedBank;
        set
        {
            int bank = Math.Clamp(value, 0, 1);
            if (SetProperty(ref _selectedBank, bank))
            {
                if (_selectedChop / PadsPerBank != bank)
                {
                    _selectedChop = bank * PadsPerBank;
                }

                RefreshChops();
            }
        }
    }

    /// <summary>Gewählter Chop 0 … 31.</summary>
    public int SelectedChopIndex
    {
        get => _selectedChop;
        set
        {
            int chop = Math.Clamp(value, 0, SamplerParameters.MaximumChops - 1);
            if (SetProperty(ref _selectedChop, chop))
            {
                if (chop / PadsPerBank != _selectedBank)
                {
                    _selectedBank = chop / PadsPerBank;
                    OnPropertyChanged(nameof(SelectedBank));
                }

                KeepSelectedChopInView();
                RefreshChops();
            }
        }
    }

    /// <summary>Der gewählte Chop; null bei leerem Pad.</summary>
    public SamplerChopSettings? SelectedChop => ChopAt(_selectedChop);

    /// <summary>Das gewählte Pad hat einen Chop.</summary>
    public bool HasSelectedChop => SelectedChop is not null;

    /// <summary>„Chop 5“.</summary>
    public string SelectedChopTitle => string.Format(Culture, Text("Sampler_ChopTitle"), _selectedChop + 1);

    /// <summary>„Takt 17.1 · 1 Schlag · Taste E1“ bzw. „Leeres Pad · Taste E1“.</summary>
    public string SelectedChopText => SelectedChop is { } chop
        ? string.Join(" · ", PositionText(chop.Start), LengthText(chop.End - chop.Start), string.Format(Culture, Text("Sampler_KeyValue"), NoteName(ChopKey(_selectedChop))))
        : Text("Sampler_EmptyPad") + " · " + string.Format(Culture, Text("Sampler_KeyValue"), NoteName(ChopKey(_selectedChop)));

    /// <summary>Farbe des gewählten Chops.</summary>
    public string SelectedChopColorKey => ChopColorKey(_selectedChop);

    /// <summary>Regler des gewählten Chops: Tonart, Tempo, Pegel, Filter, Resonanz, Attack, Release.</summary>
    public IReadOnlyList<SamplerKnobViewModel> ChopKnobs { get; private set; } = [];

    /// <summary>Stems des gewählten Chops.</summary>
    public IReadOnlyList<SamplerStemToggleViewModel> ChopStems { get; private set; } = [];

    /// <summary>Halten oder Anstoßen.</summary>
    public IReadOnlyList<SamplerChoiceViewModel> ChopPlayChoices { get; private set; } = [];

    /// <summary>Der gewählte Chop spielt rückwärts.</summary>
    public bool IsChopReversed
    {
        get => SelectedChop?.IsReverse == true;
        set => ChangeChop("reverse", chop => chop.IsReverse = value);
    }

    /// <summary>„Gesang aus: nur die Begleitung“ – was die Stem-Auswahl des Chops bewirkt.</summary>
    public string ChopStemsNote
    {
        get
        {
            if (SelectedChop is not { } chop)
            {
                return string.Empty;
            }

            int mask = chop.StemMask & _sound.Song.StemMask;
            return mask == SamplerStems.AllStems ? Text("Sampler_ChopStemsAll")
                : mask == 0 ? Text("Sampler_ChopStemsNone")
                : mask == (SamplerStems.AllStems & ~SamplerStems.Bit(SamplerStem.Vocals)) ? Text("Sampler_ChopStemsNoVocals")
                : mask == SamplerStems.Bit(SamplerStem.Vocals) ? Text("Sampler_ChopStemsVocalsOnly")
                : mask == SamplerStems.Bit(SamplerStem.Drums) ? Text("Sampler_ChopStemsDrumsOnly")
                : Text("Sampler_ChopStemsSome");
        }
    }

    /// <summary>Der gewählte Chop liegt zusätzlich chromatisch auf den Tasten (Tastatur-Modus).</summary>
    public bool IsKeyboardMode
    {
        get => HasSelectedChop && _sound.KeyboardModeChop == _selectedChop;
        set
        {
            int chop = _selectedChop;
            ChangeSound("keyboardmode", sound => sound.KeyboardModeChop = value ? chop : -1);
        }
    }

    /// <summary>Grundton des Tastatur-Modus („C3“).</summary>
    public string KeyboardRootText
    {
        get => NoteName(_sound.KeyboardModeRootNote);
        set
        {
            if (ParseNote(value) is int key)
            {
                ChangeSound("keyboard.root", sound => sound.KeyboardModeRootNote = key);
            }
            else
            {
                RefreshChops();
            }
        }
    }

    /// <summary>„C3 bis C6“: Tastenbereich des Tastatur-Modus.</summary>
    public string KeyboardRangeText => string.Format(Culture, Text("Sampler_RangeValue"), NoteName(_sound.KeyboardModeLowNote), NoteName(_sound.KeyboardModeHighNote));

    /// <summary>„Chops 1–16 ab C1“.</summary>
    public string ChopKeysText
    {
        get
        {
            int last = LastChopIndex();
            return last < 0
                ? Text("Sampler_NoChops")
                : string.Format(Culture, Text("Sampler_ChopKeysValue"), last + 1, NoteName(_sound.ChopBaseNote));
        }
    }

    /// <summary>Finden: beste Stellen, Raster, Zufall, von Hand.</summary>
    public IReadOnlyList<SamplerChoiceViewModel> FindChoices { get; private set; } = [];

    /// <summary>Anzahl der gesuchten Chops (8, 16, 32).</summary>
    public IReadOnlyList<SamplerChoiceViewModel> FindCountChoices { get; private set; } = [];

    /// <summary>Raster (1/16 bis 2 Takte).</summary>
    public IReadOnlyList<SamplerChoiceViewModel> GridChoices { get; private set; } = [];

    /// <summary>Das Raster ist gewählt (Rasterweiten zeigen).</summary>
    public bool IsGridFind => !_isManualFind && _findMode == ChopFindMode.Grid;

    /// <summary>Von Hand: Klick in die Wellenform legt einen Chop.</summary>
    public bool IsManualFind => _isManualFind;

    /// <summary>„Neu finden“.</summary>
    public IRelayCommand FindChopsCommand { get; private set; } = null!;

    /// <summary>Alle Chops entfernen.</summary>
    public IRelayCommand ClearChopsCommand { get; private set; } = null!;

    /// <summary>Menü „Weiter verwenden“: Stems als Audiospur, als SFZ speichern.</summary>
    public IReadOnlyList<MenuEntryViewModel> ReuseMenu { get; private set; } = [];

    /// <summary>Wellenform des Songs: Paare aus Minimum und Maximum (6000 Spalten, genug für zehnfachen Zoom).</summary>
    public IReadOnlyList<double> SongPeaks => _songPeaks;

    /// <summary>Wellenformen der Stems (Gesang, Melodie, Bass, Drums: je Spalte der größte Betrag); leer ohne Stems.</summary>
    public IReadOnlyList<IReadOnlyList<double>> StemPeaks => _stemPeaks;

    /// <summary>Beginn des gezeigten Ausschnitts 0 … 1.</summary>
    public double ViewStart
    {
        get => _viewStart;
        set
        {
            double start = Math.Clamp(value, 0.0, Math.Max(0.0, 1.0 - _viewLength));
            if (SetProperty(ref _viewStart, start))
            {
                OnPropertyChanged(nameof(ViewEnd));
            }
        }
    }

    /// <summary>Länge des gezeigten Ausschnitts 0 … 1 (Zoom).</summary>
    public double ViewLength
    {
        get => _viewLength;
        set
        {
            double length = Math.Clamp(value, 0.01, 1.0);
            if (SetProperty(ref _viewLength, length))
            {
                ViewStart = _viewStart;
                OnPropertyChanged(nameof(ViewEnd));
            }
        }
    }

    /// <summary>Ende des gezeigten Ausschnitts.</summary>
    public double ViewEnd => _viewStart + _viewLength;

    /// <summary>Lage der ersten Eins als Anteil des Songs (Taktraster); negativ ohne Tempo.</summary>
    public double FirstBeatFraction => SongFrames > 0 && _sound.Song.TempoBeatsPerMinute > 0
        ? FirstBeatSample / (double)SongFrames
        : -1.0;

    /// <summary>Länge eines Schlags als Anteil des Songs; 0 ohne Tempo.</summary>
    public double BeatFraction => SongFrames > 0 && BeatSamples > 0 ? BeatSamples / SongFrames : 0.0;

    /// <summary>Chops als Bereiche der Wellenform (Anfang, Ende, Farbe, Nummer).</summary>
    public IReadOnlyList<SamplerChopPadViewModel> ChopMarkers => [.. _chopPads.Where(pad => pad.HasChop)];

    private long SongFrames => SamplerZoneBuilder.LoadFile(_sound.Song.FilePath)?.Samples.LongLength ?? 0;

    private int SongRate => SamplerZoneBuilder.LoadFile(_sound.Song.FilePath)?.SampleRate ?? 44_100;

    private double BeatSamples => _sound.Song.TempoBeatsPerMinute > 0 ? 60.0 / _sound.Song.TempoBeatsPerMinute * SongRate : 0.0;

    private double FirstBeatSample => _sound.Song.FirstBeatSeconds * SongRate;

    /// <summary>Spielt einen Chop über die Spur (Klick aufs Pad: je höher, desto lauter).</summary>
    public void PlayChop(int index, double velocity)
    {
        SelectedChopIndex = index;
        if (ChopAt(index) is not null)
        {
            PlayNote(ChopKey(index), velocity);
        }
    }

    /// <summary>Wählt den Chop an einer Stelle der Wellenform; −1, wenn dort keiner liegt.</summary>
    public int ChopAtFraction(double fraction)
    {
        long position = (long)(Math.Clamp(fraction, 0.0, 1.0) * SongFrames);
        int found = -1;
        for (int index = 0; index < _sound.Chops.Count; index++)
        {
            SamplerChopSettings chop = _sound.Chops[index];
            if (!chop.IsEmpty && position >= chop.Start && position < chop.End
                && (found < 0 || chop.End - chop.Start < _sound.Chops[found].End - _sound.Chops[found].Start))
            {
                found = index;
            }
        }

        return found;
    }

    /// <summary>
    /// Legt von Hand einen Chop an einer Stelle an (auf 1/16 gerastet, wenn das Tempo bekannt ist): auf das gewählte leere
    /// Pad, sonst auf das nächste freie; er reicht bis zum nächsten Chop bzw. einen Takt weit. Ein Chop, in dem die Stelle
    /// liegt, endet dort.
    /// </summary>
    public void AddChopAt(double fraction)
    {
        long frames = SongFrames;
        if (frames <= 0)
        {
            return;
        }

        long start = Snap((long)(Math.Clamp(fraction, 0.0, 1.0) * frames));
        int pad = ChopAt(_selectedChop) is null ? _selectedChop : FirstFreePad();
        if (pad < 0)
        {
            ReportStatus(Text("Sampler_PadsFull"));
            return;
        }

        long nextStart = _sound.Chops.Where(chop => !chop.IsEmpty && chop.Start > start).Select(chop => chop.Start).DefaultIfEmpty(frames).Min();
        long bar = BeatSamples > 0 ? (long)(BeatSamples * 4) : SongRate * 2L;
        long end = Math.Min(frames, Math.Min(nextStart, start + bar));
        ChangeSoundStep("chop.add", sound =>
        {
            while (sound.Chops.Count <= pad)
            {
                sound.Chops.Add(new SamplerChopSettings { IsEmpty = true });
            }

            // Mitten in einem Chop: der endet hier (wie Marker, die den Song teilen).
            foreach (SamplerChopSettings other in sound.Chops.Where(other => !other.IsEmpty && other.Start < start && other.End > start))
            {
                other.End = start;
            }

            sound.Chops[pad] = new SamplerChopSettings { Start = start, End = Math.Max(start + 1, end) };
        });
        SelectedChopIndex = pad;
    }

    /// <summary>Verschiebt Anfang oder Ende eines Chops (Ziehen in der Wellenform; auf 1/16 gerastet).</summary>
    public void MoveChopEdge(int index, bool isStart, double fraction)
    {
        if (ChopAt(index) is null)
        {
            return;
        }

        long position = Snap((long)(Math.Clamp(fraction, 0.0, 1.0) * SongFrames));
        ChangeSound("chop" + index.ToString(CultureInfo.InvariantCulture) + (isStart ? ".start" : ".end"), sound =>
        {
            SamplerChopSettings chop = sound.Chops[index];
            if (isStart)
            {
                chop.Start = Math.Min(position, chop.End - 1);
            }
            else
            {
                chop.End = Math.Max(position, chop.Start + 1);
            }
        });
    }

    /// <summary>Tauscht zwei Pads (Ziehen eines Pads auf ein anderes).</summary>
    public void SwapChops(int first, int second) => MoveChop(first, second, isCopy: false);

    /// <summary>Kopiert ein Pad auf ein anderes (Ziehen mit Strg).</summary>
    public void CopyChop(int source, int target) => MoveChop(source, target, isCopy: true);

    /// <summary>Leert ein Pad.</summary>
    public void ClearChop(int index)
    {
        if (ChopAt(index) is null)
        {
            return;
        }

        ChangeSoundStep("chop.clear", sound =>
        {
            sound.Chops[index] = new SamplerChopSettings { IsEmpty = true };
            TrimEmptyChops(sound);
            if (sound.KeyboardModeChop == index)
            {
                sound.KeyboardModeChop = -1;
            }
        });
    }

    /// <summary>Stellt die Wellenform so, dass der gewählte Chop zu sehen ist (bei Zoom).</summary>
    public void ZoomTo(double length)
    {
        ViewLength = length;
        KeepSelectedChopInView();
    }

    internal void SetChopStem(SamplerStem stem, bool isOn) => ChangeChop("stem" + (int)stem, chop =>
    {
        int bit = SamplerStems.Bit(stem);
        chop.StemMask = isOn ? chop.StemMask | bit : chop.StemMask & ~bit;
    });

    internal void SoloChopStem(SamplerStem stem) => ChangeChop("stem.solo", chop =>
    {
        int bit = SamplerStems.Bit(stem);
        chop.StemMask = chop.StemMask == bit ? SamplerStems.AllStems : bit;
    });

    internal static string ChopColorKey(int index) => CueColors[index % CueColors.Length];

    internal int ChopKey(int index) => _sound.ChopBaseNote + index;

    internal SamplerChopSettings? ChopAt(int index) => index >= 0 && index < _sound.Chops.Count && !_sound.Chops[index].IsEmpty ? _sound.Chops[index] : null;

    internal string PositionText(long position)
    {
        if (BeatSamples > 0)
        {
            double beats = (position - FirstBeatSample) / BeatSamples;
            int beatIndex = (int)Math.Floor(beats + 0.001);
            int bar = (int)Math.Floor(beatIndex / 4.0) + 1;
            int beat = beatIndex - ((bar - 1) * 4) + 1;
            return string.Format(Culture, Text("Sampler_BarValue"), bar, beat);
        }

        TimeSpan time = TimeSpan.FromSeconds(position / (double)SongRate);
        return time.ToString(@"m\:ss\.f", Culture);
    }

    internal string LengthText(long length)
    {
        if (BeatSamples > 0)
        {
            double beats = length / BeatSamples;
            double rounded = Math.Round(beats * 4.0) / 4.0;
            if (Math.Abs(beats - rounded) < 0.08 && rounded > 0)
            {
                if (rounded >= 4 && Math.Abs((rounded / 4.0) - Math.Round(rounded / 4.0)) < 0.001)
                {
                    int bars = (int)Math.Round(rounded / 4.0);
                    return bars == 1 ? Text("Sampler_OneBar") : string.Format(Culture, Text("Sampler_Bars"), bars);
                }

                return Math.Abs(rounded - 1.0) < 0.001 ? Text("Sampler_OneBeat") : string.Format(Culture, Text("Sampler_Beats"), rounded);
            }
        }

        return string.Format(Culture, "{0:0.00} s", length / (double)SongRate);
    }

    internal double ChopStartFraction(int index) => ChopAt(index) is { } chop && SongFrames > 0 ? chop.Start / (double)SongFrames : 0.0;

    internal double ChopEndFraction(int index) => ChopAt(index) is { } chop && SongFrames > 0 ? Math.Min(1.0, chop.End / (double)SongFrames) : 0.0;

    private void InitializeChops()
    {
        for (int index = 0; index < SamplerParameters.MaximumChops; index++)
        {
            _chopPads.Add(new SamplerChopPadViewModel(this, index));
        }

        BankChoices =
        [
            new SamplerChoiceViewModel(this, "Sampler_BankA", () => _selectedBank == 0, () => SelectedBank = 0, "Help_Sampler_Banks"),
            new SamplerChoiceViewModel(this, "Sampler_BankB", () => _selectedBank == 1, () => SelectedBank = 1, "Help_Sampler_Banks"),
        ];
        ChopKnobs =
        [
            new SamplerKnobViewModel(this, "Sampler_ChopTranspose", "Help_Sampler_ChopTranspose", isBipolar: true,
                chop => (chop.TransposeSemitones + 24.0) / 48.0, (chop, position) => chop.TransposeSemitones = Math.Round((position * 48.0) - 24.0),
                chop => string.Format(Culture, Text("Sampler_SemitonesValue"), chop.TransposeSemitones), 0.5),
            new SamplerKnobViewModel(this, "Sampler_ChopTempo", "Help_Sampler_ChopTempo", isBipolar: true,
                chop => (Math.Log2(chop.TempoFactor) + 2.0) / 4.0, (chop, position) => chop.TempoFactor = SnapTempo(Math.Pow(2.0, (position * 4.0) - 2.0)),
                chop => Math.Abs(chop.TempoFactor - 1.0) < 0.005 ? Text(_sound.Song.FollowsProjectTempo && _sound.Song.TempoBeatsPerMinute > 0 ? "Sampler_TempoProject" : "Sampler_TempoOriginal") : string.Format(Culture, "×{0:0.00}", chop.TempoFactor), 0.5),
            new SamplerKnobViewModel(this, "Sampler_Level", "Help_Sampler_ChopLevel", isBipolar: false,
                chop => Math.Clamp((chop.VolumeDecibels + 36.0) / 48.0, 0.0, 1.0), (chop, position) => chop.VolumeDecibels = position <= 0.001 ? -60.0 : Math.Round((position * 48.0) - 36.0, 1),
                chop => chop.VolumeDecibels <= -59.0 ? "−∞" : DecibelText(chop.VolumeDecibels), 0.75),
            new SamplerKnobViewModel(this, "Sampler_Filter", "Help_Sampler_ChopFilter", isBipolar: false,
                chop => chop.FilterCutoffHz <= 0 ? 1.0 : Math.Log(chop.FilterCutoffHz / 20.0) / Math.Log(1_000.0), (chop, position) => chop.FilterCutoffHz = position >= 0.995 ? 0.0 : Math.Round(20.0 * Math.Pow(1_000.0, position)),
                chop => chop.FilterCutoffHz <= 0 ? Text("Sampler_FilterOpen") : FrequencyText(chop.FilterCutoffHz), 1.0),
            new SamplerKnobViewModel(this, "Sampler_Resonance", "Help_Sampler_ChopResonance", isBipolar: false,
                chop => chop.FilterResonance, (chop, position) => chop.FilterResonance = Math.Round(position, 2),
                chop => string.Format(Culture, "{0:0} %", chop.FilterResonance * 100.0), 0.0),
            new SamplerKnobViewModel(this, "Sampler_Attack", "Help_Sampler_ChopAttack", isBipolar: false,
                chop => Math.Sqrt(chop.AttackMilliseconds / 2_000.0), (chop, position) => chop.AttackMilliseconds = Math.Round(position * position * 2_000.0),
                chop => string.Format(Culture, "{0:0} ms", chop.AttackMilliseconds), 0.0),
            new SamplerKnobViewModel(this, "Sampler_Release", "Help_Sampler_ChopRelease", isBipolar: false,
                chop => Math.Sqrt((chop.ReleaseMilliseconds - 1.0) / 4_999.0), (chop, position) => chop.ReleaseMilliseconds = Math.Round(1.0 + (position * position * 4_999.0)),
                chop => string.Format(Culture, "{0:0} ms", chop.ReleaseMilliseconds), Math.Sqrt(119.0 / 4_999.0)),
        ];
        ChopStems =
        [
            new SamplerStemToggleViewModel(this, SamplerStem.Vocals, "Sampler_StemVocals", StemColorKey(SamplerStem.Vocals), isChop: true),
            new SamplerStemToggleViewModel(this, SamplerStem.Melody, "Sampler_StemMelody", StemColorKey(SamplerStem.Melody), isChop: true),
            new SamplerStemToggleViewModel(this, SamplerStem.Bass, "Sampler_StemBass", StemColorKey(SamplerStem.Bass), isChop: true),
            new SamplerStemToggleViewModel(this, SamplerStem.Drums, "Sampler_StemDrums", StemColorKey(SamplerStem.Drums), isChop: true),
        ];
        ChopPlayChoices =
        [
            new SamplerChoiceViewModel(this, "Sampler_PlayHold", () => SelectedChop?.IsOneShot == false, () => ChangeChop("oneshot", chop => chop.IsOneShot = false), "Help_Sampler_PlayMode"),
            new SamplerChoiceViewModel(this, "Sampler_PlayOneShot", () => SelectedChop?.IsOneShot == true, () => ChangeChop("oneshot", chop => chop.IsOneShot = true), "Help_Sampler_PlayMode"),
        ];
        FindChoices =
        [
            new SamplerChoiceViewModel(this, "Sampler_FindBest", () => !_isManualFind && _findMode == ChopFindMode.Best, () => SelectFind(ChopFindMode.Best, manual: false), "Help_Sampler_Find"),
            new SamplerChoiceViewModel(this, "Sampler_FindGrid", () => !_isManualFind && _findMode == ChopFindMode.Grid, () => SelectFind(ChopFindMode.Grid, manual: false), "Help_Sampler_Find"),
            new SamplerChoiceViewModel(this, "Sampler_FindRandom", () => !_isManualFind && _findMode == ChopFindMode.Random, () => SelectFind(ChopFindMode.Random, manual: false), "Help_Sampler_Find"),
            new SamplerChoiceViewModel(this, "Sampler_FindManual", () => _isManualFind, () => SelectFind(_findMode, manual: true), "Help_Sampler_Find"),
        ];
        FindCountChoices = [.. FindCounts.Select(count => new SamplerChoiceViewModel(this, "Sampler_Count" + count.ToString(CultureInfo.InvariantCulture), () => _findCount == count, () => SelectFindCount(count)))];
        GridChoices = [.. new[] { (0.25, "Sampler_Grid16th"), (0.5, "Sampler_Grid8th"), (1.0, "Sampler_GridBeat"), (2.0, "Sampler_GridHalfBar"), (4.0, "Sampler_GridBar"), (8.0, "Sampler_GridTwoBars") }
            .Select(grid => new SamplerChoiceViewModel(this, grid.Item2, () => Math.Abs(_gridBeats - grid.Item1) < 0.001, () => SelectGrid(grid.Item1)))];
        FindChopsCommand = new RelayCommand(() => _ = FindChopsAsync(), () => HasSong && !_isManualFind);
        ClearChopsCommand = new RelayCommand(ClearChops, () => _sound.Chops.Count > 0);
        ReuseMenu =
        [
            MenuEntryViewModel.DynamicSubmenu(Text("Sampler_StemAsAudioTrack"), StemTrackEntries, "Help_Sampler_StemAsAudioTrack"),
            MenuEntryViewModel.Item(Text("Sampler_ExportSfz"), ExportSfzCommand),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Item(Text("Sampler_ClearChops"), ClearChopsCommand),
        ];
        _selectedChop = Math.Max(0, LastChopIndex() >= 0 ? FirstChopIndex() : 0);
        _selectedBank = _selectedChop / PadsPerBank;
    }

    /// <summary>
    /// Sucht Chops neu (beste Stellen, Raster ab dem gewählten Chop, Zufall mit neuem Startwert) und ersetzt die vorhandenen
    /// (rückgängig zu machen).
    /// </summary>
    public Task FindChopsAsync()
    {
        if (!HasSong || _isManualFind)
        {
            return Task.CompletedTask;
        }

        ChopFindMode mode = _findMode;
        int count = _findCount;
        double grid = _gridBeats;
        long from = mode == ChopFindMode.Grid ? SelectedChop?.Start ?? 0 : 0;
        int seed = mode == ChopFindMode.Random ? ++_randomSeed : 1;
        string path = _sound.Song.FilePath;
        SamplerParameters template = _sound.Clone();
        return RunBusyAsync(Text("Sampler_FindingChops"), async () =>
        {
            List<SamplerChopSettings>? found = await Task.Run(() =>
            {
                if (SamplerZoneBuilder.LoadFile(path) is not { } song)
                {
                    return null;
                }

                SamplerSongAnalysis.FindChops(template, song, mode, count, grid, from, seed);
                return template.Chops;
            }).ConfigureAwait(true);
            if (found is null)
            {
                return;
            }

            ChangeSoundStep("chops.find", sound =>
            {
                // Werte je Chop (Stems, Pegel …) bleiben auf ihrem Pad, nur die Stellen sind neu.
                List<SamplerChopSettings> previous = sound.Chops;
                sound.Chops = [.. found.Select((chop, index) =>
                {
                    SamplerChopSettings replaced = index < previous.Count && !previous[index].IsEmpty ? previous[index].Clone() : new SamplerChopSettings();
                    replaced.Start = chop.Start;
                    replaced.End = chop.End;
                    replaced.IsEmpty = false;
                    return replaced;
                })];
                sound.KeyboardModeChop = sound.KeyboardModeChop < sound.Chops.Count ? sound.KeyboardModeChop : -1;
            });
            SelectedChopIndex = 0;
            ReportStatus(string.Format(Culture, Text("Sampler_ChopsFound"), found.Count));
        });
    }

    private static double SnapTempo(double factor)
    {
        foreach (double nice in (double[])[0.25, 0.5, 2.0 / 3.0, 0.75, 1.0, 1.5, 2.0, 3.0, 4.0])
        {
            if (Math.Abs(Math.Log2(factor / nice)) < 0.02)
            {
                return nice;
            }
        }

        return Math.Round(factor, 2);
    }

    private static void TrimEmptyChops(SamplerParameters sound)
    {
        while (sound.Chops.Count > 0 && sound.Chops[^1].IsEmpty)
        {
            sound.Chops.RemoveAt(sound.Chops.Count - 1);
        }
    }

    private string FrequencyText(double hertz) => hertz >= 1_000 ? string.Format(Culture, "{0:0.0} kHz", hertz / 1_000.0) : string.Format(Culture, "{0:0} Hz", hertz);

    private int FirstFreePad()
    {
        for (int index = 0; index < SamplerParameters.MaximumChops; index++)
        {
            if (ChopAt(index) is null)
            {
                return index;
            }
        }

        return -1;
    }

    private int FirstChopIndex()
    {
        for (int index = 0; index < _sound.Chops.Count; index++)
        {
            if (!_sound.Chops[index].IsEmpty)
            {
                return index;
            }
        }

        return -1;
    }

    private int LastChopIndex()
    {
        for (int index = _sound.Chops.Count - 1; index >= 0; index--)
        {
            if (!_sound.Chops[index].IsEmpty)
            {
                return index;
            }
        }

        return -1;
    }

    // Auf 1/16 des Schlagrasters (Tempo bekannt), sonst auf den nächsten steigenden Nulldurchgang.
    private long Snap(long position)
    {
        if (BeatSamples > 0)
        {
            double step = BeatSamples / 4.0;
            double snapped = FirstBeatSample + (Math.Round((position - FirstBeatSample) / step) * step);
            return Math.Clamp((long)Math.Round(snapped, MidpointRounding.AwayFromZero), 0, Math.Max(0, SongFrames - 1));
        }

        if (SamplerZoneBuilder.LoadFile(_sound.Song.FilePath) is not { } song)
        {
            return position;
        }

        float[] left = song.Samples;
        for (long offset = 0; offset < 512; offset++)
        {
            foreach (long index in (long[])[position + offset, position - offset])
            {
                if (index > 0 && index < left.Length && left[index - 1] <= 0f && left[index] > 0f)
                {
                    return index;
                }
            }
        }

        return position;
    }

    private void MoveChop(int source, int target, bool isCopy)
    {
        if (source == target || (uint)source >= SamplerParameters.MaximumChops || (uint)target >= SamplerParameters.MaximumChops || (ChopAt(source) is null && ChopAt(target) is null))
        {
            return;
        }

        ChangeSoundStep(isCopy ? "chop.copy" : "chop.swap", sound =>
        {
            while (sound.Chops.Count <= Math.Max(source, target))
            {
                sound.Chops.Add(new SamplerChopSettings { IsEmpty = true });
            }

            SamplerChopSettings from = sound.Chops[source];
            if (isCopy)
            {
                sound.Chops[target] = from.Clone();
            }
            else
            {
                (sound.Chops[source], sound.Chops[target]) = (sound.Chops[target], from);
                sound.KeyboardModeChop = sound.KeyboardModeChop == source ? target : sound.KeyboardModeChop == target ? source : sound.KeyboardModeChop;
            }

            TrimEmptyChops(sound);
        });
        SelectedChopIndex = target;
    }

    private void ChangeChop(string mergeKey, Action<SamplerChopSettings> apply)
    {
        int index = _selectedChop;
        if (ChopAt(index) is null)
        {
            return;
        }

        ChangeSound("chop" + index.ToString(CultureInfo.InvariantCulture) + "." + mergeKey, sound => apply(sound.Chops[index]));
    }

    internal void ChangeChopKnob(SamplerKnobViewModel knob, Action<SamplerChopSettings> apply) => ChangeChop("knob." + knob.LabelKey, apply);

    private void SelectFind(ChopFindMode mode, bool manual)
    {
        _findMode = mode;
        _isManualFind = manual;
        RefreshFindChoices();
    }

    private void SelectFindCount(int count)
    {
        _findCount = count;
        RefreshFindChoices();
    }

    private void SelectGrid(double beats)
    {
        _gridBeats = beats;
        RefreshFindChoices();
    }

    private void RefreshFindChoices()
    {
        foreach (SamplerChoiceViewModel choice in FindChoices.Concat(FindCountChoices).Concat(GridChoices))
        {
            choice.Refresh();
        }

        OnPropertyChanged(nameof(IsGridFind));
        OnPropertyChanged(nameof(IsManualFind));
        FindChopsCommand.NotifyCanExecuteChanged();
    }

    private void ClearChops()
    {
        ChangeSoundStep("chops.clear", sound =>
        {
            sound.Chops.Clear();
            sound.KeyboardModeChop = -1;
        });
        SelectedChopIndex = 0;
    }

    private IEnumerable<MenuEntryViewModel> StemTrackEntries()
    {
        if (_services?.AddAudioTrack is null || !HasSong)
        {
            yield break;
        }

        string song = _sound.Song.FilePath;
        string songName = SongName;
        yield return MenuEntryViewModel.Item(Text("Sampler_WholeSong"), new RelayCommand(() => AddAudioTrack(song, songName)));
        if (!HasStems)
        {
            yield break;
        }

        foreach (SamplerStemToggleViewModel stem in SongStems)
        {
            if (SamplerZoneBuilder.StemFilePath(_sound.Song.StemsFolder, stem.Stem) is { } path)
            {
                string name = songName + " – " + stem.Name;
                yield return MenuEntryViewModel.Item(stem.Name, new RelayCommand(() => AddAudioTrack(path, name)));
            }
        }
    }

    private void AddAudioTrack(string path, string name)
    {
        // Eine Audiospur braucht eine Datei: den Werks-Song vorher ablegen.
        if (SamplerZoneBuilder.IsFactoryPath(path))
        {
            if (SamplerFactorySounds.ExportSong(path, _services?.ProjectFolder()) is not { } exported)
            {
                ReportStatus(Text("Sampler_FactorySongExportFailed"));
                return;
            }

            path = exported;
        }

        double seconds = SamplerZoneBuilder.LoadFile(path) is { SampleRate: > 0 } data ? data.Samples.Length / (double)data.SampleRate : 0.0;
        _services?.AddAudioTrack?.Invoke(path, name, _sound.Song.TempoBeatsPerMinute, seconds);
    }

    private void KeepSelectedChopInView()
    {
        if (ChopAt(_selectedChop) is null || _viewLength >= 0.999)
        {
            return;
        }

        double start = ChopStartFraction(_selectedChop);
        double end = ChopEndFraction(_selectedChop);
        if (start < _viewStart || end > ViewEnd)
        {
            ViewStart = Math.Max(0.0, ((start + end) / 2.0) - (_viewLength / 2.0));
        }
    }

    // Wellenformen des Songs und (wenn fertig) der Stems: neu nur, wenn sich Datei oder Ordner ändern.
    private void RefreshSongWaveforms()
    {
        string songKey = _sound.Song.FilePath;
        if (songKey != _songPeaksKey)
        {
            _songPeaksKey = songKey;
            _songPeaks = SamplerZoneBuilder.LoadFile(songKey) is { } song ? PadsEditorViewModel.Peaks(song.Samples, WaveformColumns) : [];
            _viewStart = 0.0;
            _viewLength = 1.0;
            OnPropertyChanged(nameof(SongPeaks));
            OnPropertyChanged(nameof(ViewStart));
            OnPropertyChanged(nameof(ViewLength));
            OnPropertyChanged(nameof(ViewEnd));
        }

        string stemKey = HasStems ? _sound.Song.StemsFolder : string.Empty;
        if (stemKey != _stemPeaksKey)
        {
            _stemPeaksKey = stemKey;
            List<IReadOnlyList<double>> stems = [];
            if (stemKey.Length > 0)
            {
                foreach (SamplerStem stem in (SamplerStem[])[SamplerStem.Vocals, SamplerStem.Melody, SamplerStem.Bass, SamplerStem.Drums])
                {
                    if (SamplerZoneBuilder.StemFilePath(stemKey, stem) is { } path && SamplerZoneBuilder.LoadFile(path) is { } data)
                    {
                        stems.Add(MaxPeaks(data.Samples, WaveformColumns));
                    }
                }
            }

            _stemPeaks = stems.Count == 4 ? stems : [];
            OnPropertyChanged(nameof(StemPeaks));
        }
    }

    private static double[] MaxPeaks(float[] samples, int columns)
    {
        double[] peaks = new double[columns];
        for (int column = 0; column < columns; column++)
        {
            int start = (int)((long)column * samples.Length / columns);
            int end = Math.Min(samples.Length, Math.Max(start + 1, (int)((long)(column + 1) * samples.Length / columns)));
            float maximum = 0f;
            for (int index = start; index < end; index++)
            {
                maximum = Math.Max(maximum, Math.Abs(samples[index]));
            }

            peaks[column] = maximum;
        }

        return peaks;
    }

    private void RefreshChopsLive()
    {
        if (Instrument is not { } instrument || !IsChopsMode)
        {
            return;
        }

        foreach (SamplerChopPadViewModel pad in _chopPads)
        {
            int hits = instrument.HitCount(ChopKey(pad.Index));
            pad.UpdateFlash(hits != _lastHits[pad.Index]);
            _lastHits[pad.Index] = hits;
        }
    }

    private void RefreshChops()
    {
        RefreshSongWaveforms();
        foreach (SamplerChopPadViewModel pad in _chopPads)
        {
            pad.Refresh();
        }

        foreach (SamplerChoiceViewModel choice in BankChoices.Concat(ChopPlayChoices))
        {
            choice.Refresh();
        }

        foreach (SamplerKnobViewModel knob in ChopKnobs)
        {
            knob.Refresh();
        }

        foreach (SamplerStemToggleViewModel stem in ChopStems)
        {
            stem.Refresh();
        }

        string[] names =
        [
            nameof(BankPads), nameof(SelectedBank), nameof(SelectedChopIndex), nameof(SelectedChop), nameof(HasSelectedChop), nameof(SelectedChopTitle),
            nameof(SelectedChopText), nameof(SelectedChopColorKey), nameof(IsChopReversed), nameof(ChopStemsNote), nameof(IsKeyboardMode),
            nameof(KeyboardRootText), nameof(KeyboardRangeText), nameof(ChopKeysText), nameof(ChopMarkers), nameof(FirstBeatFraction), nameof(BeatFraction),
        ];
        foreach (string name in names)
        {
            OnPropertyChanged(name);
        }

        FindChopsCommand.NotifyCanExecuteChanged();
        ClearChopsCommand.NotifyCanExecuteChanged();
    }
}
