using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Voices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Seiten des Editors von AF Poly.</summary>
public enum PolyEditorPage
{
    /// <summary>Klang: Signalweg mit neun Modulen, Detailfeld, Pad und Modulationsleiste.</summary>
    Sound,

    /// <summary>Chorus, Delay, Hall.</summary>
    Effects,

    /// <summary>Klänge, Ebenen, Split und Stimmenzahl.</summary>
    Presets,
}

/// <summary>Preset-Bibliothek und Dialoge für den Editor von AF Poly.</summary>
/// <param name="Library">Eigene Klänge (Presets\Poly).</param>
/// <param name="Dialogs">Dialoge (Namen eingeben, Fragen).</param>
/// <param name="ReportStatus">Meldung in der Statuszeile.</param>
/// <param name="Voice">Auswahl der Stimme für den Vocoder.</param>
public sealed record PolyEditorServices(PolyPresetLibrary Library, IDialogService Dialogs, Action<string> ReportStatus, VoiceSourceViewModel? Voice = null);

/// <summary>
/// Editor von AF Poly im Instrument-Fenster. Einsteiger sehen die sechs großen Regler und das Pad; ab Standard gibt es
/// die Seiten Klang (Signalweg mit neun Modulen, Detailfeld des gewählten Moduls, Pad, Modulationsleiste), Effekte und
/// Klänge. Experte zeigt in denselben Feldern alle Regler und mischt die Teile der Modelle frei. Was gerade nicht wirkt,
/// bleibt gesperrt an seinem Platz. Die Regler der Seite Klang bearbeiten die gewählte Ebene (A oder B); Stimmen,
/// Ebenen, Effekte und Pad gehören zum ganzen Klang.
/// Jede Änderung ist sofort zu hören, landet als eigener Klang in der Spur und lässt sich rückgängig machen.
/// </summary>
public sealed partial class PolyEditorViewModel : ObservableObject, ISoundPresetHost, ISoundEditor
{
    private static readonly string[] BeginnerMacroIdentifiers = ["brightness", "warmth", "motion", "width", "length", "space"];

    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly PolyEditorServices? _services;
    private readonly WholeSoundEditor _whole;
    private readonly VocoderControls _vocoder;
    private PolyParameters _sound;
    private string _soundData;
    private PolyParameters _referenceSound;
    private List<InstrumentMacroViewModel>? _beginnerMacros;
    private PolyEditorPage _page;
    private bool _isLayerB;
    private string _voicesText = string.Empty;

