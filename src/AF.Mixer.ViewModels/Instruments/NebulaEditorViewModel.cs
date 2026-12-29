using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Seiten des Editors von AF Nebula.</summary>
public enum NebulaEditorPage
{
    /// <summary>Klang: Signalweg mit neun Modulen, Detailfeld, Pad und Modulationsleiste.</summary>
    Sound,

    /// <summary>Chorus, Delay, Hall.</summary>
    Effects,

    /// <summary>Klänge, Ebenen, Split und Stimmenzahl.</summary>
    Presets,
}

/// <summary>Preset-Bibliothek und Dialoge für den Editor von AF Nebula.</summary>
/// <param name="Library">Eigene Klänge (Presets\Nebula).</param>
/// <param name="Dialogs">Dialoge (Namen eingeben, Fragen).</param>
/// <param name="Files">Datei-Dialoge (Aufnahmen laden).</param>
/// <param name="ReportStatus">Meldung in der Statuszeile.</param>
/// <param name="Voice">Auswahl des Live-Eingangs.</param>
/// <param name="Sources">Klänge anderer Spuren und Audio-Clips, die sich als Aufnahme übernehmen lassen.</param>
public sealed record NebulaEditorServices(NebulaPresetLibrary Library, IDialogService Dialogs, IFileDialogService Files, Action<string> ReportStatus, Voices.VoiceSourceViewModel? Voice = null, Func<IReadOnlyList<NebulaSourceOffer>>? Sources = null);

/// <summary>Ein Klang des Projekts, der sich als Aufnahme übernehmen lässt.</summary>
/// <param name="Name">Name der Spur oder des Clips.</param>
/// <param name="IsInstrument">Der Ton eines Instruments (sonst ein Audio-Clip).</param>
/// <param name="Capture">Liefert die Aufnahme; null, wenn nichts klingt.</param>
public sealed record NebulaSourceOffer(string Name, bool IsInstrument, Func<(float[] Left, float[] Right, int SampleRate)?> Capture);

/// <summary>
/// Editor von AF Nebula im Instrumentfenster: Seiten Klang, Effekte und Klänge. Auf „Klang“ oben der Signalweg aus neun
/// Karten, darunter die Aufnahme mit den klingenden Körnern und dem Kornregen, dann das Detailfeld der gewählten Karte mit
/// Wolken, Pad oder Live-Eingang und unten die Modulationsleiste. Alle Stufen sehen dieselbe Oberfläche.
/// </summary>
public sealed partial class NebulaEditorViewModel : ObservableObject, ISoundPresetHost, ISoundEditor
{
    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly NebulaEditorServices? _services;
    private readonly WholeSoundEditor _whole;
    private NebulaParameters _sound;
    private string _soundData;
    private NebulaParameters _referenceSound;
    private NebulaEditorPage _page;
    private string _voicesText = string.Empty;

