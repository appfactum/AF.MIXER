using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ab welcher Stufe ein Bedienelement des AF Mono zu sehen ist.</summary>
public enum MonoControlLevel
{
    /// <summary>Ab Standard.</summary>
    Standard,

    /// <summary>Nur Experte.</summary>
    Expert,
}

/// <summary>Abbildung eines Werts auf die Reglerstellung 0 … 1 (linear oder logarithmisch, mit Rasterung).</summary>
/// <param name="Minimum">Kleinster Wert.</param>
/// <param name="Maximum">Größter Wert.</param>
/// <param name="IsLogarithmic">Logarithmisch (Frequenzen, Zeiten).</param>
/// <param name="Step">Raster (0 = stufenlos).</param>
public readonly record struct MonoKnobScale(double Minimum, double Maximum, bool IsLogarithmic = false, double Step = 0.0)
{
    /// <summary>Bereich um null (Bogen ab der Mitte).</summary>
    public bool IsBipolar => Minimum < 0.0 && Maximum > 0.0;

    /// <summary>Wert → Stellung.</summary>
    public double ToPosition(double value)
    {
        double clamped = Math.Clamp(double.IsFinite(value) ? value : Minimum, Minimum, Maximum);
        if (IsLogarithmic && Minimum > 0.0)
        {
            return Math.Log(clamped / Minimum) / Math.Log(Maximum / Minimum);
        }

        return Maximum > Minimum ? (clamped - Minimum) / (Maximum - Minimum) : 0.0;
    }

    /// <summary>Stellung → Wert (gerastert).</summary>
    public double FromPosition(double position)
    {
        double clamped = Math.Clamp(double.IsFinite(position) ? position : 0.0, 0.0, 1.0);
        double value = IsLogarithmic && Minimum > 0.0
            ? Minimum * Math.Pow(Maximum / Minimum, clamped)
            : Minimum + ((Maximum - Minimum) * clamped);
        if (Step > 0.0)
        {
            value = Math.Round(value / Step) * Step;
        }
        else
        {
            // Sinnvolle Genauigkeit für Speicherung und Anzeige: drei signifikante Stellen.
            double magnitude = Math.Abs(value);
            double digits = magnitude <= 0.0 ? 0.0 : Math.Floor(Math.Log10(magnitude));
            double grid = Math.Pow(10.0, digits - 2.0);
            value = Math.Round(value / grid) * grid;
        }

        return Math.Clamp(value, Minimum, Maximum);
    }
}

/// <summary>
/// Was die Bedienelemente vom Editor eines Instruments brauchen (AF Mono, AF Organ): den bearbeiteten Klang, den
/// Grundklang, Texte, die Stufe und eine rückgängig zu machende Änderung.
/// </summary>
internal interface ISoundEditor
{
    /// <summary>Bearbeiteter Klang.</summary>
    object EditedSound { get; }

    /// <summary>Grundklang („Doppelklick setzt zurück“).</summary>
    object ReferenceEditedSound { get; }

    /// <summary>Experten-Stufe.</summary>
    bool IsExpert { get; }

    /// <summary>Text zu einem Schlüssel.</summary>
    string Text(string key);

    /// <summary>Ändert den Klang (ein Rückgängig-Schritt).</summary>
    void ChangeSound(string mergeKey, Action<object> apply);

    /// <summary>
    /// Bedienelemente und Kästen, die gerade nicht wirken, bleiben gesperrt stehen statt zu verschwinden (Etappe
    /// „Kompakte Oberfläche“; zuerst AF Poly). Sonst blenden sie sich aus wie bisher.
    /// </summary>
    bool KeepsInactiveControls => false;

    /// <summary>Modulation der Regler (Ring, Ziehen und Ablegen, „Bewegt von“); null, wenn das Instrument sie nicht anbietet.</summary>
    ISoundModulationHost? ModulationHost => null;

    /// <summary>
    /// Der Klang, wie das Instrument ihn gerade spielt (mit Schnellreglern, Automation und Morph), passend zu
    /// <see cref="EditedSound"/>; null, solange keine Bewegung gezeigt werden soll (etwa kurz nach einer Änderung).
    /// </summary>
    object? LiveSound => null;

    /// <summary>
    /// Derselbe Klang mit den gespeicherten Schnellreglern, aber ohne Automation: Weicht <see cref="LiveSound"/> davon ab,
    /// bewegt Automation den Regler gerade.
    /// </summary>
    object? StaticSound => null;
}

/// <summary>Eine Bedingung, unter der ein Bedienelement oder Kasten wirkt, mit Grund und Ein-Klick-Lösung.</summary>
/// <param name="IsMet">Erfüllt beim bearbeiteten Klang.</param>
/// <param name="ReasonKey">Text: warum es gerade nicht wirkt.</param>
/// <param name="FixKey">Text der Lösung („Puls auf 50 %“); null ohne Lösung.</param>
/// <param name="Fix">Lösung: ändert den Klang so, dass die Bedingung erfüllt ist.</param>
internal sealed record SoundRequirement(Func<object, bool> IsMet, string ReasonKey, string? FixKey, Action<object>? Fix);

