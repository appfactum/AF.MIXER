using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Engine.Playback;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Bewegung beim Spielen (wie bei AF Poly, AF Wave, AF Mono, AF Organ und AF Keys): Regler, die Automation (über die Regler
/// der Karte), das Pad oder der Morph gerade bewegen, zeigen die klingende Stellung als wandernden Punkt auf ihrem Ring.
/// Verglichen wird, was der FM-Synth spielt, mit dem Klang samt den gespeicherten Reglern der Karte.
/// </summary>
public sealed partial class FmEditorViewModel
{
    // So lange nach einer Änderung von Klang oder Karte keine neue Bewegung erkennen: Die Engine übernimmt die Änderung
    // erst im nächsten Block, bis dahin wäre der Unterschied nur Verzögerung.
    private const long SettleMilliseconds = 250;

    private FmPatch? _liveSound;
    private FmPatch? _staticSound;
    private string? _staticData;
    private string? _staticPreset;
    private int _staticMacroHash;
    private long _settleUntil;
    private List<MonoKnobViewModel>? _liveKnobs;

    object? ISoundEditor.LiveSound => _liveSound;

    object? ISoundEditor.StaticSound => _liveSound is null ? null : _staticSound;

    /// <summary>Der spielende FM-Synth der Spur (null, solange die Engine ihn noch nicht übernommen hat).</summary>
    internal FmSynthesizer? Synthesizer => _track.Runtime.InstrumentNode.Instrument as FmSynthesizer;

    // Alle Regler der Felder und Reiter (auch die beiden Hälften gemeinsamer Plätze).
    private List<MonoKnobViewModel> LiveKnobs => _liveKnobs ??= [.. AllSections.SelectMany(section => section.AllControls).SelectMany(Flatten)
        .OfType<MonoKnobViewModel>().Distinct()];

    /// <summary>Aus der Ansicht, etwa 30-mal je Sekunde: zeigt, was gerade klingt.</summary>
    public void RefreshLive() => RefreshLiveControls(Environment.TickCount64);

    /// <summary>Liest, was gerade klingt, und gibt es an die Regler (Zeit in Millisekunden, für Tests vorgebbar).</summary>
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
            _staticSound = InstrumentFactory.CreateParameters(Definition) as FmPatch;
            _settleUntil = nowMilliseconds + SettleMilliseconds;
        }

        _liveSound = nowMilliseconds >= _settleUntil && _soloOperator is null ? Synthesizer?.Patch : null;
        foreach (MonoKnobViewModel knob in LiveKnobs)
        {
            knob.UpdateLive(nowMilliseconds);
        }
    }
}
