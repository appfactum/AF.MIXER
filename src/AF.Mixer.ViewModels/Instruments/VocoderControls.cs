using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ziele der Modulation im Vocoder (Zahlen des Instruments).</summary>
/// <param name="Formant">Formant.</param>
/// <param name="Clarity">Klarheit.</param>
/// <param name="Unvoiced">S-Laute.</param>
/// <param name="Original">Original.</param>
internal readonly record struct VocoderDestinations(int Formant, int Clarity, int Unvoiced, int Original);

/// <summary>
/// Regler des Vocoders, gleich in AF Mono und AF Poly: das Modul im Signalweg (zehn Plätze im Detailfeld) und die
/// Kästen des Reiters „Stimme“ in der Modulationsleiste.
/// </summary>
internal sealed class VocoderControls
{
    private readonly ISoundEditor _editor;
    private readonly Func<object, VocoderSettings> _settingsOf;
    private readonly Func<CultureInfo> _culture;

    /// <summary>Erzeugt die Regler.</summary>
    /// <param name="editor">Bearbeiter des Klangs.</param>
    /// <param name="settingsOf">Liest die Einstellungen aus dem Klang.</param>
    /// <param name="culture">Aktuelle Sprache.</param>
    /// <param name="destinations">Ziele der Modulation.</param>
    /// <param name="hasPitchFollowing">Mit dem Kasten „Tonhöhe“ (AF Mono).</param>
    internal VocoderControls(ISoundEditor editor, Func<object, VocoderSettings> settingsOf, Func<CultureInfo> culture, VocoderDestinations destinations, bool hasPitchFollowing)
    {
        _editor = editor;
        _settingsOf = settingsOf;
        _culture = culture;
        MonoControlViewModel isOn = new MonoToggleViewModel(editor, "Vocoder_On", sound => settingsOf(sound).IsEnabled, (sound, value) => settingsOf(sound).IsEnabled = value,
            MonoControlLevel.Standard, null, null, "vocoder.on");
        MonoKnobViewModel formant = whenOn(knob("Vocoder_Formant", settings => settings.FormantSemitones, (settings, value) => settings.FormantSemitones = value,
            new MonoKnobScale(-12.0, 12.0, Step: 0.1), semitones).ModulatedAs(destinations.Formant));
        MonoKnobViewModel unvoiced = whenOn(knob("Vocoder_Unvoiced", settings => settings.Unvoiced, (settings, value) => settings.Unvoiced = value, new MonoKnobScale(0.0, 1.0), percent)
            .ModulatedAs(destinations.Unvoiced));
        MonoKnobViewModel clarity = whenOn(knob("Vocoder_Clarity", settings => settings.Clarity, (settings, value) => settings.Clarity = value, new MonoKnobScale(0.0, 1.0), percent)
            .ModulatedAs(destinations.Clarity));
        MonoKnobViewModel original = whenOn(knob("Vocoder_Original", settings => settings.Original, (settings, value) => settings.Original = value, new MonoKnobScale(0.0, 1.0), percent)
            .ModulatedAs(destinations.Original));
        Main = new MonoSectionViewModel(editor, "Vocoder_Section",
        [
            isOn,
            formant,
            unvoiced,
            clarity,
            original,
            whenOn(new MonoChoiceViewModel(editor, "Vocoder_Bands", sound => Math.Max(0, VocoderSettings.BandCounts.ToList().IndexOf(settingsOf(sound).BandCount)),
                (sound, value) => settingsOf(sound).BandCount = VocoderSettings.BandCounts[value], VocoderSettings.BandCounts.Count,
                index => VocoderSettings.BandCounts[index].ToString(CultureInfo.InvariantCulture), MonoControlLevel.Standard, null, null, "vocoder.bands")),
            whenOn(knob("Vocoder_Attack", settings => settings.AttackMilliseconds, (settings, value) => settings.AttackMilliseconds = value, new MonoKnobScale(0.5, 200.0, true), milliseconds)),
            whenOn(knob("Vocoder_Release", settings => settings.ReleaseMilliseconds, (settings, value) => settings.ReleaseMilliseconds = value, new MonoKnobScale(5.0, 2_000.0, true), milliseconds)),
            whenOn(knob("Vocoder_Width", settings => settings.Width, (settings, value) => settings.Width = value, new MonoKnobScale(0.0, 1.0), percent)),
            whenOn(new MonoToggleViewModel(editor, "Vocoder_Freeze", sound => settingsOf(sound).IsFrozen, (sound, value) => settingsOf(sound).IsFrozen = value,
                MonoControlLevel.Standard, null, null, "vocoder.freeze")),
        ], MonoControlLevel.Standard, null);
        BeginnerControls = [isOn, formant, unvoiced, clarity, original];

        List<MonoSectionViewModel> strip = [];
        if (hasPitchFollowing)
        {
            strip.Add(new MonoSectionViewModel(editor, "Vocoder_PitchSection",
            [
                whenOn(new MonoChoiceViewModel(editor, "Vocoder_PitchMode", sound => (int)settingsOf(sound).PitchMode, (sound, value) => settingsOf(sound).PitchMode = (VocoderPitchMode)value,
                    Enum.GetValues<VocoderPitchMode>().Length, index => editor.Text("Vocoder_PitchMode_" + (VocoderPitchMode)index), MonoControlLevel.Standard, null, null, "vocoder.pitchMode")),
                whenVoicePitch(knob("Vocoder_PitchSnap", settings => settings.PitchSnap, (settings, value) => settings.PitchSnap = value, new MonoKnobScale(0.0, 1.0), percent)),
                whenVoicePitch(knob("Vocoder_PitchOctave", settings => settings.PitchOctave, (settings, value) => settings.PitchOctave = (int)value, new MonoKnobScale(-3.0, 2.0, Step: 1.0),
                    value => value.ToString("+0;−0;0", _culture()))),
            ], MonoControlLevel.Standard, null));
        }

        strip.Add(new MonoSectionViewModel(editor, "Vocoder_VoiceSection",
        [
            knob("Vocoder_VoiceGain", settings => settings.VoiceGainDecibels, (settings, value) => settings.VoiceGainDecibels = value, new MonoKnobScale(-24.0, 24.0, Step: 0.1), decibels),
            whenOn(knob("Vocoder_Leveling", settings => settings.Leveling, (settings, value) => settings.Leveling = value, new MonoKnobScale(0.0, 1.0), percent)),
            whenOn(knob("Vocoder_Sensitivity", settings => settings.Sensitivity, (settings, value) => settings.Sensitivity = value, new MonoKnobScale(0.0, 1.0), percent, MonoControlLevel.Expert)),
        ], MonoControlLevel.Standard, null));
        strip.Add(new MonoSectionViewModel(editor, "Vocoder_FilterSection",
        [
            whenOn(new MonoChoiceViewModel(editor, "Vocoder_Character", sound => (int)settingsOf(sound).Character, (sound, value) => settingsOf(sound).Character = (VocoderCharacter)value,
                Enum.GetValues<VocoderCharacter>().Length, index => editor.Text("Vocoder_Character_" + (VocoderCharacter)index), MonoControlLevel.Standard, null, null, "vocoder.character")),
            whenOn(new MonoChoiceViewModel(editor, "Vocoder_Mapping", sound => (int)settingsOf(sound).Mapping, (sound, value) => settingsOf(sound).Mapping = (VocoderBandMapping)value,
                Enum.GetValues<VocoderBandMapping>().Length, index => editor.Text("Vocoder_Mapping_" + (VocoderBandMapping)index), MonoControlLevel.Standard, null, null, "vocoder.mapping")),
        ], MonoControlLevel.Standard, null));
        strip.Add(new MonoSectionViewModel(editor, "Vocoder_ModulationSection",
        [
            knob("Vocoder_ModulationAttack", settings => settings.ModulationAttackMilliseconds, (settings, value) => settings.ModulationAttackMilliseconds = value,
                new MonoKnobScale(0.5, 1_000.0, true), milliseconds),
            knob("Vocoder_ModulationRelease", settings => settings.ModulationReleaseMilliseconds, (settings, value) => settings.ModulationReleaseMilliseconds = value,
                new MonoKnobScale(5.0, 5_000.0, true), milliseconds),
        ], MonoControlLevel.Standard, null));
        StripSections = strip;
    }