/// <summary>Bedingungen bequem anhängen: <c>Knob(…).Requires(sound => …, "Grund", "Lösung", sound => …)</c>.</summary>
internal static class SoundRequirementExtensions
{
    /// <summary>Hängt eine Bedingung an ein Bedienelement (die erste nicht erfüllte nennt Grund und Lösung).</summary>
    internal static TControl Requires<TControl>(this TControl control, Func<object, bool> isMet, string reasonKey, string? fixKey = null, Action<object>? fix = null)
        where TControl : MonoControlViewModel
    {
        control.AddRequirement(new SoundRequirement(isMet, reasonKey, fixKey, fix));
        return control;
    }

    /// <summary>Das Bedienelement steht nur im Kasten, solange es zum Klang gehört (siehe <see cref="MonoControlViewModel.BelongsTo"/>).</summary>
    internal static TControl OnlyFor<TControl>(this TControl control, Func<object, bool> belongs)
        where TControl : MonoControlViewModel
    {
        control.BelongsTo = belongs;
        return control;
    }

    /// <summary>Die Beschriftung folgt dem Klang (siehe <see cref="MonoControlViewModel.LabelKeyOf"/>).</summary>
    internal static TControl LabeledBy<TControl>(this TControl control, Func<object, string> labelKeyOf)
        where TControl : MonoControlViewModel
    {
        control.LabelKeyOf = labelKeyOf;
        return control;
    }

    /// <summary>Hängt eine Bedingung an einen Kasten (gilt für alle seine Bedienelemente).</summary>
    internal static MonoSectionViewModel Requires(this MonoSectionViewModel section, Func<object, bool> isMet, string reasonKey, string? fixKey = null, Action<object>? fix = null)
    {
        section.AddRequirement(new SoundRequirement(isMet, reasonKey, fixKey, fix));
        return section;
    }
}

/// <summary>
/// Gemeinsames aller Bedienelemente (AF Mono, AF Organ, AF Keys, AF Wave, AF Poly): Beschriftung, Stufe, Super-Tipp,
/// Bedingungen. Wirkt ein Element gerade nicht (Bedingung des Elements oder seines Kastens nicht erfüllt), ist es
/// gesperrt: Es nimmt keine Änderung an, nennt den Grund und bietet – wenn es eine gibt – eine Lösung mit einem Klick.
/// </summary>
public abstract class MonoControlViewModel : ObservableObject
{
    private readonly Func<object, bool>? _isApplicable;
    private readonly List<SoundRequirement> _requirements = [];
    private bool _isExplanationOpen;
    private RelayCommand? _fixCommand;

    private protected MonoControlViewModel(ISoundEditor editor, string labelKey, MonoControlLevel level, string? helpKey, Func<object, bool>? isApplicable)
    {
        Editor = editor;
        LabelKey = labelKey;
        Level = level;
        HelpKey = helpKey ?? "Help_" + labelKey;
        _isApplicable = isApplicable;
    }

    /// <summary>Beschriftung.</summary>
    public virtual string Label => Editor.Text(LabelKeyOf?.Invoke(Editor.EditedSound) ?? LabelKey);

    /// <summary>Ab welcher Stufe sichtbar.</summary>
    public MonoControlLevel Level { get; }

    /// <summary>Schlüssel des Super-Tipps.</summary>
    public string HelpKey { get; }

    /// <summary>Wirkt gerade (Bedingungen des Elements und seines Kastens erfüllt).</summary>
    public bool IsActive => (Section?.IsActive ?? true) && (Owner?.IsApplicable(Editor.EditedSound) ?? true) && IsApplicable(Editor.EditedSound);

    /// <summary>Gesperrt, weil es gerade nicht wirkt.</summary>
    public bool IsLocked => !IsActive;

    /// <summary>Warum es gerade nicht wirkt (leer, wenn es wirkt).</summary>
    public string InactiveReason => UnmetRequirement() is { } unmet ? Editor.Text(unmet.ReasonKey) : string.Empty;

    /// <summary>Zeile für den Super-Tipp: „Gerade ohne Wirkung: …“ (leer, wenn es wirkt).</summary>
    public string InactiveNote => IsActive ? string.Empty : string.Format(CultureInfo.CurrentCulture, Editor.Text("Mono_InactiveNote"), InactiveReason);

    /// <summary>Zugänglicher Name des gesperrten Elements („Pulsbreite, gesperrt“).</summary>
    public string LockedName => string.Format(CultureInfo.CurrentCulture, Editor.Text("Mono_LockedName"), Label);

    /// <summary>Es gibt eine Lösung mit einem Klick.</summary>
    public bool HasFix => UnmetRequirement() is { Fix: not null };

    /// <summary>Text der Lösung („Puls auf 50 %“).</summary>
    public string FixText => UnmetRequirement() is { FixKey: { } fixKey } ? Editor.Text(fixKey) : string.Empty;

    /// <summary>Wendet die Lösung an (ein Rückgängig-Schritt) und schließt die Erklärung.</summary>
    public IRelayCommand FixCommand => _fixCommand ??= new RelayCommand(ApplyFix, () => HasFix);

    /// <summary>Die Erklärung (Grund und Lösung) ist aufgeklappt – ein Klick auf das gesperrte Element öffnet sie.</summary>
    public bool IsExplanationOpen
    {
        get => _isExplanationOpen;
        set => SetProperty(ref _isExplanationOpen, value && IsLocked);
    }

    /// <summary>Schlüssel der Beschriftung.</summary>
    internal string LabelKey { get; }

