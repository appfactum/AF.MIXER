using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Engine.Playback;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Bewegung beim Spielen: Regler, die Automation (über die Schnellregler der Karte) oder die Modulation gerade bewegt,
/// zeigen die klingende Stellung als wandernden Punkt auf ihrem Ring. Verglichen wird, was das Instrument spielt, mit
/// dem Klang samt gespeicherten Schnellreglern; dazu kommt die Modulation der zuletzt angeschlagenen Stimme.
/// </summary>
public sealed partial class PolyEditorViewModel
{
    // So lange nach einer Änderung von Klang oder Schnellreglern keine neue Bewegung erkennen: Die Engine übernimmt die
    // Änderung erst im nächsten Block, bis dahin wäre der Unterschied nur Verzögerung.
    private const long SettleMilliseconds = 250;

    private PolyParameters? _liveWhole;
    private PolyParameters? _staticWhole;
    private string? _staticData;
    private string? _staticPreset;
    private int _staticMacroHash;
    private long _settleUntil;
    private List<MonoKnobViewModel>? _liveKnobs;

    object? ISoundEditor.LiveSound => _liveWhole is null ? null : _isLayerB ? _liveWhole.LayerB : _liveWhole;

    object? ISoundEditor.StaticSound => _liveWhole is null || _staticWhole is null ? null : _isLayerB ? _staticWhole.LayerB : _staticWhole;

    double ISoundModulationHost.LiveModulation(int destination)
        => Synthesizer?.LiveModulation((PolyModDestination)destination, _isLayerB) ?? double.NaN;

    // Alle Regler der Seiten (auch die beiden Hälften gemeinsamer Plätze).
    private List<MonoKnobViewModel> LiveKnobs => _liveKnobs ??= [.. SynthSections.Concat(ModulationSections).Concat(EffectSections).Concat(SoundSections)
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

        if (_staticWhole is null || !ReferenceEquals(data, _staticData) || preset != _staticPreset || macroHash != _staticMacroHash)
        {
            _staticData = data;
            _staticPreset = preset;
            _staticMacroHash = macroHash;
            _staticWhole = InstrumentFactory.CreateParameters(Definition) as PolyParameters;
            _settleUntil = nowMilliseconds + SettleMilliseconds;
        }

        _liveWhole = nowMilliseconds >= _settleUntil ? Synthesizer?.Parameters : null;
        foreach (MonoKnobViewModel knob in LiveKnobs)
        {
            knob.UpdateLive(nowMilliseconds);
        }
    }
}