    /// <summary>Erzeugt den Editor für eine Spur mit AF Poly.</summary>
    public PolyEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, PolyEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        _whole = new WholeSoundEditor(this);
        Level = level;
        _sound = LoadStoredSound();
        _soundData = PolySerializer.Encode(_sound);
        _referenceSound = LoadReferenceSound();
        RevertToPresetCommand = new RelayCommand(RevertToPreset, () => IsEdited);
        AddLayerBCommand = new RelayCommand(AddLayerB, () => _sound.LayerB is null);
        RemoveLayerBCommand = new RelayCommand(RemoveLayerB, () => _sound.LayerB is not null);
        Models = [.. PolyModels.All.Select(model => new PolyModelChipViewModel(this, model))];
        Voices = [.. Enumerable.Range(0, PolySynthesizer.MaximumVoices).Select(index => new PolyVoiceFieldViewModel(index))];
        _vocoder = new VocoderControls(_whole, sound => ((PolyParameters)sound).Vocoder, () => Culture,
            new VocoderDestinations((int)PolyModDestination.VocoderFormant, (int)PolyModDestination.VocoderClarity, (int)PolyModDestination.VocoderUnvoiced, (int)PolyModDestination.VocoderOriginal), false);
        SynthSections = BuildSynthSections();
        ModulationSections = BuildModulationSections();
        Slots = [.. Enumerable.Range(0, PolyParameters.MatrixSlotCount).Select(index => new PolySlotViewModel(this, index))];
        PadAssignments = [.. Enumerable.Range(0, 9).Select(CreatePadAssignment)];
        EffectSections = BuildEffectSections();
        SoundSections = BuildSoundSections();
        Corners = [.. Enumerable.Range(0, 4).Select(index => new PolyMorphCornerViewModel(this, index))];
        Pad = new SoundPadViewModel(_whole, track, card, PadAssignments[0], PadAssignments[3]);
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus);
        BuildModules();
        level.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsBeginner));
            OnPropertyChanged(nameof(IsExpert));
            OnPropertyChanged(nameof(ShowsPages));
            RaisePageChanged();
            RefreshAll();
        };
        card.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(InstrumentCardViewModel.IsEditedPreset) or nameof(InstrumentCardViewModel.CanCompareWithPreset))
            {
                Pad.Refresh();
                RevertToPresetCommand.NotifyCanExecuteChanged();
            }
        };
        track.SoundChanged += (_, _) => Reload();
    }

    /// <summary>Komplexitätsstufe des Bereichs „Editor“.</summary>
    public AreaLevel Level { get; }

    /// <summary>Einsteiger: sechs große Regler und Pad.</summary>
    public bool IsBeginner => Level.IsBeginner;

    /// <summary>Alle Regler; Teile der Modelle frei mischen.</summary>
    public bool IsExpert => Level.IsExpert;

    /// <summary>Seitenumschalter zeigen (ab Standard).</summary>
    public bool ShowsPages => !Level.IsBeginner;

    /// <summary>Seite „Klang“ zu sehen.</summary>
    public bool ShowsSoundPage => ShowsPages && _page == PolyEditorPage.Sound;

    /// <summary>Effekte zu sehen.</summary>
    public bool ShowsEffectsPage => ShowsPages && _page == PolyEditorPage.Effects;

    /// <summary>Klänge zu sehen.</summary>
    public bool ShowsPresetsPage => ShowsPages && _page == PolyEditorPage.Presets;

    /// <summary>Modell und Ebene oben zeigen (Seite Klang).</summary>
    public bool ShowsModelRow => ShowsPages && _page == PolyEditorPage.Sound;

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Bearbeiteter Klang (ohne Schnellregler). Nur lesen; ändern über die Bedienelemente.</summary>
    public PolyParameters Sound => _sound;

    /// <summary>Gezeigte Ebene (A oder, wenn vorhanden, B).</summary>
    public PolyParameters Layer => _isLayerB && _sound.LayerB is { } second ? second : _sound;

    /// <summary>Grundklang für „Doppelklick setzt zurück“.</summary>
    public PolyParameters ReferenceSound => _referenceSound;

    /// <summary>Die vier Modelle.</summary>
    public IReadOnlyList<PolyModelChipViewModel> Models { get; }

    /// <summary>Kästen des Signalwegs in Signalfluss-Reihenfolge (Inhalt der Module).</summary>
    public IReadOnlyList<MonoSectionViewModel> SynthSections { get; }

    /// <summary>Kästen der Modulation (LFOs, Vibrato, Makros, MPE; Inhalt der Reiter der Modulationsleiste).</summary>
    public IReadOnlyList<MonoSectionViewModel> ModulationSections { get; }

    /// <summary>Die 16 Plätze der Matrix.</summary>
    public IReadOnlyList<PolySlotViewModel> Slots { get; }

    /// <summary>Ziele der Pad-Achsen (je drei für X, Y, Z; als Matrix-Plätze von Ebene A gespeichert).</summary>
    public IReadOnlyList<MonoPadAssignmentViewModel> PadAssignments { get; }

    /// <summary>Pad-Ziele nach Achsen gruppiert.</summary>
    public IReadOnlyList<OrganPadAxisGroup> PadAxisGroups =>
        [.. Enumerable.Range(0, 3).Select(axis => new OrganPadAxisGroup(((PadAxis)axis).ToString(), [.. PadAssignments.Skip(axis * 3).Take(3)]))];

    /// <summary>Die vier Ecken des Morph-Modus.</summary>
    public IReadOnlyList<PolyMorphCornerViewModel> Corners { get; }

    /// <summary>Morph-Modus gewählt.</summary>
    public bool IsMorphMode => _sound.PadMode == PadMode.Morph;

    /// <summary>Kästen der Effektseite.</summary>
    public IReadOnlyList<MonoSectionViewModel> EffectSections { get; }

    /// <summary>Kästen der Klänge-Seite (Ebenen, Stimmen).</summary>
    public IReadOnlyList<MonoSectionViewModel> SoundSections { get; }

    /// <summary>Auswahl der Stimme für den Vocoder; null ohne Hauptfenster.</summary>
    public VoiceSourceViewModel? VoiceSource => _services?.Voice;

    /// <summary>Regler des Vocoders in der Einsteiger-Ansicht.</summary>
    public IReadOnlyList<MonoControlViewModel> VocoderBeginnerControls => _vocoder.BeginnerControls;

    /// <summary>Das X/Y-Pad.</summary>
    public SoundPadViewModel Pad { get; }

    /// <summary>Seite „Klänge“.</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Stimmenanzeige: ein Feld je Stimme (sichtbar: die Stimmenzahl des Klangs).</summary>
    public IReadOnlyList<PolyVoiceFieldViewModel> Voices { get; }

    /// <summary>Felder der Stimmenzahl des Klangs.</summary>
    public IReadOnlyList<PolyVoiceFieldViewModel> VisibleVoices => [.. Voices.Take(_sound.VoiceCount)];

    /// <summary>„5 von 16 Stimmen klingen“.</summary>
    public string VoicesText => _voicesText;

    /// <summary>Die sechs großen Regler der Einsteiger-Ansicht (dieselben wie auf der Gerätekarte, automatisierbar).</summary>
    public IReadOnlyList<InstrumentMacroViewModel> BeginnerMacros
    {
        get
        {
            List<InstrumentMacroViewModel> current = [.. BeginnerMacroIdentifiers.Select(identifier => _card.Macros.FirstOrDefault(macro => macro.Identifier == identifier)).OfType<InstrumentMacroViewModel>()];
            if (_beginnerMacros is null || !current.SequenceEqual(_beginnerMacros))
            {
                _beginnerMacros = current;
            }

            return _beginnerMacros;
        }
    }

    /// <summary>Gezeigte Seite.</summary>
    public PolyEditorPage Page
    {
        get => _page;
        set
        {
            if (SetProperty(ref _page, value))
            {
                RaisePageChanged();
            }
        }
    }

    /// <summary>Seite „Klang“ ist gewählt.</summary>
    public bool IsSoundPage
    {
        get => _page == PolyEditorPage.Sound;
        set => SelectPage(value, PolyEditorPage.Sound);
    }

    /// <summary>Seite „Effekte“ ist gewählt.</summary>
    public bool IsEffectsPage
    {
        get => _page == PolyEditorPage.Effects;
        set => SelectPage(value, PolyEditorPage.Effects);
    }

    /// <summary>Seite „Klänge“ ist gewählt.</summary>
    public bool IsPresetsPage
    {
        get => _page == PolyEditorPage.Presets;
        set => SelectPage(value, PolyEditorPage.Presets);
    }

    /// <summary>Ebene A wird bearbeitet.</summary>
    public bool IsLayerA
    {
        get => !IsLayerBShown;
        set
        {
            if (value)
            {
                SelectLayer(false);
            }
        }
    }

    /// <summary>Ebene B wird bearbeitet (nur, wenn sie einen Klang hat).</summary>
    public bool IsLayerBShown
    {
        get => _isLayerB && _sound.LayerB is not null;
        set
        {
            if (value)
            {
                SelectLayer(true);
            }
        }
    }

    /// <summary>Ebene B ist leer: der Hinweis „Zweiten Klang dazunehmen“ steht an ihrer Stelle.</summary>
    public bool IsLayerBEmpty => _sound.LayerB is null;

    /// <summary>Ebene B hat einen Klang (lässt sich wählen).</summary>
    public bool HasLayerB => _sound.LayerB is not null;

    /// <summary>Ebene B mit einer Kopie von A anlegen (Dual).</summary>
    public IRelayCommand AddLayerBCommand { get; }

    /// <summary>Ebene B leeren.</summary>
    public IRelayCommand RemoveLayerBCommand { get; }

    /// <summary>Name des Klangs.</summary>
    public string SoundName
    {
        get => _sound.Name;
        set => ChangeWhole("name", sound => sound.Name = (value ?? string.Empty).Trim());
    }

    /// <summary>Im Morph-Modus klingen die vier Ecken; die Regler bearbeiten den Grundklang.</summary>
    public bool IsMorphActive => _sound.PadMode == PadMode.Morph && _sound.MorphCorners.All(corner => corner is not null);

    /// <summary>Der Klang weicht vom Werks-Preset bzw. vom eigenen Preset ab.</summary>
    public bool IsEdited => _card.IsEditedPreset
        || (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && !string.Equals(own.Data, Definition.InstrumentData, StringComparison.Ordinal));

    /// <summary>Zurück zum unveränderten Preset (rückgängig zu machen).</summary>
    public IRelayCommand RevertToPresetCommand { get; }

    /// <summary>Kennung des gespielten Presets.</summary>
    public string CurrentPresetIdentifier => Definition.PresetIdentifier;

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.Poly;

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    object ISoundEditor.EditedSound => Layer;

    object ISoundEditor.ReferenceEditedSound => _isLayerB && _referenceSound.LayerB is { } second ? second : _referenceSound;

    void ISoundEditor.ChangeSound(string mergeKey, Action<object> apply) => Change(mergeKey, layer => apply(layer));

    bool ISoundEditor.KeepsInactiveControls => true;

    /// <summary>Das Instrument in der Engine (für die Stimmenanzeige; nur lesen).</summary>
    internal PolySynthesizer? Synthesizer => _track.Runtime.InstrumentNode.Instrument as PolySynthesizer;

    /// <summary>Bearbeiter des ganzen Klangs (Stimmen, Ebenen, Effekte, Pad).</summary>
    internal ISoundEditor Whole => _whole;

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => PolySerializer.Encode(SoundWithCardMacros(name.Trim()));

    void ISoundPresetHost.UseUserPreset(UserPreset preset)
    {
        Definition.InstrumentData = preset.Data;
        Definition.PresetIdentifier = preset.Identifier;
        Definition.InstrumentMacros.Clear();
        _card.RefreshEngine();
        Reload();
    }

    /// <summary>
    /// Liest die Stimmen der Engine neu (Anzeige, etwa 30-mal je Sekunde aus der Ansicht): welche klingen, zu welcher
    /// Ebene sie gehören und wie weit ihre Vintage-Streuung reicht.
    /// </summary>
    public void RefreshLive()
    {
        PolySynthesizer? synthesizer = Synthesizer;
        int count = _sound.VoiceCount;
        int sounding = 0;
        for (int index = 0; index < Voices.Count; index++)
        {
            PolyVoice? voice = synthesizer is not null && index < synthesizer.VoiceList.Count ? synthesizer.VoiceList[index] : null;
            bool isSounding = voice?.IsActive == true && index < count;
            sounding += isSounding ? 1 : 0;
            double vintage = voice is not null && voice.IsSecondLayer && _sound.LayerB is { } second ? second.Vintage : _sound.Vintage;
            Voices[index].Update(isSounding, voice?.IsSecondLayer == true, (voice?.FirstSpread ?? 0.0) * vintage * 3.0, (voice?.CutoffSpread ?? 0.0) * vintage * 3.0);
        }

        string text = string.Format(Culture, Text("Poly_VoicesSounding"), sounding, count);
        if (text != _voicesText)
        {
            _voicesText = text;
            OnPropertyChanged(nameof(VoicesText));
        }

        RefreshLiveControls(Environment.TickCount64);
        VoiceSource?.RefreshLive();
        if (_sound.Vocoder.IsEnabled)
        {
            _vocoderVisual?.Refresh();
        }
    }

    /// <summary>
    /// Der Klang so, wie er gerade klingt: mit den Reglern der Karte. Im Morph-Modus nur mit der Pad-Lage (die Ecken
    /// bleiben erhalten).
    /// </summary>
    internal PolyParameters SoundWithCardMacros(string name)
    {
        PolyParameters named = _sound.Clone();
        named.Name = name;
        Dictionary<string, double> macros = Definition.InstrumentMacros;
        if (named.PadMode == PadMode.Morph)
        {
            named.PadX = macros.TryGetValue("padX", out double x) ? x / 100.0 : named.PadX;
            named.PadY = macros.TryGetValue("padY", out double y) ? y / 100.0 : named.PadY;
            named.PadZ = macros.TryGetValue("padZ", out double z) ? z / 100.0 : named.PadZ;
            return named.Normalize();
        }

        PolyMacros.Apply(named, (identifier, fallback) => macros.TryGetValue(identifier, out double value) ? value : fallback);
        return named.Normalize();
    }

    /// <summary>Ändert die gezeigte Ebene (ein Rückgängig-Schritt; schnelle Folgeänderungen desselben Werts verschmelzen).</summary>
    internal void Change(string mergeKey, Action<PolyParameters> apply)
        => ChangeWhole((_isLayerB ? "b." : "a.") + mergeKey, sound => apply(_isLayerB && sound.LayerB is { } second ? second : sound));

    /// <summary>Ändert den ganzen Klang (Ebenen, Stimmen, Effekte, Pad).</summary>
    internal void ChangeWhole(string mergeKey, Action<PolyParameters> apply)
    {
        PolyParameters changed = _sound.Clone();
        apply(changed);
        changed.Normalize();
        string newData = PolySerializer.Encode(changed);
        string previousData = Definition.InstrumentData;
        if (newData == _soundData)
        {
            return;
        }

        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "poly." + mergeKey, previousData, newData, StoreData, "Edit_PolySound"));
    }

    /// <summary>Liest den Klang neu aus der Spur (anderes Preset, Rückgängig).</summary>
    public void Reload()
    {
        _sound = LoadStoredSound();
        _soundData = PolySerializer.Encode(_sound);
        _referenceSound = LoadReferenceSound();
        RefreshAll();
    }

    /// <summary>Fenster geschlossen: eine vom Pad gehaltene Note beenden.</summary>
    public void EndAudition() => Pad.ReleaseHeldNote();

    // ---- Formatierung ----

    internal string Hertz(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString(value >= 10_000.0 ? "0.0" : "0.00", Culture) + " kHz"
        : value.ToString(value >= 100.0 ? "0" : "0.0", Culture) + " Hz";

    internal string Milliseconds(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString("0.00", Culture) + " s"
        : value.ToString(value >= 10.0 ? "0" : "0.0", Culture) + " ms";

    internal string Seconds(double value) => value.ToString("0.0", Culture) + " s";

    internal string Percent(double fraction) => (fraction * 100.0).ToString("0", Culture) + " %";

    internal string SignedPercent(double fraction) => (fraction * 100.0).ToString("+0;−0;0", Culture) + " %";

    internal string Octaves(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " " + Text("Mono_UnitOctaves");

    internal string Semitones(double value) => value.ToString("+0;−0;0", Culture) + " " + Text("Mono_UnitSemitones");

    internal string Cents(double value) => value.ToString("+0;−0;0", Culture) + " ct";

    internal string Decibels(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " dB";

    internal string Count(double value) => value.ToString("0", Culture);

    internal string NoteName(double value)
    {
        string[] names = ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "B"];
        int note = (int)Math.Round(value);
        return names[((note % 12) + 12) % 12] + ((note / 12) - 1).ToString(CultureInfo.InvariantCulture);
    }

    internal string EnumName<TEnum>(TEnum value)
        where TEnum : struct, Enum
        => Text("Poly_" + typeof(TEnum).Name + "_" + value.ToString());

    internal Func<int, string> EnumNames<TEnum>()
        where TEnum : struct, Enum
        => index => EnumName((TEnum)Enum.ToObject(typeof(TEnum), index));

    internal static int EnumCount<TEnum>()
        where TEnum : struct, Enum
        => Enum.GetValues<TEnum>().Length;

    internal void RefreshAll()
    {
        foreach (MonoSectionViewModel section in SynthSections.Concat(ModulationSections).Concat(EffectSections).Concat(SoundSections))
        {
            section.Refresh();
        }

        foreach (PolyModelChipViewModel model in Models)
        {
            model.Refresh();
        }

        foreach (PolySlotViewModel slot in Slots)
        {
            slot.Refresh();
        }

        foreach (MonoPadAssignmentViewModel assignment in PadAssignments)
        {
            assignment.Destination.Refresh();
            assignment.Amount.Refresh();
        }

        foreach (PolyMorphCornerViewModel corner in Corners)
        {
            corner.Refresh();
        }

        Pad?.Refresh();
        Presets?.Refresh();
        RefreshModuleSummaries();
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(IsMorphActive));
        OnPropertyChanged(nameof(IsMorphMode));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(BeginnerMacros));
        OnPropertyChanged(nameof(Layer));
        OnPropertyChanged(nameof(IsLayerA));
        OnPropertyChanged(nameof(IsLayerBShown));
        OnPropertyChanged(nameof(IsLayerBEmpty));
        OnPropertyChanged(nameof(HasLayerB));
        OnPropertyChanged(nameof(VisibleVoices));
        RevertToPresetCommand.NotifyCanExecuteChanged();
        AddLayerBCommand.NotifyCanExecuteChanged();
        RemoveLayerBCommand.NotifyCanExecuteChanged();
    }

    private void SelectPage(bool isSelected, PolyEditorPage page)
    {
        if (isSelected)
        {
            Page = page;
        }
    }

    private void SelectLayer(bool isLayerB)
    {
        bool target = isLayerB && _sound.LayerB is not null;
        if (target != _isLayerB)
        {
            _isLayerB = target;
            RefreshAll();
        }
    }

    private void AddLayerB()
    {
        ChangeWhole("layerB.add", sound =>
        {
            PolyParameters second = sound.Clone();
            second.Name = string.Empty;
            sound.LayerB = second;
            sound.LayerMode = PolyLayerMode.Dual;
        });
        SelectLayer(true);
    }

    private void RemoveLayerB()
    {
        _isLayerB = false;
        ChangeWhole("layerB.remove", sound =>
        {
            sound.LayerB = null;
            sound.LayerMode = PolyLayerMode.Off;
        });
        RefreshAll();
    }

    private void RaisePageChanged()
    {
        OnPropertyChanged(nameof(IsSoundPage));
        OnPropertyChanged(nameof(IsEffectsPage));
        OnPropertyChanged(nameof(IsPresetsPage));
        OnPropertyChanged(nameof(ShowsSoundPage));
        OnPropertyChanged(nameof(ShowsEffectsPage));
        OnPropertyChanged(nameof(ShowsPresetsPage));
        OnPropertyChanged(nameof(ShowsModelRow));
    }

    private PolyParameters LoadStoredSound()
    {
        TrackDefinition definition = Definition;
        if (PolySerializer.TryDecode(definition.InstrumentData) is { } stored)
        {
            return stored;
        }

        // Werks-Preset: der Pegelabgleich der Spur wandert in den Klang, damit er beim Bearbeiten gleich laut bleibt.
        PolyParameters preset = (PolyPresets.FindByIdentifier(definition.PresetIdentifier) ?? PolyPresets.Default).CreateParameters();
        preset.OutputGainDecibels += InstrumentLevelCalibration.TrimDecibels(definition);
        if (string.IsNullOrEmpty(preset.Name))
        {
            preset.Name = InstrumentCatalog.DescribeSound(definition, Culture);
        }

        return preset.Normalize();
    }

    private PolyParameters LoadReferenceSound()
    {
        if (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && PolySerializer.TryDecode(own.Data) is { } ownSound)
        {
            return ownSound;
        }

        return (PolyPresets.FindByIdentifier(Definition.PresetIdentifier) ?? PolyPresets.Default).CreateParameters().Normalize();
    }

    private void StoreData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        _sound = LoadStoredSound();
        _soundData = PolySerializer.Encode(_sound);
        if (_sound.LayerB is null)
        {
            _isLayerB = false;
        }

        _card.RefreshEngine();
        RefreshAll();
    }

    private void RevertToPreset()
    {
        if (!IsEdited)
        {
            return;
        }

        string previousData = Definition.InstrumentData;
        string presetData = _services?.Library.Find(Definition.PresetIdentifier)?.Data ?? string.Empty;
        StoreData(presetData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "poly.revert", previousData, presetData, StoreData, "Edit_PolySound"));
    }

    // Bearbeiter des ganzen Klangs: Stimmen, Ebenen, Effekte und Pad gehören nicht zu einer Ebene.
    private sealed class WholeSoundEditor(PolyEditorViewModel owner) : ISoundPadHost
    {
        public object EditedSound => owner._sound;

        public object ReferenceEditedSound => owner._referenceSound;

        public object? LiveSound => owner._liveWhole;

        public object? StaticSound => owner._liveWhole is null ? null : owner._staticWhole;

        public bool IsExpert => owner.IsExpert;

        public CultureInfo Culture => owner.Culture;

        public IReadOnlyList<string> PadCornerNames => [.. owner._sound.MorphCorners.Select(corner => corner is null
            ? owner.Text("Mono_CornerEmpty")
            : string.IsNullOrWhiteSpace(corner.Name) ? owner.Text("Mono_CornerSet") : corner.Name)];

        public string Text(string key) => owner.Text(key);

        public void ChangeSound(string mergeKey, Action<object> apply) => owner.ChangeWhole(mergeKey, sound => apply(sound));

        public bool KeepsInactiveControls => true;

        public ISoundModulationHost? ModulationHost => owner;

        public IReadOnlyList<string> PadTargetNames(PadAxis axis)
        {
            PolyModSource source = PadSource(axis);
            return [.. owner._sound.Matrix
                .Where(slot => slot.IsActive && slot.Source == source)
                .Select(slot => owner.EnumName(slot.Destination))];
        }
    }
}