    /// <summary>
    /// Beschriftung, die dem Klang folgt (FM-Synth: die Stärke des Operator-Modus heißt „Faltung“, „Frequenz“ …); null = die
    /// feste. Kennung, Rückgängig-Schlüssel und Super-Tipp bleiben die von <see cref="LabelKey"/>.
    /// </summary>
    internal Func<object, string>? LabelKeyOf { get; set; }

    /// <summary>Kasten, zu dem das Element gehört (seine Bedingungen gelten mit).</summary>
    internal MonoSectionViewModel? Section { get; private set; }

    /// <summary>Platz, in dem das Element steht (seine Bedingungen gelten mit).</summary>
    internal MonoControlViewModel? Owner { get; set; }

    private protected ISoundEditor Editor { get; }

    /// <summary>Passt zum Klang (z. B. Hochpass nur beim MS-Filter) – ohne die Bedingungen des Kastens.</summary>
    internal bool IsApplicable(object sound) => (_isApplicable?.Invoke(sound) ?? true) && _requirements.TrueForAll(requirement => requirement.IsMet(sound));

    internal void AddRequirement(SoundRequirement requirement) => _requirements.Add(requirement);

    /// <summary>
    /// Gehört zum Klang (AF Keys: Deckel nur beim Flügel und Klavier, Bell nur beim E-Piano) – sonst steht es nicht im
    /// Kasten, auch nicht gesperrt: Ein Modul, das dem Modell folgt, zeigt dessen Regler statt fremder gesperrter.
    /// </summary>
    internal Func<object, bool>? BelongsTo { get; set; }

    /// <summary>Gehört zum Klang (ohne <see cref="BelongsTo"/> immer).</summary>
    internal bool Belongs(object sound) => BelongsTo?.Invoke(sound) ?? true;

    /// <summary>Ordnet das Element einem Kasten zu.</summary>
    internal virtual void AttachTo(MonoSectionViewModel section) => Section = section;

    private protected static Func<object, bool>? Untyped<TSound>(Func<TSound, bool>? condition)
        => condition is null ? null : sound => condition((TSound)sound);

    /// <summary>Liest Wert und Texte neu.</summary>
    internal virtual void Refresh()
    {
        if (_isExplanationOpen && IsActive)
        {
            _isExplanationOpen = false;
        }

        OnPropertyChanged(string.Empty);
        _fixCommand?.NotifyCanExecuteChanged();
    }

    // Erst die Bedingungen des Kastens, dann die eigenen; eine Bedingung ohne Text nennt „passt gerade nicht“.
    private SoundRequirement? UnmetRequirement()
    {
        object sound = Editor.EditedSound;
        if (Section is { IsActive: false } section)
        {
            return section.UnmetRequirement();
        }

        return Owner?.OwnUnmetRequirement(sound) ?? OwnUnmetRequirement(sound);
    }

    private SoundRequirement? OwnUnmetRequirement(object sound)
    {
        if (_requirements.Find(requirement => !requirement.IsMet(sound)) is { } unmet)
        {
            return unmet;
        }

        return _isApplicable is not null && !_isApplicable(sound) ? new SoundRequirement(_ => true, "Mono_ReasonNotApplicable", null, null) : null;
    }

    private void ApplyFix()
    {
        if (UnmetRequirement() is { Fix: { } fix })
        {
            ISoundEditor editor = Section is { IsActive: false } section ? section.Editor : Editor;
            editor.ChangeSound("fix." + LabelKey, fix);
        }

        IsExplanationOpen = false;
        OnPropertyChanged(nameof(IsExplanationOpen));
    }
}

/// <summary>Drehregler; mit Modulationsziel nimmt er gezogene Quellen an und zeigt ihren Ring.</summary>
public sealed class MonoKnobViewModel : MonoControlViewModel, IModulationDropTarget
{
    private const double LiveTolerance = 0.004;
    private readonly string _mergeKey;
    private double _livePosition = double.NaN;
    private long _liveHoldUntil;
    private int _modulationDestination = -1;
    private readonly Func<object, double> _read;
    private readonly Action<object, double> _write;
    private readonly Func<double, string> _format;

    internal MonoKnobViewModel(
        MonoEditorViewModel editor,
        string labelKey,
        Func<MonoSynthParameters, double> read,
        Action<MonoSynthParameters, double> write,
        MonoKnobScale scale,
        Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard,
        string? helpKey = null,
        Func<MonoSynthParameters, bool>? isApplicable = null,
        string? mergeKey = null)
        : this((ISoundEditor)editor, labelKey, sound => read((MonoSynthParameters)sound), (sound, value) => write((MonoSynthParameters)sound, value), scale, format, level, helpKey, Untyped(isApplicable), mergeKey)
    {
    }

    internal MonoKnobViewModel(
        OrganEditorViewModel editor,
        string labelKey,
        Func<TonewheelOrganParameters, double> read,
        Action<TonewheelOrganParameters, double> write,
        MonoKnobScale scale,
        Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard,
        string? helpKey = null,
        Func<TonewheelOrganParameters, bool>? isApplicable = null,
        string? mergeKey = null)
        : this((ISoundEditor)editor, labelKey, sound => read((TonewheelOrganParameters)sound), (sound, value) => write((TonewheelOrganParameters)sound, value), scale, format, level, helpKey, Untyped(isApplicable), mergeKey)
    {
    }