    /// <summary>Kasten des Moduls.</summary>
    internal MonoSectionViewModel Main { get; }

    /// <summary>Die Regler der Einsteiger-Ansicht: ein/aus, Tonlage, Zischen, Deutlich, Original.</summary>
    internal IReadOnlyList<MonoControlViewModel> BeginnerControls { get; }

    /// <summary>Kästen des Reiters „Stimme“.</summary>
    internal IReadOnlyList<MonoSectionViewModel> StripSections { get; }

    /// <summary>Bild des Moduls: die Pegel der Bänder, solange die Stimme klingt, sonst die Bandzahl als flache Reihe.</summary>
    internal static ModuleVisualData Visual(VoiceMeter? meter, VocoderSettings settings)
    {
        int count = settings.BandCount;
        double[] bars = new double[count];
        for (int band = 0; band < count; band++)
        {
            double live = settings.IsEnabled && meter is not null && meter.BandCount == count ? meter.Band(band) : 0.0;

            // Ruhebild: die Form eines Vokals mit zwei Formanten.
            double place = (double)band / count;
            double resting = 0.18 + (0.4 * Math.Exp(-Math.Pow((place - 0.28) / 0.1, 2.0))) + (0.28 * Math.Exp(-Math.Pow((place - 0.58) / 0.1, 2.0)));
            bars[band] = live > 0.0 ? live : resting;
        }

        return ModuleVisualData.BarsOf(bars);
    }

    private MonoKnobViewModel knob(string labelKey, Func<VocoderSettings, double> read, Action<VocoderSettings, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard)
        => new(_editor, labelKey, sound => read(_settingsOf(sound)), (sound, value) => write(_settingsOf(sound), value), scale, format, level, null, null, labelKey);

    private TControl whenOn<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => control.Requires(sound => _settingsOf(sound).IsEnabled, "Vocoder_ReasonOff", "Vocoder_FixOn", sound => _settingsOf(sound).IsEnabled = true);

    private MonoKnobViewModel whenVoicePitch(MonoKnobViewModel control)
        => whenOn(control).Requires(sound => _settingsOf(sound).PitchMode == VocoderPitchMode.Voice, "Vocoder_ReasonKeys", "Vocoder_FixVoicePitch",
            sound => _settingsOf(sound).PitchMode = VocoderPitchMode.Voice);

    private string percent(double value) => (value * 100.0).ToString("0", _culture()) + " %";

    private string semitones(double value) => value.ToString("+0.0;−0.0;0", _culture()) + " " + _editor.Text("Mono_UnitSemitones");

    private string decibels(double value) => value.ToString("+0.0;−0.0;0.0", _culture()) + " dB";

    private string milliseconds(double value) => value >= 1_000.0 ? (value / 1_000.0).ToString("0.00", _culture()) + " s" : value.ToString(value >= 10.0 ? "0" : "0.0", _culture()) + " ms";
}
