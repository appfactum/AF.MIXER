using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Playback;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Bewegung beim Spielen (wie bei AF Poly): Regler, die Automation (über die Schnellregler der Karte), der Morph oder
/// die Modulation gerade bewegt, zeigen die klingende Stellung als wandernden Punkt auf ihrem Ring – in der Farbe der
/// Quelle. Verglichen wird, was das Instrument spielt, mit dem Klang samt gespeicherten Schnellreglern; dazu kommt die
/// Modulation der zuletzt angeschlagenen Stimme. Der Schritt-Modulator hebt den laufenden Schritt hervor.
/// </summary>
public sealed partial class WaveEditorViewModel
{
    // So lange nach einer Änderung von Klang oder Schnellreglern keine neue Bewegung erkennen: Die Engine übernimmt die
    // Änderung erst im nächsten Block, bis dahin wäre der Unterschied nur Verzögerung.
    private const long SettleMilliseconds = 250;

    private WaveParameters? _liveSound;
    private WaveParameters? _staticSound;
    private string? _staticData;
    private string? _staticPreset;
    private int _staticMacroHash;
    private long _settleUntil;
    private List<MonoKnobViewModel>? _liveKnobs;

    object? ISoundEditor.LiveSound => _liveSound;

    object? ISoundEditor.StaticSound => _liveSound is null ? null : _staticSound;

    /// <inheritdoc />
    double ISoundModulationHost.LiveModulation(int destination)
        => Synthesizer?.LiveModulation((WaveModDestination)destination) ?? double.NaN;

    // Alle Regler der Seiten (auch die beiden Hälften gemeinsamer Plätze).
    private List<MonoKnobViewModel> LiveKnobs => _liveKnobs ??= [.. SynthSections.Concat(ModulationSections).Concat(EffectSections)
        .SelectMany(section => section.AllControls).SelectMany(Flatten).OfType<MonoKnobViewModel>().Distinct()];

    /// <summary>Liest, was gerade klingt, und gibt es an alle Regler (Zeit in Millisekunden, für Tests vorgebbar).</summary>
    internal void RefreshLiveControls(long nowMilliseconds)
    {
        string data = Definition.InstrumentData;
        string preset = Definition.PresetIdentifier;
        int macroHash = 0;
        foreach ((string identifier, double value) in Definition.InstrumentMacros)
        {
            macroHash ^= HashCode.Combine(identifier, value);
        }

        if (_staticSound is null || !ReferenceEquals(data, _staticData) || preset != _staticPreset || macroHash != _staticMacroHash)
        {
            _staticData = data;
            _staticPreset = preset;
            _staticMacroHash = macroHash;
            _staticSound = InstrumentFactory.CreateParameters(Definition) as WaveParameters;
            _settleUntil = nowMilliseconds + SettleMilliseconds;
        }

        WavetableSynthesizer? synthesizer = Synthesizer;
        _liveSound = nowMilliseconds >= _settleUntil ? synthesizer?.Parameters : null;
        foreach (MonoKnobViewModel knob in LiveKnobs)
        {
            knob.UpdateLive(nowMilliseconds);
        }

        Modulation.Steps.UpdateLive(synthesizer?.LiveStep ?? -1);
    }
}