    internal MonoKnobViewModel(
        KeysEditorViewModel editor,
        string labelKey,
        Func<KeysParameters, double> read,
        Action<KeysParameters, double> write,
        MonoKnobScale scale,
        Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard,
        string? helpKey = null,
        Func<KeysParameters, bool>? isApplicable = null,
        string? mergeKey = null)
        : this((ISoundEditor)editor, labelKey, sound => read((KeysParameters)sound), (sound, value) => write((KeysParameters)sound, value), scale, format, level, helpKey, Untyped(isApplicable), mergeKey)
    {
    }

    internal MonoKnobViewModel(
        ISoundEditor editor,
        string labelKey,
        Func<object, double> read,
        Action<object, double> write,
        MonoKnobScale scale,
        Func<double, string> format,
        MonoControlLevel level,
        string? helpKey,
        Func<object, bool>? isApplicable,
        string? mergeKey)
        : base(editor, labelKey, level, helpKey, isApplicable)
    {
        _mergeKey = mergeKey ?? labelKey;
        _read = read;
        _write = write;
        Scale = scale;
        _format = format;
    }

    /// <summary>Abbildung.</summary>
    public MonoKnobScale Scale { get; }

    /// <summary>Wert im Klang.</summary>
    public double Value => _read(Editor.EditedSound);

    /// <summary>Reglerstellung 0 … 1.</summary>
    public double Position
    {
        get => Scale.ToPosition(Value);
        set
        {
            double newValue = Scale.FromPosition(value);
            if (IsActive && Math.Abs(newValue - Value) > 1e-12)
            {
                Editor.ChangeSound(_mergeKey, sound => _write(sound, newValue));
            }
        }
    }

    /// <summary>Stellung des Grundklangs (Doppelklick setzt zurück).</summary>
    public double DefaultPosition => Scale.ToPosition(_read(Editor.ReferenceEditedSound));

    /// <summary>Bogen ab der Mitte.</summary>
    public bool IsBipolar => Scale.IsBipolar;

    /// <summary>Wert mit Einheit.</summary>
    public string ValueText => _format(Value);

    /// <summary>Angezeigter Wert: mit Einheit, gesperrt „—“.</summary>
    public string ShownValueText => IsActive ? ValueText : "—";

    /// <summary>Der Regler ist ein Ziel der Modulation.</summary>
    public bool IsModulatable => _modulationDestination >= 0 && Editor.ModulationHost is not null;

    /// <summary>Summe der Modulation (−1 … +1, Anteil des Reglerwegs) für den Ring.</summary>
    public double ModulationAmount => IsModulatable ? Editor.ModulationHost!.AmountTo(_modulationDestination) : 0.0;

    /// <summary>Wird moduliert.</summary>
    public bool HasModulation => IsModulatable && Editor.ModulationHost!.LinksTo([_modulationDestination]).Count > 0;

    /// <summary>Farbe des Rings: die der ersten Quelle (AF Wave: nach Quellengruppe), sonst die Modulationsfarbe.</summary>
    public string ModulationColorKey => IsModulatable ? Editor.ModulationHost!.ColorTo(_modulationDestination) : "Brush.Modulation";

    /// <summary>Die gewählte Quelle der Modulationsleiste bewegt diesen Regler.</summary>
    public bool IsModulationHighlighted => IsModulatable && Editor.ModulationHost!.IsHighlighted(_modulationDestination);

    /// <summary>Quellen, die den Regler bewegen („LFO 1 +35 %“).</summary>
    public string ModulationText => IsModulatable
        ? string.Join(", ", Editor.ModulationHost!.LinksTo([_modulationDestination]).Select(link => link.SourceName + " " + link.AmountText))
        : string.Empty;

    /// <summary>
    /// Stellung, die gerade klingt (Automation und Modulation der zuletzt angeschlagenen Stimme), solange sie sich
    /// bewegt; sonst NaN. Die Ansicht zeigt sie als wandernden Punkt auf dem Ring.
    /// </summary>
    public double LivePosition => _livePosition;

    /// <summary>Automation oder Modulation bewegt den Regler gerade.</summary>
    public bool HasLiveMotion => !double.IsNaN(_livePosition);

    /// <summary>Ring zeigen: eine Modulation ist eingerichtet oder der Regler bewegt sich beim Spielen.</summary>
    public bool ShowsRing => HasModulation || HasLiveMotion;

    /// <summary>Hinweis im Super-Tipp („Bewegt von: LFO 1 +35 %“); leer ohne Modulation.</summary>
    public string ModulationNote => HasModulation ? string.Format(CultureInfo.CurrentCulture, Editor.Text("Mono_ModulationNote"), ModulationText) : string.Empty;

    /// <summary>Rechtsklick auf den Ring.</summary>
    public IReadOnlyList<MenuEntryViewModel> ModulationMenu => IsModulatable ? Editor.ModulationHost!.MenuFor(_modulationDestination) : [];

    /// <inheritdoc />
    public bool CanAcceptModulation => IsModulatable && IsActive;

    /// <inheritdoc />
    public ModulationDropPreview? PreviewModulation(object source)
        => CanAcceptModulation ? ModulationDrop.Preview(Editor, source, Label, dragged => Editor.ModulationHost!.PlanAssign(dragged, _modulationDestination)) : null;