    /// <summary>Erzeugt den Editor für eine Spur mit AF Nebula.</summary>
    public NebulaEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, NebulaEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        _whole = new WholeSoundEditor(this);
        Level = level;
        _sound = LoadStoredSound();
        _soundData = NebulaSerializer.Encode(_sound);
        _referenceSound = LoadReferenceSound();
        RevertToPresetCommand = new RelayCommand(RevertToPreset, () => IsEdited);
        StepEditor = new NebulaStepEditorViewModel(this);
        CloudChips = [.. Enumerable.Range(0, NebulaParameters.CloudCount).Select(index => new NebulaCloudChipViewModel(this, index))];
        CloudLevels = [.. Enumerable.Range(0, NebulaParameters.CloudCount).Select(index => new NebulaCloudLevelViewModel(this, index))];
        Travels = options("cloud.travel", sound => selected(sound).Travel, (sound, value) => selected(sound).Travel = value);
        Scopes = options("cloud.scope", sound => selected(sound).Scope, (sound, value) => selected(sound).Scope = value);
        Flows = options("cloud.flow", sound => selected(sound).Flow, (sound, value) => selected(sound).Flow = value);
        Tunings = options("cloud.tuning", sound => selected(sound).Tuning, (sound, value) => selected(sound).Tuning = value);
        IntervalKinds = options("cloud.intervals", sound => selected(sound).Intervals, (sound, value) => selected(sound).Intervals = value);
        RemoveCloudCommand = new RelayCommand(removeCloud, () => _sound.Clouds.Count(cloud => cloud.IsEnabled) > 1 && _sound.Clouds[_selectedCloud].IsEnabled);
        CaptureLiveCommand = new RelayCommand(captureLive, () => IsLiveCloud);
        VariationCommand = new RelayCommand(vary);
        NewSoundCommand = new RelayCommand(startNewSound);
        Voices = [.. Enumerable.Range(0, NebulaSynthesizer.MaximumVoices).Select(index => new PolyVoiceFieldViewModel(index))];
        SynthSections = BuildSynthSections();
        ModulationSections = BuildModulationSections();
        Slots = [.. Enumerable.Range(0, NebulaParameters.MatrixSlotCount).Select(index => new NebulaSlotViewModel(this, index))];
        PadAssignments = [.. Enumerable.Range(0, 9).Select(CreatePadAssignment)];
        EffectSections = BuildEffectSections();
        SoundSections = BuildSoundSections();
        Corners = [.. Enumerable.Range(0, 4).Select(index => new NebulaMorphCornerViewModel(this, index))];
        Pad = new SoundPadViewModel(_whole, track, card, PadAssignments[0], PadAssignments[3]);
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus);
        BuildModules();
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

    /// <summary>AF Nebula zeigt auf allen Stufen dieselbe Oberfläche mit allen Reglern.</summary>
    public bool IsExpert => true;

    /// <summary>Seite „Klang“ zu sehen.</summary>
    public bool ShowsSoundPage => _page == NebulaEditorPage.Sound;

    /// <summary>Effekte zu sehen.</summary>
    public bool ShowsEffectsPage => _page == NebulaEditorPage.Effects;

    /// <summary>Klänge zu sehen.</summary>
    public bool ShowsPresetsPage => _page == NebulaEditorPage.Presets;

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Bearbeiteter Klang (ohne Schnellregler). Nur lesen; ändern über die Bedienelemente.</summary>
    public NebulaParameters Sound => _sound;

    /// <summary>Gezeigte Ebene (A oder, wenn vorhanden, B).</summary>
    public NebulaParameters Layer => _sound;

    /// <summary>Grundklang für „Doppelklick setzt zurück“.</summary>
    public NebulaParameters ReferenceSound => _referenceSound;

    /// <summary>Die Schritte zum Zeichnen.</summary>
    public NebulaStepEditorViewModel StepEditor { get; }

    /// <summary>Verändert den Klang in sinnvollen Grenzen (ein Rückgängig-Schritt).</summary>
    public IRelayCommand VariationCommand { get; }

    /// <summary>Beginnt einen neuen Klang mit einer Wolke (ein Rückgängig-Schritt).</summary>
    public IRelayCommand NewSoundCommand { get; }

    /// <summary>Kästen des Signalwegs in Signalfluss-Reihenfolge (Inhalt der Module).</summary>
    public IReadOnlyList<MonoSectionViewModel> SynthSections { get; }

    /// <summary>Kästen der Modulation (LFOs, Vibrato, Makros, MPE; Inhalt der Reiter der Modulationsleiste).</summary>
    public IReadOnlyList<MonoSectionViewModel> ModulationSections { get; }

    /// <summary>Die 16 Plätze der Matrix.</summary>
    public IReadOnlyList<NebulaSlotViewModel> Slots { get; }

    /// <summary>Ziele der Pad-Achsen (je drei für X, Y, Z; als Matrix-Plätze von Ebene A gespeichert).</summary>
    public IReadOnlyList<MonoPadAssignmentViewModel> PadAssignments { get; }

    /// <summary>Pad-Ziele nach Achsen gruppiert.</summary>
    public IReadOnlyList<OrganPadAxisGroup> PadAxisGroups =>
        [.. Enumerable.Range(0, 3).Select(axis => new OrganPadAxisGroup(((PadAxis)axis).ToString(), [.. PadAssignments.Skip(axis * 3).Take(3)]))];

    /// <summary>Die vier Ecken des Morph-Modus.</summary>
    public IReadOnlyList<NebulaMorphCornerViewModel> Corners { get; }

    /// <summary>Morph-Modus gewählt.</summary>
    public bool IsMorphMode => _sound.PadMode == PadMode.Morph;

    /// <summary>Kästen der Effektseite.</summary>
    public IReadOnlyList<MonoSectionViewModel> EffectSections { get; }

    /// <summary>Kästen der Klänge-Seite (Ebenen, Stimmen).</summary>
    public IReadOnlyList<MonoSectionViewModel> SoundSections { get; }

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

    /// <summary>Gezeigte Seite.</summary>
    public NebulaEditorPage Page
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
        get => _page == NebulaEditorPage.Sound;
        set => SelectPage(value, NebulaEditorPage.Sound);
    }

    /// <summary>Seite „Effekte“ ist gewählt.</summary>
    public bool IsEffectsPage
    {
        get => _page == NebulaEditorPage.Effects;
        set => SelectPage(value, NebulaEditorPage.Effects);
    }

    /// <summary>Seite „Klänge“ ist gewählt.</summary>
    public bool IsPresetsPage
    {
        get => _page == NebulaEditorPage.Presets;
        set => SelectPage(value, NebulaEditorPage.Presets);
    }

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

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.Nebula;

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    object ISoundEditor.EditedSound => Layer;

    object ISoundEditor.ReferenceEditedSound => _referenceSound;

    void ISoundEditor.ChangeSound(string mergeKey, Action<object> apply) => Change(mergeKey, layer => apply(layer));

    bool ISoundEditor.KeepsInactiveControls => true;

    /// <summary>Das Instrument in der Engine (für die Stimmenanzeige; nur lesen).</summary>
    internal NebulaSynthesizer? Synthesizer => _track.Runtime.InstrumentNode.Instrument as NebulaSynthesizer;

    /// <summary>Bearbeiter des ganzen Klangs (Stimmen, Ebenen, Effekte, Pad).</summary>
    internal ISoundEditor Whole => _whole;

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => NebulaSerializer.Encode(SoundWithCardMacros(name.Trim()));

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
        NebulaSynthesizer? synthesizer = Synthesizer;
        int count = _sound.VoiceCount;
        int sounding = 0;
        for (int index = 0; index < Voices.Count; index++)
        {
            NebulaVoice? voice = synthesizer is not null && index < synthesizer.VoiceList.Count ? synthesizer.VoiceList[index] : null;
            bool isSounding = voice?.IsActive == true && index < count;
            sounding += isSounding ? 1 : 0;
            Voices[index].Update(isSounding, false, 0.0, 0.0);
        }

        string text = string.Format(Culture, Text("Poly_VoicesSounding"), sounding, count);
        if (text != _voicesText)
        {
            _voicesText = text;
            OnPropertyChanged(nameof(VoicesText));
        }

        // Laufender Schritt der Schritte: in der Leiste und im Bild des Reiters.
        if (StepEditor.UpdateLive(sounding > 0 ? synthesizer?.LiveStep ?? -1 : -1))
        {
            _modulators.FirstOrDefault(modulator => modulator.BarEditor is not null)?.Visual.Refresh();
        }

        VoiceSource?.RefreshLive();
        refreshGrainCount(synthesizer, sounding);

        RefreshLiveControls(Environment.TickCount64);
    }

    /// <summary>
    /// Der Klang so, wie er gerade klingt: mit den Reglern der Karte. Im Morph-Modus nur mit der Pad-Lage (die Ecken
    /// bleiben erhalten).
    /// </summary>
    internal NebulaParameters SoundWithCardMacros(string name)
    {
        NebulaParameters named = _sound.Clone();
        named.Name = name;
        Dictionary<string, double> macros = Definition.InstrumentMacros;
        if (named.PadMode == PadMode.Morph)
        {
            named.PadX = macros.TryGetValue("padX", out double x) ? x / 100.0 : named.PadX;
            named.PadY = macros.TryGetValue("padY", out double y) ? y / 100.0 : named.PadY;
            named.PadZ = macros.TryGetValue("padZ", out double z) ? z / 100.0 : named.PadZ;
            return named.Normalize();
        }

        NebulaMacros.Apply(named, (identifier, fallback) => macros.TryGetValue(identifier, out double value) ? value : fallback);
        return named.Normalize();
    }

    /// <summary>Ändert die gezeigte Ebene (ein Rückgängig-Schritt; schnelle Folgeänderungen desselben Werts verschmelzen).</summary>
    internal void Change(string mergeKey, Action<NebulaParameters> apply)
        => ChangeWhole(mergeKey, apply);

    /// <summary>Ändert den ganzen Klang (Ebenen, Stimmen, Effekte, Pad).</summary>
    internal void ChangeWhole(string mergeKey, Action<NebulaParameters> apply)
    {
        NebulaParameters changed = _sound.Clone();
        apply(changed);
        changed.Normalize();
        string newData = NebulaSerializer.Encode(changed);
        string previousData = Definition.InstrumentData;
        if (newData == _soundData)
        {
            return;
        }

        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "nebula." + mergeKey, previousData, newData, StoreData, "Edit_NebulaSound"));
    }

    /// <summary>Liest den Klang neu aus der Spur (anderes Preset, Rückgängig).</summary>
    public void Reload()
    {
        _sound = LoadStoredSound();
        _soundData = NebulaSerializer.Encode(_sound);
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

    internal string EnumName<TEnum>(TEnum value)
        where TEnum : struct, Enum
        => Text("Nebula_" + typeof(TEnum).Name + "_" + value.ToString());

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

        StepEditor?.Refresh();
        refreshClouds();
        foreach (NebulaSlotViewModel slot in Slots)
        {
            slot.Refresh();
        }

        foreach (MonoPadAssignmentViewModel assignment in PadAssignments)
        {
            assignment.Destination.Refresh();
            assignment.Amount.Refresh();
        }

        foreach (NebulaMorphCornerViewModel corner in Corners)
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
        OnPropertyChanged(nameof(Layer));
        OnPropertyChanged(nameof(IsTimeOrder));
        OnPropertyChanged(nameof(IsTimbreOrder));
        OnPropertyChanged(nameof(OrderDescription));
        OnPropertyChanged(nameof(IsLiveFrozen));
        OnPropertyChanged(nameof(IsLiveCloud));
        CaptureLiveCommand?.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(VisibleVoices));
        RevertToPresetCommand.NotifyCanExecuteChanged();
    }

    private void SelectPage(bool isSelected, NebulaEditorPage page)
    {
        if (isSelected)
        {
            Page = page;
        }
    }

    private void RaisePageChanged()
    {
        OnPropertyChanged(nameof(IsSoundPage));
        OnPropertyChanged(nameof(IsEffectsPage));
        OnPropertyChanged(nameof(IsPresetsPage));
        OnPropertyChanged(nameof(ShowsSoundPage));
        OnPropertyChanged(nameof(ShowsEffectsPage));
        OnPropertyChanged(nameof(ShowsPresetsPage));
    }

    private NebulaParameters LoadStoredSound()
    {
        TrackDefinition definition = Definition;
        if (NebulaSerializer.TryDecode(definition.InstrumentData) is { } stored)
        {
            return stored;
        }

        NebulaParameters preset = (NebulaPresets.FindByIdentifier(definition.PresetIdentifier) ?? NebulaPresets.Default).CreateParameters();
        if (string.IsNullOrEmpty(preset.Name))
        {
            preset.Name = InstrumentCatalog.DescribeSound(definition, Culture);
        }

        return preset.Normalize();
    }

    private NebulaParameters LoadReferenceSound()
    {
        if (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && NebulaSerializer.TryDecode(own.Data) is { } ownSound)
        {
            return ownSound;
        }

        return (NebulaPresets.FindByIdentifier(Definition.PresetIdentifier) ?? NebulaPresets.Default).CreateParameters().Normalize();
    }

    private void StoreData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        _sound = LoadStoredSound();
        _soundData = NebulaSerializer.Encode(_sound);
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
        _undoHistory.Record(new InstrumentDataEdit(Definition, "nebula.revert", previousData, presetData, StoreData, "Edit_NebulaSound"));
    }

    // Bearbeiter des ganzen Klangs: Stimmen, Ebenen, Effekte und Pad gehören nicht zu einer Ebene.
    private sealed class WholeSoundEditor(NebulaEditorViewModel owner) : ISoundPadHost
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

        public IReadOnlyList<string> PadTargetNames(PadAxis axis)
        {
            NebulaModSource source = PadSource(axis);
            return [.. owner._sound.Matrix
                .Where(slot => slot.IsActive && slot.Source == source)
                .Select(slot => owner.EnumName(slot.Destination))];
        }
    }
}
