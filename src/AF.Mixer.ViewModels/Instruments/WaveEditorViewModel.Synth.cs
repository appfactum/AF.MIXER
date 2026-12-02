using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Ein Oszillator von AF Wave: das große Bild im Detailfeld (gestaffelter 3D-Stapel, die gespielte Welle hervorgehoben,
/// Warps schon angewendet), Tabellenwahl und die Regler in vier festen Gruppen. Ziehen auf der Anzeige verschiebt die
/// Position, das Mausrad wählt die Tabelle, ein Doppelklick oder der Knopf öffnet den Wellen-Editor (Experte).
/// </summary>
public sealed class WaveOscillatorCardViewModel : ObservableObject
{
    private const int StackFrames = 24;
    private const int DisplayPoints = 128;
    private readonly WaveEditorViewModel _editor;
    private string _framesKey = string.Empty;
    private IReadOnlyList<float[]> _frames = [];
    private float[] _currentWave = [];
    private double _livePosition = double.NaN;

    internal WaveOscillatorCardViewModel(WaveEditorViewModel editor, int index)
    {
        _editor = editor;
        Index = index;
        string prefix = "osc" + index.ToString(CultureInfo.InvariantCulture) + ".";
        WaveOscillatorSettings Osc(WaveParameters sound) => sound.Oscillators[index];
        WaveModDestination Destination(WaveModDestination first) => (WaveModDestination)((int)first + (index * ((int)WaveModDestination.PitchB - (int)WaveModDestination.PitchA)));
        string Pct(double value) => editor.Percent(value);
        TControl Unison<TControl>(TControl control)
            where TControl : MonoControlViewModel
            => WaveEditorViewModel.When(control, sound => Osc(sound).UnisonVoices > 1, "Poly_ReasonUnisonOne", "Poly_FixUnisonTwo", sound => Osc(sound).UnisonVoices = 2);
        TControl WarpOn<TControl>(TControl control, int warp)
            where TControl : MonoControlViewModel
            => WaveEditorViewModel.When(control, sound => Osc(sound).Warps[warp].Type != WaveWarpType.None, "Wave_ReasonWarp" + (warp + 1).ToString(CultureInfo.InvariantCulture) + "Off",
                "Wave_FixWarp" + (warp + 1).ToString(CultureInfo.InvariantCulture) + "On", sound => Osc(sound).Warps[warp].Type = WaveWarpType.BendPlus);
        TControl WarpModulator<TControl>(TControl control, int warp)
            where TControl : MonoControlViewModel
            => WaveEditorViewModel.When(control, sound => WaveWarpSettings.GroupOf(Osc(sound).Warps[warp].Type) == WaveWarpGroup.Between, "Wave_ReasonWarpNoModulator",
                "Wave_FixWarp" + (warp + 1).ToString(CultureInfo.InvariantCulture) + "Fm", sound => Osc(sound).Warps[warp].Type = WaveWarpType.Fm);

        // Vier feste Gruppen (im Experten-Modus als Umschalter im Detailfeld): Welle, Warp, Unison, Tonhöhe und Phase.
        MonoControlViewModel[] wave =
        [
            editor.Knob("Wave_Position", sound => Osc(sound).Position, (sound, value) => Osc(sound).Position = value, new MonoKnobScale(0.0, 1.0), Pct,
                mergeKey: prefix + "position", destination: Destination(WaveModDestination.PositionA)),
            editor.Knob("Wave_Level", sound => Osc(sound).Level, (sound, value) => Osc(sound).Level = value, new MonoKnobScale(0.0, 1.0), Pct,
                mergeKey: prefix + "level", destination: Destination(WaveModDestination.LevelA)),
            editor.Knob("Wave_Pan", sound => Osc(sound).Pan, (sound, value) => Osc(sound).Pan = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent,
                MonoControlLevel.Expert, mergeKey: prefix + "pan", destination: Destination(WaveModDestination.PanA)),
            editor.Choice("Wave_Character", sound => (int)Osc(sound).Character, (sound, value) => Osc(sound).Character = (WaveCharacter)value,
                WaveEditorViewModel.EnumCount<WaveCharacter>(), editor.EnumNames<WaveCharacter>(), MonoControlLevel.Expert, mergeKey: prefix + "character"),
            editor.Toggle("Wave_Stepped", sound => Osc(sound).IsStepped, (sound, value) => Osc(sound).IsStepped = value, MonoControlLevel.Expert, mergeKey: prefix + "stepped"),
        ];
        MonoControlViewModel[] warp =
        [
            editor.Choice("Wave_Warp1", sound => (int)Osc(sound).Warps[0].Type, (sound, value) => Osc(sound).Warps[0].Type = (WaveWarpType)value,
                WaveEditorViewModel.EnumCount<WaveWarpType>(), editor.EnumNames<WaveWarpType>(), helpKey: "Help_Wave_Warp", mergeKey: prefix + "warp1"),
            WarpOn(editor.Knob("Wave_Warp1Amount", sound => Osc(sound).Warps[0].Amount, (sound, value) => Osc(sound).Warps[0].Amount = value, new MonoKnobScale(0.0, 1.0), Pct,
                helpKey: "Help_Wave_Warp", mergeKey: prefix + "warp1amount", destination: Destination(WaveModDestination.Warp1A)), 0),
            WarpModulator(editor.Choice("Wave_WarpSource", sound => (int)Osc(sound).Warps[0].Source, (sound, value) => Osc(sound).Warps[0].Source = (WaveModulatorSource)value,
                WaveEditorViewModel.EnumCount<WaveModulatorSource>(), editor.EnumNames<WaveModulatorSource>(), MonoControlLevel.Expert, mergeKey: prefix + "warp1source"), 0),
            editor.Choice("Wave_Warp2", sound => (int)Osc(sound).Warps[1].Type, (sound, value) => Osc(sound).Warps[1].Type = (WaveWarpType)value,
                WaveEditorViewModel.EnumCount<WaveWarpType>(), editor.EnumNames<WaveWarpType>(), MonoControlLevel.Expert, "Help_Wave_Warp", prefix + "warp2"),
            WarpOn(editor.Knob("Wave_Warp2Amount", sound => Osc(sound).Warps[1].Amount, (sound, value) => Osc(sound).Warps[1].Amount = value, new MonoKnobScale(0.0, 1.0), Pct,
                MonoControlLevel.Expert, "Help_Wave_Warp", prefix + "warp2amount", Destination(WaveModDestination.Warp2A)), 1),
            WarpModulator(editor.Choice("Wave_Warp2Source", sound => (int)Osc(sound).Warps[1].Source, (sound, value) => Osc(sound).Warps[1].Source = (WaveModulatorSource)value,
                WaveEditorViewModel.EnumCount<WaveModulatorSource>(), editor.EnumNames<WaveModulatorSource>(), MonoControlLevel.Expert, "Help_Wave_WarpSource", prefix + "warp2source"), 1),
        ];
        MonoControlViewModel[] unison =
        [
            editor.Knob("Wave_Unison", sound => Osc(sound).UnisonVoices, (sound, value) => Osc(sound).UnisonVoices = (int)value, new MonoKnobScale(1.0, 16.0, Step: 1.0), editor.Count,
                mergeKey: prefix + "unison"),
            Unison(editor.Knob("Wave_Detune", sound => Osc(sound).UnisonDetuneCents, (sound, value) => Osc(sound).UnisonDetuneCents = value, new MonoKnobScale(0.0, 100.0, Step: 0.5), editor.Cents,
                mergeKey: prefix + "detune", destination: Destination(WaveModDestination.DetuneA))),
            Unison(editor.Knob("Wave_UnisonCurve", sound => Osc(sound).UnisonCurve, (sound, value) => Osc(sound).UnisonCurve = value, new MonoKnobScale(0.0, 1.0), Pct,
                MonoControlLevel.Expert, mergeKey: prefix + "curve")),
            Unison(editor.Knob("Wave_UnisonBlend", sound => Osc(sound).UnisonBlend, (sound, value) => Osc(sound).UnisonBlend = value, new MonoKnobScale(0.0, 1.0), Pct,
                MonoControlLevel.Expert, mergeKey: prefix + "blend")),
            Unison(editor.Knob("Wave_UnisonWidth", sound => Osc(sound).UnisonWidth, (sound, value) => Osc(sound).UnisonWidth = value, new MonoKnobScale(0.0, 1.0), Pct,
                MonoControlLevel.Expert, mergeKey: prefix + "width")),
            Unison(editor.Knob("Wave_PositionSpread", sound => Osc(sound).UnisonPositionSpread, (sound, value) => Osc(sound).UnisonPositionSpread = value, new MonoKnobScale(0.0, 1.0), Pct,
                MonoControlLevel.Expert, mergeKey: prefix + "posSpread")),
            Unison(editor.Knob("Wave_WarpSpread", sound => Osc(sound).UnisonWarpSpread, (sound, value) => Osc(sound).UnisonWarpSpread = value, new MonoKnobScale(0.0, 1.0), Pct,
                MonoControlLevel.Expert, mergeKey: prefix + "warpSpread")),
        ];
        MonoControlViewModel[] pitch =
        [
            // Oktave und Verhältnis teilen sich einen Platz: im Verhältnis-Modus zählt nur das Verhältnis.
            editor.Shared(
                editor.Knob("Wave_Octave", sound => Osc(sound).Octave, (sound, value) => Osc(sound).Octave = (int)value, new MonoKnobScale(-4.0, 4.0, Step: 1.0),
                    value => value.ToString("+0;−0;0", editor.Culture), MonoControlLevel.Expert, mergeKey: prefix + "octave", destination: Destination(WaveModDestination.PitchA)),
                editor.Knob("Wave_Ratio", sound => Osc(sound).Ratio, (sound, value) => Osc(sound).Ratio = value, new MonoKnobScale(0.125, 16.0, true), value => "×" + value.ToString("0.###", editor.Culture),
                    MonoControlLevel.Expert, mergeKey: prefix + "ratio"),
                sound => Osc(sound).IsRatioMode, MonoControlLevel.Expert),
            WaveEditorViewModel.When(editor.Knob("Wave_Semitones", sound => Osc(sound).Semitones, (sound, value) => Osc(sound).Semitones = (int)value, new MonoKnobScale(-12.0, 12.0, Step: 1.0), editor.Semitones,
                MonoControlLevel.Expert, mergeKey: prefix + "semi"), sound => !Osc(sound).IsRatioMode, "Wave_ReasonRatioMode", "Wave_FixRatioOff", sound => Osc(sound).IsRatioMode = false),
            editor.Knob("Wave_Fine", sound => Osc(sound).FineCents, (sound, value) => Osc(sound).FineCents = value, new MonoKnobScale(-100.0, 100.0, Step: 0.5), editor.Cents,
                MonoControlLevel.Expert, mergeKey: prefix + "fine"),
            editor.Toggle("Wave_RatioMode", sound => Osc(sound).IsRatioMode, (sound, value) => Osc(sound).IsRatioMode = value, MonoControlLevel.Expert, mergeKey: prefix + "ratioMode"),
            editor.Choice("Wave_PhaseMode", sound => (int)Osc(sound).PhaseMode, (sound, value) => Osc(sound).PhaseMode = (WavePhaseMode)value,
                WaveEditorViewModel.EnumCount<WavePhaseMode>(), editor.EnumNames<WavePhaseMode>(), MonoControlLevel.Expert, mergeKey: prefix + "phaseMode"),
            WaveEditorViewModel.When(editor.Knob("Wave_Phase", sound => Osc(sound).Phase, (sound, value) => Osc(sound).Phase = value, new MonoKnobScale(0.0, 1.0), value => (value * 360.0).ToString("0", editor.Culture) + "°",
                MonoControlLevel.Expert, mergeKey: prefix + "phase"), sound => Osc(sound).PhaseMode != WavePhaseMode.Free, "Wave_ReasonPhaseFree", "Wave_FixPhaseFixed", sound => Osc(sound).PhaseMode = WavePhaseMode.Fixed),
            WaveEditorViewModel.When(editor.Knob("Wave_PhaseRandomness", sound => Osc(sound).PhaseRandomness, (sound, value) => Osc(sound).PhaseRandomness = value, new MonoKnobScale(0.0, 1.0), Pct,
                MonoControlLevel.Expert, mergeKey: prefix + "phaseRandom"), sound => Osc(sound).PhaseMode == WavePhaseMode.Random, "Wave_ReasonPhaseNotRandom", "Wave_FixPhaseRandom",
                sound => Osc(sound).PhaseMode = WavePhaseMode.Random),
        ];
        Groups = [("Wave_GroupWave", wave), ("Wave_GroupWarp", warp), ("Wave_GroupUnison", unison), ("Wave_GroupPitch", pitch)];
        Section = WaveEditorViewModel.When(editor.Section("Wave_Oscillator" + (char)('A' + index), [.. wave, .. warp, .. unison, .. pitch]),
            sound => Osc(sound).IsEnabled, "Wave_ReasonOscillatorOff", "Wave_FixOscillatorOn", sound => Osc(sound).IsEnabled = true);

        // Ein/Aus steht im Kopf des Detailfelds und wird nicht mitgesperrt.
        EnabledToggle = editor.Toggle("Wave_ModuleOn", sound => Osc(sound).IsEnabled, (sound, value) => Osc(sound).IsEnabled = value, helpKey: "Help_Wave_OscillatorOn", mergeKey: prefix + "enabled");

        NextTableCommand = new RelayCommand(() => StepTable(+1));
        PreviousTableCommand = new RelayCommand(() => StepTable(-1));
        OpenEditorCommand = new RelayCommand(() =>
        {
            editor.Tables.SelectedOscillator = index;
            editor.Page = WaveEditorPage.Tables;
        }, () => editor.IsExpert);
        ToggleEnabledCommand = new RelayCommand(() => editor.Change(prefix + "enabled", sound => Osc(sound).IsEnabled = !Osc(sound).IsEnabled));
    }

    /// <summary>0 = A, 1 = B, 2 = C.</summary>
    public int Index { get; }

    /// <summary>„Oszillator A“.</summary>
    public string Title => _editor.Text("Wave_Oscillator" + (char)('A' + Index));

    /// <summary>Kurzname „A“.</summary>
    public string Letter => ((char)('A' + Index)).ToString();

    /// <summary>Alle Regler des Oszillators (in der Reihenfolge der Gruppen).</summary>
    public MonoSectionViewModel Section { get; }

    /// <summary>Ein/Aus im Kopf des Detailfelds.</summary>
    public MonoToggleViewModel EnabledToggle { get; }

    /// <summary>Wellen-Editor öffnen (Knopf „Im Wellen-Editor öffnen“, nur Experte).</summary>
    public bool CanOpenEditor => _editor.IsExpert;

    /// <summary>Oszillator klingt.</summary>
    public bool IsEnabled
    {
        get => Settings.IsEnabled;
        set
        {
            if (value != IsEnabled)
            {
                ToggleEnabledCommand.Execute(null);
            }
        }
    }

    /// <summary>Name der Tabelle.</summary>
    public string TableName => Settings.CustomTable is { } custom
        ? (string.IsNullOrWhiteSpace(custom.Name) ? _editor.Text("Wave_CustomTable") : custom.Name)
        : WavetableFactoryTables.Find(Settings.Table)?.Name.ForCulture(_editor.Culture) ?? Settings.Table;

    /// <summary>Wellenzahl („64 Wellen“).</summary>
    public string FrameCountText => string.Format(_editor.Culture, _editor.Text("Wave_FrameCount"), Table.FrameCount);

    /// <summary>Tabellen zur Auswahl, nach Familien.</summary>
    public IReadOnlyList<MenuEntryViewModel> TableMenu
    {
        get
        {
            List<MenuEntryViewModel> entries = [];
            foreach (IGrouping<string, WavetableInfo> family in WavetableFactoryTables.All.GroupBy(info => info.Family))
            {
                entries.Add(MenuEntryViewModel.Submenu(_editor.Text("Wave_Family_" + family.Key),
                    [.. family.Select(info => MenuEntryViewModel.Item(info.Name.ForCulture(_editor.Culture), new RelayCommand(() => SelectTable(info.Identifier)),
                        Settings.CustomTable is null && Settings.Table == info.Identifier))]));
            }

            if (Settings.CustomTable is not null)
            {
                entries.Add(MenuEntryViewModel.Separator());
                entries.Add(MenuEntryViewModel.Item(TableName, new RelayCommand(() => { }), isChecked: true));
            }

            return entries;
        }
    }

    /// <summary>Wellen des Stapels (bis 24, je 128 Punkte).</summary>
    public IReadOnlyList<float[]> Frames
    {
        get
        {
            string key = Settings.CustomTable?.Identifier ?? Settings.Table;
            if (key != _framesKey)
            {
                _framesKey = key;
                _frames = WaveDisplay.Stack(Table, StackFrames, DisplayPoints);
            }

            return _frames;
        }
    }

    /// <summary>Die gespielte Welle (Position mit Modulation, Warps angewendet).</summary>
    public float[] CurrentWave => _currentWave.Length > 0 ? _currentWave : _currentWave = WaveDisplay.Cycle(Table, Settings, DisplayPosition, DisplayPoints);

    /// <summary>Position im Klang 0 … 1 (Ziehen auf der Anzeige).</summary>
    public double Position
    {
        get => Settings.Position;
        set
        {
            double clamped = Math.Round(Math.Clamp(value, 0.0, 1.0), 3);
            if (Math.Abs(clamped - Settings.Position) > 1e-9)
            {
                _editor.Change("osc" + Index.ToString(CultureInfo.InvariantCulture) + ".position", sound => sound.Oscillators[Index].Position = clamped);
            }
        }
    }

    /// <summary>Die Position wird moduliert: Bahn im Wellenstapel von der eingestellten Position bis zum Ende des Wegs.</summary>
    public bool HasPositionBand => Math.Abs(PositionModulation) > 1e-9;

    /// <summary>Anfang der Bahn (eingestellte Position), sonst NaN.</summary>
    public double PositionBandFrom => HasPositionBand ? Math.Clamp(Settings.Position, 0.0, 1.0) : double.NaN;

    /// <summary>Ende der Bahn (Position plus volle Modulation), sonst NaN.</summary>
    public double PositionBandTo => HasPositionBand ? Math.Clamp(Settings.Position + PositionModulation, 0.0, 1.0) : double.NaN;

    /// <summary>Farbe der Bahn: die der ersten Quelle auf der Position.</summary>
    public string PositionBandColorKey => ((ISoundModulationHost)_editor).ColorTo((int)PositionDestination);

    /// <summary>Gerade gespielte Position (mit Modulation; ohne klingende Note die eingestellte).</summary>
    public double DisplayPosition => double.IsNaN(_livePosition) ? Math.Clamp(Settings.Position, 0.0, 1.0) : _livePosition;

    /// <summary>Nächste Tabelle (Mausrad).</summary>
    public IRelayCommand NextTableCommand { get; }

    /// <summary>Vorige Tabelle.</summary>
    public IRelayCommand PreviousTableCommand { get; }

    /// <summary>Wellen-Editor öffnen (Doppelklick oder Knopf, Experte).</summary>
    public IRelayCommand OpenEditorCommand { get; }

    /// <summary>Die vier festen Gruppen (Überschrift, Regler).</summary>
    internal IReadOnlyList<(string TitleKey, IReadOnlyList<MonoControlViewModel> Controls)> Groups { get; }

    /// <summary>Ein/aus.</summary>
    public IRelayCommand ToggleEnabledCommand { get; }

    private WaveOscillatorSettings Settings => _editor.Sound.Oscillators[Index];

    private WaveModDestination PositionDestination
        => (WaveModDestination)((int)WaveModDestination.PositionA + (Index * ((int)WaveModDestination.PitchB - (int)WaveModDestination.PitchA)));

    private double PositionModulation => ((ISoundModulationHost)_editor).AmountTo((int)PositionDestination);

    private Wavetable Table => _editor.Synthesizer?.TableOf(Index) is { } table
        && table.Identifier == (Settings.CustomTable?.Identifier ?? Settings.Table)
            ? table
            : WavetableLibrary.Get(Settings.Table, Settings.CustomTable);

    /// <summary>Gespielte Position nachführen; true, wenn sie sich änderte.</summary>
    internal bool RefreshLive()
    {
        double live = _editor.Synthesizer?.LivePosition(Index) ?? double.NaN;
        bool isChanged = double.IsNaN(live) != double.IsNaN(_livePosition) || (!double.IsNaN(live) && Math.Abs(live - _livePosition) > 0.002);
        if (!isChanged)
        {
            return false;
        }

        _livePosition = live;
        UpdateCurrentWave();
        OnPropertyChanged(nameof(DisplayPosition));
        return true;
    }

    internal void Refresh()
    {
        Section.Refresh();
        EnabledToggle.Refresh();
        UpdateCurrentWave();
        OnPropertyChanged(string.Empty);
        OpenEditorCommand.NotifyCanExecuteChanged();
    }

    private void UpdateCurrentWave()
    {
        _currentWave = WaveDisplay.Cycle(Table, Settings, DisplayPosition, DisplayPoints);
        OnPropertyChanged(nameof(CurrentWave));
    }

    private void SelectTable(string identifier)
        => _editor.Change("osc" + Index.ToString(CultureInfo.InvariantCulture) + ".table", sound =>
        {
            sound.Oscillators[Index].Table = identifier;
            sound.Oscillators[Index].CustomTable = null;
        });

    private void StepTable(int direction)
    {
        IReadOnlyList<WavetableInfo> all = WavetableFactoryTables.All;
        int current = -1;
        for (int index = 0; index < all.Count; index++)
        {
            if (Settings.CustomTable is null && all[index].Identifier == Settings.Table)
            {
                current = index;
            }
        }

        int next = current < 0 ? (direction > 0 ? 0 : all.Count - 1) : (current + direction + all.Count) % all.Count;
        SelectTable(all[next].Identifier);
    }
}

/// <summary>Kästen der Module von AF Wave (ohne Oszillatoren) und der Modulationsleiste.</summary>
public sealed partial class WaveEditorViewModel
{
    private readonly MonoControlViewModel[][] _filterHeads = new MonoControlViewModel[2][];

    private List<MonoSectionViewModel> BuildSynthSections()
    {
        TControl WhenSub<TControl>(TControl control)
            where TControl : MonoControlViewModel
            => When(control, sound => sound.Sub.IsEnabled, "Wave_ReasonSubOff", "Wave_FixSubOn", sound => sound.Sub.IsEnabled = true);
        TControl WhenNoise<TControl>(TControl control)
            where TControl : MonoControlViewModel
            => When(control, sound => sound.Noise.IsEnabled, "Wave_ReasonNoiseOff", "Wave_FixNoiseOn", sound => sound.Noise.IsEnabled = true);
        List<MonoSectionViewModel> sections = [.. Oscillators.Select(oscillator => oscillator.Section)];
        sections.Add(Section("Wave_SubNoise",
        [
            Toggle("Wave_SubOn", sound => sound.Sub.IsEnabled, (sound, value) => sound.Sub.IsEnabled = value, mergeKey: "sub.on"),
            WhenSub(Knob("Wave_SubLevel", sound => sound.Sub.Level, (sound, value) => sound.Sub.Level = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "sub.level", destination: WaveModDestination.SubLevel)),
            WhenSub(Choice("Wave_SubShape", sound => (int)sound.Sub.Shape, (sound, value) => sound.Sub.Shape = (WaveSubShape)value, EnumCount<WaveSubShape>(), EnumNames<WaveSubShape>(),
                mergeKey: "sub.shape")),
            WhenSub(Choice("Wave_SubOctave", sound => sound.Sub.OctavesDown - 1, (sound, value) => sound.Sub.OctavesDown = value + 1, 2, index => index == 0 ? "−1" : "−2",
                MonoControlLevel.Expert, mergeKey: "sub.octave")),
            Toggle("Wave_NoiseOn", sound => sound.Noise.IsEnabled, (sound, value) => sound.Noise.IsEnabled = value, mergeKey: "noise.on"),
            WhenNoise(Knob("Wave_NoiseLevel", sound => sound.Noise.Level, (sound, value) => sound.Noise.Level = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "noise.level", destination: WaveModDestination.NoiseLevel)),
            WhenNoise(Choice("Wave_NoiseColor", sound => (int)sound.Noise.Color, (sound, value) => sound.Noise.Color = (NoiseColor)value, EnumCount<NoiseColor>(), EnumNames<NoiseColor>(),
                MonoControlLevel.Expert, mergeKey: "noise.color")),
        ]));
        sections.Add(BuildFilter(0));
        sections.Add(BuildFilter(1));
        sections.Add(BuildEnvelope(0));
        sections.Add(Section("Wave_Play",
        [
            Choice("Wave_PlayMode", sound => (int)sound.PlayMode, (sound, value) => sound.PlayMode = (PolyphonicPlayMode)value,
                EnumCount<PolyphonicPlayMode>(), EnumNames<PolyphonicPlayMode>(), mergeKey: "play.mode"),
            When(Knob("Wave_Voices", sound => sound.VoiceCount, (sound, value) => sound.VoiceCount = (int)value, new MonoKnobScale(1.0, 32.0, Step: 1.0), Count, mergeKey: "play.voices"),
                sound => sound.PlayMode == PolyphonicPlayMode.Poly, "Wave_ReasonNotPoly", "Wave_FixPolyMode", sound => sound.PlayMode = PolyphonicPlayMode.Poly),
            Knob("Wave_Glide", sound => sound.GlideMilliseconds, (sound, value) => sound.GlideMilliseconds = value, new MonoKnobScale(0.0, 2_000.0, Step: 1.0), Milliseconds,
                mergeKey: "play.glide"),
            When(Toggle("Wave_GlideLegato", sound => sound.IsGlideLegatoOnly, (sound, value) => sound.IsGlideLegatoOnly = value, mergeKey: "play.legato"),
                sound => sound.GlideMilliseconds > 0.0, "Poly_ReasonGlideOff", "Poly_FixGlideOn", sound => sound.GlideMilliseconds = 80.0),
        ]));
        sections.Add(Section("Wave_Output",
        [
            Knob("Wave_Volume", sound => sound.OutputGainDecibels, (sound, value) => sound.OutputGainDecibels = value, new MonoKnobScale(-36.0, 12.0, Step: 0.1), Decibels,
                mergeKey: "out.volume", destination: WaveModDestination.Volume),
            Knob("Wave_BendRange", sound => sound.PitchBendRange, (sound, value) => sound.PitchBendRange = value, new MonoKnobScale(0.0, 24.0, Step: 1.0), Semitones,
                mergeKey: "play.bend"),
            Knob("Wave_VelocityToAmplitude", sound => sound.VelocityToAmplitude, (sound, value) => sound.VelocityToAmplitude = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "play.velocity"),
        ]));
        return sections;
    }

    private List<MonoSectionViewModel> BuildModulationSections()
    {
        List<MonoSectionViewModel> sections = [.. Enumerable.Range(1, WaveParameters.EnvelopeCount - 1).Select(BuildEnvelope)];
        sections.AddRange(Modulation.Lfos.Select(lfo => lfo.Section));
        sections.Add(Modulation.Steps.Section);
        sections.Add(Section("Wave_Mpe",
        [
            Toggle("Wave_Mpe", sound => sound.IsMpeEnabled, (sound, value) => sound.IsMpeEnabled = value, mergeKey: "play.mpe"),
            When(Knob("Wave_MpeBendRange", sound => sound.MpePitchBendRange, (sound, value) => sound.MpePitchBendRange = value, new MonoKnobScale(0.0, 96.0, Step: 1.0), Semitones,
                mergeKey: "play.mpeBend"), sound => sound.IsMpeEnabled, "Poly_ReasonMpeOff", "Poly_FixMpeOn", sound => sound.IsMpeEnabled = true),
        ], MonoControlLevel.Expert));
        sections.Add(Modulation.PadSection);
        return sections;
    }

    /// <summary>Kopf eines Filtermoduls: Ein/Aus, Typ, Verschaltung.</summary>
    internal IReadOnlyList<MonoControlViewModel> FilterHead(int index) => _filterHeads[index];

    private MonoSectionViewModel BuildFilter(int index)
    {
        string prefix = "filter" + index.ToString(CultureInfo.InvariantCulture) + ".";
        string number = (index + 1).ToString(CultureInfo.InvariantCulture);
        WaveFilterSettings Filter(WaveParameters sound) => sound.Filters[index];
        int offset = index * ((int)WaveModDestination.Filter2Cutoff - (int)WaveModDestination.Filter1Cutoff);
        WaveModDestination Destination(WaveModDestination first) => (WaveModDestination)((int)first + offset);
        bool IsOn(WaveParameters sound) => Filter(sound).IsEnabled;
        void TurnOn(WaveParameters sound) => Filter(sound).IsEnabled = true;
        string offReason = "Wave_ReasonFilter" + number + "Off";
        string onFix = "Wave_FixFilter" + number + "On";

        // Ein/Aus, Typ und Verschaltung im Kopf; die Verschaltung steht in beiden Filtern und braucht beide.
        _filterHeads[index] =
        [
            Toggle("Wave_ModuleOn", IsOn, (sound, value) => Filter(sound).IsEnabled = value, helpKey: "Help_Wave_FilterOn", mergeKey: prefix + "on"),
            When(Choice("Wave_FilterType", sound => (int)Filter(sound).Type, (sound, value) => Filter(sound).Type = (WaveFilterType)value,
                EnumCount<WaveFilterType>(), EnumNames<WaveFilterType>(), mergeKey: prefix + "type"), IsOn, offReason, onFix, TurnOn),
            When(Choice("Wave_Routing", sound => (int)sound.FilterRouting, (sound, value) => sound.FilterRouting = (WaveFilterRouting)value,
                EnumCount<WaveFilterRouting>(), EnumNames<WaveFilterRouting>(), mergeKey: "filter.routing"),
                sound => sound.Filters[0].IsEnabled && sound.Filters[1].IsEnabled, "Wave_ReasonRoutingNeedsBoth", "Wave_FixBothFiltersOn", sound =>
                {
                    sound.Filters[0].IsEnabled = true;
                    sound.Filters[1].IsEnabled = true;
                }),
        ];
        MonoSectionViewModel section = Section("Wave_Filter" + number,
        [
            Knob("Wave_Cutoff", sound => Filter(sound).CutoffHz, (sound, value) => Filter(sound).CutoffHz = value, new MonoKnobScale(20.0, 20_000.0, true), Hertz,
                mergeKey: prefix + "cutoff", destination: Destination(WaveModDestination.Filter1Cutoff)),
            Knob("Wave_Resonance", sound => Filter(sound).Resonance, (sound, value) => Filter(sound).Resonance = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: prefix + "resonance", destination: Destination(WaveModDestination.Filter1Resonance)),
            Knob("Wave_FilterEnvelope", sound => Filter(sound).EnvelopeOctaves, (sound, value) => Filter(sound).EnvelopeOctaves = value, new MonoKnobScale(-8.0, 8.0, Step: 0.05), Octaves,
                mergeKey: prefix + "env"),
            When(Knob("Wave_FilterMorph", sound => Filter(sound).Morph, (sound, value) => Filter(sound).Morph = value, new MonoKnobScale(0.0, 3.0), MorphName,
                mergeKey: prefix + "morph", destination: Destination(WaveModDestination.Filter1Morph)),
                sound => HasMorph(Filter(sound).Type), "Wave_ReasonNoMorph", "Wave_FixMultimode", sound => Filter(sound).Type = WaveFilterType.Multimode),
            Knob("Wave_FilterDrive", sound => Filter(sound).Drive, (sound, value) => Filter(sound).Drive = value, new MonoKnobScale(1.0, 8.0, true), Plain,
                MonoControlLevel.Expert, mergeKey: prefix + "drive", destination: Destination(WaveModDestination.Filter1Drive)),
            Knob("Wave_KeyTracking", sound => Filter(sound).KeyTracking, (sound, value) => Filter(sound).KeyTracking = value, new MonoKnobScale(0.0, 1.0), Percent,
                MonoControlLevel.Expert, mergeKey: prefix + "key"),
            Choice("Wave_FilterEnvelopeSource", sound => Filter(sound).EnvelopeIndex, (sound, value) => Filter(sound).EnvelopeIndex = value, WaveParameters.EnvelopeCount,
                envelope => string.Format(Culture, Text("Wave_EnvelopeN"), envelope + 1), MonoControlLevel.Expert, mergeKey: prefix + "envSource"),
            Knob("Wave_VelocityToFilter", sound => Filter(sound).VelocityOctaves, (sound, value) => Filter(sound).VelocityOctaves = value, new MonoKnobScale(-4.0, 4.0, Step: 0.05), Octaves,
                MonoControlLevel.Expert, mergeKey: prefix + "vel"),
            Knob("Wave_FilterMix", sound => Filter(sound).Mix, (sound, value) => Filter(sound).Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                MonoControlLevel.Expert, mergeKey: prefix + "mix", destination: Destination(WaveModDestination.Filter1Mix)),
        ]);
        return When(section, IsOn, offReason, onFix, TurnOn);
    }

    /// <summary>Filtertypen mit stufenlosem Übergang (Morph).</summary>
    internal static bool HasMorph(WaveFilterType type) => type is WaveFilterType.Multimode or WaveFilterType.Formant or WaveFilterType.CombPlus or WaveFilterType.CombMinus;

    private MonoSectionViewModel BuildEnvelope(int index)
    {
        string prefix = "env" + index.ToString(CultureInfo.InvariantCulture) + ".";
        EnvelopeSettings Envelope(WaveParameters sound) => sound.Envelopes[index];
        string title = index == 0 ? "Wave_AmpEnvelope" : "Wave_Envelope" + (index + 1).ToString(CultureInfo.InvariantCulture);
        return Section(title,
        [
            Knob("Mono_Delay", sound => Envelope(sound).DelayMilliseconds, (sound, value) => Envelope(sound).DelayMilliseconds = value, new MonoKnobScale(0.0, 2_000.0, Step: 1.0), Milliseconds,
                MonoControlLevel.Expert, mergeKey: prefix + "delay"),
            Knob("Mono_Attack", sound => Envelope(sound).AttackMilliseconds, (sound, value) => Envelope(sound).AttackMilliseconds = value, new MonoKnobScale(0.5, 10_000.0, true), Milliseconds,
                mergeKey: prefix + "attack"),
            Knob("Mono_Hold", sound => Envelope(sound).HoldMilliseconds, (sound, value) => Envelope(sound).HoldMilliseconds = value, new MonoKnobScale(0.0, 2_000.0, Step: 1.0), Milliseconds,
                MonoControlLevel.Expert, mergeKey: prefix + "hold"),
            Knob("Mono_Decay", sound => Envelope(sound).DecayMilliseconds, (sound, value) => Envelope(sound).DecayMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds,
                mergeKey: prefix + "decay"),
            Knob("Mono_Sustain", sound => Envelope(sound).SustainLevel, (sound, value) => Envelope(sound).SustainLevel = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: prefix + "sustain"),
            Knob("Mono_Release", sound => Envelope(sound).ReleaseMilliseconds, (sound, value) => Envelope(sound).ReleaseMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds,
                mergeKey: prefix + "release"),
            Knob("Mono_Curve", sound => Envelope(sound).Curve, (sound, value) => Envelope(sound).Curve = value, new MonoKnobScale(0.0, 1.0), Percent,
                MonoControlLevel.Expert, mergeKey: prefix + "curve"),
            Toggle("Mono_Loop", sound => Envelope(sound).IsLooping, (sound, value) => Envelope(sound).IsLooping = value, MonoControlLevel.Expert, mergeKey: prefix + "loop"),
            Toggle("Wave_EnvelopeSync", sound => sound.EnvelopeTempoSync[index], (sound, value) => sound.EnvelopeTempoSync[index] = value, MonoControlLevel.Expert, mergeKey: prefix + "sync"),
        ], index < 2 ? MonoControlLevel.Standard : MonoControlLevel.Expert);
    }

    private string MorphName(double morph)
    {
        string[] names = ["Mono_MorphLowPass", "Mono_MorphBandPass", "Mono_MorphHighPass", "Mono_MorphNotch"];
        int nearest = Math.Clamp((int)Math.Round(morph), 0, names.Length - 1);
        return Math.Abs(morph - nearest) < 0.08 ? Text(names[nearest]) : morph.ToString("0.00", Culture);
    }
}