    internal int ModulationDestination => _modulationDestination;

    /// <inheritdoc />
    public void AcceptModulation(object source)
    {
        if (CanAcceptModulation && source is IModulationDragSource dragged)
        {
            Editor.ModulationHost!.Assign(dragged, _modulationDestination);
        }
    }

    /// <summary>Macht den Regler zum Ziel der Modulation (Zahl des Instruments, z. B. <c>PolyModDestination.Cutoff</c>).</summary>
    /// <summary>
    /// Liest, was gerade klingt (aus der Ansicht, etwa 30-mal je Sekunde). Bewegt sich der Regler (Automation weicht vom
    /// gespeicherten Wert ab oder eine Modulation wirkt), zeigt er die klingende Stellung, und das noch kurz danach, damit
    /// der Punkt nicht flackert. True, wenn sich die Anzeige änderte.
    /// </summary>
    internal bool UpdateLive(long nowMilliseconds)
    {
        double target = double.NaN;
        if (Editor.LiveSound is { } live && Editor.StaticSound is { } stable && IsActive)
        {
            double livePosition = Scale.ToPosition(_read(live));
            double stablePosition = Scale.ToPosition(_read(stable));
            double modulation = IsModulatable ? Editor.ModulationHost!.LiveModulation(_modulationDestination) : double.NaN;
            double offset = double.IsFinite(modulation) ? modulation : 0.0;
            if (Math.Abs(livePosition - stablePosition) > LiveTolerance || Math.Abs(offset) > LiveTolerance)
            {
                _liveHoldUntil = nowMilliseconds + Devices.InstrumentMacroViewModel.LiveHoldMilliseconds;
            }

            if (nowMilliseconds < _liveHoldUntil)
            {
                target = Math.Clamp(livePosition + offset, 0.0, 1.0);
            }
        }
        else if (nowMilliseconds < _liveHoldUntil)
        {
            // Kurz nach einer Änderung gibt es keinen Vergleich: die letzte Bewegung bleibt stehen, bis sie abläuft.
            target = _livePosition;
        }

        bool wasMoving = HasLiveMotion;
        if (double.IsNaN(target) == double.IsNaN(_livePosition) && (double.IsNaN(target) || Math.Abs(target - _livePosition) < 0.002))
        {
            return false;
        }

        _livePosition = target;
        OnPropertyChanged(nameof(LivePosition));
        if (wasMoving != HasLiveMotion)
        {
            OnPropertyChanged(nameof(HasLiveMotion));
            OnPropertyChanged(nameof(ShowsRing));
        }

        return true;
    }

    internal MonoKnobViewModel ModulatedAs(int destination)
    {
        _modulationDestination = destination;
        return this;
    }
}

/// <summary>Auswahl über ein Menü (Wellenform, Filtercharakter …).</summary>
public sealed class MonoChoiceViewModel : MonoControlViewModel
{
    private readonly string _mergeKey;
    private readonly Func<object, int> _read;
    private readonly Action<object, int> _write;
    private readonly Func<int, string> _optionName;
    private readonly int _optionCount;
    private List<ChoiceOptionViewModel>? _options;

    internal MonoChoiceViewModel(
        MonoEditorViewModel editor,
        string labelKey,
        Func<MonoSynthParameters, int> read,
        Action<MonoSynthParameters, int> write,
        int optionCount,
        Func<int, string> optionName,
        MonoControlLevel level = MonoControlLevel.Standard,
        string? helpKey = null,
        Func<MonoSynthParameters, bool>? isApplicable = null,
        string? mergeKey = null)
        : this((ISoundEditor)editor, labelKey, sound => read((MonoSynthParameters)sound), (sound, value) => write((MonoSynthParameters)sound, value), optionCount, optionName, level, helpKey, Untyped(isApplicable), mergeKey)
    {
    }

    internal MonoChoiceViewModel(
        OrganEditorViewModel editor,
        string labelKey,
        Func<TonewheelOrganParameters, int> read,
        Action<TonewheelOrganParameters, int> write,
        int optionCount,
        Func<int, string> optionName,
        MonoControlLevel level = MonoControlLevel.Standard,
        string? helpKey = null,
        Func<TonewheelOrganParameters, bool>? isApplicable = null,
        string? mergeKey = null)
        : this((ISoundEditor)editor, labelKey, sound => read((TonewheelOrganParameters)sound), (sound, value) => write((TonewheelOrganParameters)sound, value), optionCount, optionName, level, helpKey, Untyped(isApplicable), mergeKey)
    {
    }

    internal MonoChoiceViewModel(
        KeysEditorViewModel editor,
        string labelKey,
        Func<KeysParameters, int> read,
        Action<KeysParameters, int> write,
        int optionCount,
        Func<int, string> optionName,
        MonoControlLevel level = MonoControlLevel.Standard,
        string? helpKey = null,
        Func<KeysParameters, bool>? isApplicable = null,
        string? mergeKey = null)
        : this((ISoundEditor)editor, labelKey, sound => read((KeysParameters)sound), (sound, value) => write((KeysParameters)sound, value), optionCount, optionName, level, helpKey, Untyped(isApplicable), mergeKey)
    {
    }

    internal MonoChoiceViewModel(
        ISoundEditor editor,
        string labelKey,
        Func<object, int> read,
        Action<object, int> write,
        int optionCount,
        Func<int, string> optionName,
        MonoControlLevel level,
        string? helpKey,
        Func<object, bool>? isApplicable,
        string? mergeKey)
        : base(editor, labelKey, level, helpKey, isApplicable)
    {
        _mergeKey = mergeKey ?? labelKey;
        _read = read;
        _write = write;
        _optionCount = optionCount;
        _optionName = optionName;
    }

    /// <summary>Gewählte Möglichkeit.</summary>
    public int Index => _read(Editor.EditedSound);

    /// <summary>Name der gewählten Möglichkeit.</summary>
    public string ValueText => _optionName(Index);

    /// <summary>Namen aller Möglichkeiten (für Drehschalter).</summary>
    public IReadOnlyList<string> OptionNames => [.. Enumerable.Range(0, _optionCount).Select(_optionName)];

    /// <summary>Alle Möglichkeiten.</summary>
    public IReadOnlyList<MenuEntryViewModel> Menu => [.. Enumerable.Range(0, _optionCount).Select(option =>
        MenuEntryViewModel.Item(_optionName(option), new RelayCommand(() => Select(option)), option == Index))];

    /// <summary>Die Möglichkeiten als Knöpfe einer Reihe (Segment, z. B. das Modell der Orgel); dieselbe Liste bleibt.</summary>
    public IReadOnlyList<ChoiceOptionViewModel> Options => _options ??= [.. Enumerable.Range(0, _optionCount).Select(option => new ChoiceOptionViewModel(this, option))];

    /// <summary>Name einer Möglichkeit.</summary>
    internal string OptionName(int option) => _optionName(option);

    internal override void Refresh()
    {
        base.Refresh();
        foreach (ChoiceOptionViewModel option in _options ?? [])
        {
            option.Refresh();
        }
    }

    /// <summary>Wählt eine Möglichkeit.</summary>
    public void Select(int option)
    {
        if (option != Index && IsActive)
        {
            Editor.ChangeSound(_mergeKey, sound => _write(sound, Math.Clamp(option, 0, _optionCount - 1)));
        }
    }
}

/// <summary>Eine Möglichkeit einer Auswahl als Knopf (gewählt, wählen).</summary>
public sealed class ChoiceOptionViewModel : ObservableObject
{
    private readonly MonoChoiceViewModel _owner;

    internal ChoiceOptionViewModel(MonoChoiceViewModel owner, int option)
    {
        _owner = owner;
        Option = option;
        SelectCommand = new RelayCommand(() => owner.Select(option));
    }

    /// <summary>Nummer der Möglichkeit.</summary>
    public int Option { get; }

    /// <summary>Name.</summary>
    public string Name => _owner.OptionName(Option);

    /// <summary>Gewählt.</summary>
    public bool IsSelected => _owner.Index == Option;

    /// <summary>Wählt diese Möglichkeit (ein Rückgängig-Schritt).</summary>
    public IRelayCommand SelectCommand { get; }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Schalter.</summary>
public sealed class MonoToggleViewModel : MonoControlViewModel
{
    private readonly string _mergeKey;
    private readonly Func<object, bool> _read;
    private readonly Action<object, bool> _write;

    internal MonoToggleViewModel(
        MonoEditorViewModel editor,
        string labelKey,
        Func<MonoSynthParameters, bool> read,
        Action<MonoSynthParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard,
        string? helpKey = null,
        Func<MonoSynthParameters, bool>? isApplicable = null,
        string? mergeKey = null)
        : this((ISoundEditor)editor, labelKey, sound => read((MonoSynthParameters)sound), (sound, value) => write((MonoSynthParameters)sound, value), level, helpKey, Untyped(isApplicable), mergeKey)
    {
    }

    internal MonoToggleViewModel(
        OrganEditorViewModel editor,
        string labelKey,
        Func<TonewheelOrganParameters, bool> read,
        Action<TonewheelOrganParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard,
        string? helpKey = null,
        Func<TonewheelOrganParameters, bool>? isApplicable = null,
        string? mergeKey = null)
        : this((ISoundEditor)editor, labelKey, sound => read((TonewheelOrganParameters)sound), (sound, value) => write((TonewheelOrganParameters)sound, value), level, helpKey, Untyped(isApplicable), mergeKey)
    {
    }

    internal MonoToggleViewModel(
        KeysEditorViewModel editor,
        string labelKey,
        Func<KeysParameters, bool> read,
        Action<KeysParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard,
        string? helpKey = null,
        Func<KeysParameters, bool>? isApplicable = null,
        string? mergeKey = null)
        : this((ISoundEditor)editor, labelKey, sound => read((KeysParameters)sound), (sound, value) => write((KeysParameters)sound, value), level, helpKey, Untyped(isApplicable), mergeKey)
    {
    }

    internal MonoToggleViewModel(
        ISoundEditor editor,
        string labelKey,
        Func<object, bool> read,
        Action<object, bool> write,
        MonoControlLevel level,
        string? helpKey,
        Func<object, bool>? isApplicable,
        string? mergeKey)
        : base(editor, labelKey, level, helpKey, isApplicable)
    {
        _mergeKey = mergeKey ?? labelKey;
        _read = read;
        _write = write;
    }

    /// <summary>An.</summary>
    public bool IsChecked
    {
        get => _read(Editor.EditedSound);
        set
        {
            if (value != IsChecked && IsActive)
            {
                Editor.ChangeSound(_mergeKey, sound => _write(sound, value));
            }
        }
    }
}

/// <summary>
/// Ein Kasten im Editor (Oszillator 1, Filter …) mit seinen Bedienelementen. Zeigt, was zur Stufe passt; was gerade
/// nicht wirkt, bleibt bei Editoren mit <see cref="ISoundEditor.KeepsInactiveControls"/> gesperrt stehen (sonst wird
/// es ausgeblendet). Die Liste wird nur ersetzt, wenn sich die Auswahl wirklich ändert (sonst würde ein gezogener
/// Regler neu erzeugt).
/// </summary>
public sealed class MonoSectionViewModel : ObservableObject
{
    private readonly ISoundEditor _editor;
    private readonly string _titleKey;
    private readonly IReadOnlyList<MonoControlViewModel> _controls;
    private readonly Func<object, bool>? _isApplicable;
    private readonly List<SoundRequirement> _requirements = [];
    private IReadOnlyList<MonoControlViewModel> _visibleControls = [];
    private bool _isVisible = true;
    private bool _isActive = true;
    private RelayCommand? _fixCommand;

    internal MonoSectionViewModel(MonoEditorViewModel editor, string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard, Func<MonoSynthParameters, bool>? isApplicable = null)
        : this((ISoundEditor)editor, titleKey, controls, level, isApplicable is null ? null : sound => isApplicable((MonoSynthParameters)sound))
    {
    }

    internal MonoSectionViewModel(OrganEditorViewModel editor, string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard, Func<TonewheelOrganParameters, bool>? isApplicable = null)
        : this((ISoundEditor)editor, titleKey, controls, level, isApplicable is null ? null : sound => isApplicable((TonewheelOrganParameters)sound))
    {
    }

    internal MonoSectionViewModel(KeysEditorViewModel editor, string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard, Func<KeysParameters, bool>? isApplicable = null)
        : this((ISoundEditor)editor, titleKey, controls, level, isApplicable is null ? null : sound => isApplicable((KeysParameters)sound))
    {
    }

    internal MonoSectionViewModel(ISoundEditor editor, string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level, Func<object, bool>? isApplicable)
    {
        _editor = editor;
        _titleKey = titleKey;
        _controls = controls;
        Level = level;
        _isApplicable = isApplicable;
        foreach (MonoControlViewModel control in controls)
        {
            control.AttachTo(this);
        }

        UpdateVisibility();
    }

    /// <summary>Überschrift.</summary>
    public string Title => _editor.Text(_titleKey);

    /// <summary>Super-Tipp des Kastens.</summary>
    public string HelpKey => "Help_" + _titleKey;

    /// <summary>Ab welcher Stufe sichtbar.</summary>
    public MonoControlLevel Level { get; }

    /// <summary>Alle Bedienelemente.</summary>
    public IReadOnlyList<MonoControlViewModel> AllControls => _controls;

    /// <summary>Feste Kennung für die freie Anordnung im Instrument-Fenster.</summary>
    public string LayoutKey => _titleKey;

    /// <summary>Sichtbare Bedienelemente.</summary>
    public IReadOnlyList<MonoControlViewModel> VisibleControls => _visibleControls;

    /// <summary>Der Kasten ist zu sehen.</summary>
    public bool IsVisible => _isVisible;

    /// <summary>Der Kasten wirkt gerade (sonst sind alle seine Bedienelemente gesperrt).</summary>
    public bool IsActive => _isActive;

    /// <summary>Gesperrt, weil der Kasten gerade nicht wirkt.</summary>
    public bool IsLocked => !_isActive;

    /// <summary>Warum der Kasten gerade nicht wirkt (leer, wenn er wirkt).</summary>
    public string InactiveReason => UnmetRequirement() is { } unmet ? _editor.Text(unmet.ReasonKey) : string.Empty;

    /// <summary>Es gibt eine Lösung mit einem Klick.</summary>
    public bool HasFix => UnmetRequirement() is { Fix: not null };

    /// <summary>Text der Lösung.</summary>
    public string FixText => UnmetRequirement() is { FixKey: { } fixKey } ? _editor.Text(fixKey) : string.Empty;

    /// <summary>Wendet die Lösung an (ein Rückgängig-Schritt).</summary>
    public IRelayCommand FixCommand => _fixCommand ??= new RelayCommand(ApplyFix, () => HasFix);

    internal ISoundEditor Editor => _editor;

    // ===== Als Gerät gezeigt (Seite „Effekte“): Schalter im Kopf, Bild, darunter die übrigen Regler =====

    private Func<object, Devices.DisplayScene>? _sceneSource;

    /// <summary>Gibt dem Kasten ein Bild wie die Karten der Effekt-Kette (aus dem bearbeiteten Klang gezeichnet).</summary>
    internal MonoSectionViewModel WithDisplay(Func<object, Devices.DisplayScene> source)
    {
        _sceneSource = source;
        return this;
    }

    /// <summary>True, wenn der Kasten ein Bild hat.</summary>
    public bool HasDisplay => _sceneSource is not null;

    /// <summary>Bild des Effekts: was die Einstellungen bewirken (folgt den Reglern).</summary>
    public Devices.DisplayScene DisplayScene => _sceneSource?.Invoke(_editor.EditedSound) ?? Devices.DisplayScene.Empty;

    /// <summary>Der Ein/Aus-Schalter des Effekts („An“) – er steht im Kopf des Geräts; null, wenn der Kasten keinen hat.</summary>
    public MonoToggleViewModel? Power => _power ??= _controls.OfType<MonoToggleViewModel>().FirstOrDefault(control => control.LabelKey == PowerLabelKey);

    /// <summary>True, wenn der Effekt eingeschaltet ist (ohne Schalter: immer).</summary>
    public bool IsOn => Power?.IsChecked ?? true;

    /// <summary>Die sichtbaren Regler ohne den Ein/Aus-Schalter (der steht im Kopf).</summary>
    public IReadOnlyList<MonoControlViewModel> DeviceControls => [.. _visibleControls.Where(control => !ReferenceEquals(control, Power))];

    /// <summary>Beschriftung des Ein/Aus-Schalters eines Effekts.</summary>
    internal const string PowerLabelKey = "Wave_FxOn";

    private MonoToggleViewModel? _power;

    internal void AddRequirement(SoundRequirement requirement)
    {
        _requirements.Add(requirement);
        UpdateVisibility();
    }

    internal void Refresh()
    {
        UpdateVisibility();
        foreach (MonoControlViewModel control in _controls)
        {
            control.Refresh();
        }

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(InactiveReason));
        OnPropertyChanged(nameof(HasFix));
        OnPropertyChanged(nameof(FixText));
        if (_sceneSource is not null)
        {
            OnPropertyChanged(nameof(DisplayScene));
            OnPropertyChanged(nameof(IsOn));
        }

        _fixCommand?.NotifyCanExecuteChanged();
    }

    internal void UpdateVisibility()
    {
        bool isExpert = _editor.IsExpert;
        bool keepsInactive = _editor.KeepsInactiveControls;
        object sound = _editor.EditedSound;
        bool isActive = (_isApplicable?.Invoke(sound) ?? true) && _requirements.TrueForAll(requirement => requirement.IsMet(sound));
        if (isActive != _isActive)
        {
            _isActive = isActive;
            OnPropertyChanged(nameof(IsActive));
            OnPropertyChanged(nameof(IsLocked));
        }

        List<MonoControlViewModel> visible = [.. _controls.Where(control => (isExpert || control.Level == MonoControlLevel.Standard) && control.Belongs(sound)
            && (keepsInactive || control.IsApplicable(sound)))];
        if (!visible.SequenceEqual(_visibleControls))
        {
            _visibleControls = visible;
            OnPropertyChanged(nameof(VisibleControls));
            OnPropertyChanged(nameof(DeviceControls));
        }

        bool isVisible = (isExpert || Level == MonoControlLevel.Standard) && (keepsInactive || isActive) && visible.Count > 0;
        if (isVisible != _isVisible)
        {
            _isVisible = isVisible;
            OnPropertyChanged(nameof(IsVisible));
        }
    }

    internal SoundRequirement? UnmetRequirement()
    {
        object sound = _editor.EditedSound;
        if (_requirements.Find(requirement => !requirement.IsMet(sound)) is { } unmet)
        {
            return unmet;
        }

        return _isApplicable is not null && !_isApplicable(sound) ? new SoundRequirement(_ => true, "Mono_ReasonNotApplicable", null, null) : null;
    }

    private void ApplyFix()
    {
        if (UnmetRequirement() is { Fix: { } fix })
        {
            _editor.ChangeSound("fix." + _titleKey, fix);
        }
    }
}

/// <summary>
/// Ein Platz mit zwei Bedeutungen, die sich ausschließen (LFO-Rate oder Takt, Delay-Zeit oder Takt): Es ist immer
/// genau eines der beiden Elemente zu sehen, die Zahl der Bedienelemente bleibt gleich.
/// </summary>
public sealed class MonoSharedSlotViewModel : MonoControlViewModel
{
    private readonly Func<object, bool> _usesAlternative;

    internal MonoSharedSlotViewModel(ISoundEditor editor, MonoControlViewModel primary, MonoControlViewModel alternative, Func<object, bool> usesAlternative, MonoControlLevel level = MonoControlLevel.Standard)
        : base(editor, primary.LabelKey, level, primary.HelpKey, null)
    {
        Primary = primary;
        Alternative = alternative;
        _usesAlternative = usesAlternative;
        primary.Owner = this;
        alternative.Owner = this;
    }

    /// <summary>Erste Bedeutung (z. B. Rate in Hz).</summary>
    public MonoControlViewModel Primary { get; }

    /// <summary>Zweite Bedeutung (z. B. Takt bei Sync).</summary>
    public MonoControlViewModel Alternative { get; }

    /// <summary>Was der Platz gerade zeigt.</summary>
    public MonoControlViewModel Current => _usesAlternative(Editor.EditedSound) ? Alternative : Primary;

    /// <summary>Beschriftung der gezeigten Bedeutung.</summary>
    public override string Label => Current.Label;

    internal override void AttachTo(MonoSectionViewModel section)
    {
        base.AttachTo(section);
        Primary.AttachTo(section);
        Alternative.AttachTo(section);
    }

    internal override void Refresh()
    {
        Primary.Refresh();
        Alternative.Refresh();
        base.Refresh();
    }
}
