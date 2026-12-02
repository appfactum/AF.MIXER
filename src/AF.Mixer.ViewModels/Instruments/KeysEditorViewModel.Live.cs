using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Engine.Playback;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Bewegung beim Spielen (wie bei AF Poly, AF Wave, AF Mono und AF Organ): Regler, die das Pad (Pad-Ziele, Morph) oder
/// die Automation der Karte gerade bewegt, zeigen die klingende Stellung als wandernden Punkt auf ihrem Ring – für die
/// Schicht im Kopf; im Bild des Flügels zeigt eine gestrichelte Linie, wo der Deckel gerade klingt. Verglichen wird,
/// was die AF Keys spielen, mit dem Klang samt den gespeicherten Reglern der Karte – ohne Pad.
/// </summary>
public sealed partial class KeysEditorViewModel
{
    // So lange nach einer Änderung von Klang oder Karte keine neue Bewegung erkennen: Die Engine übernimmt die Änderung
    // erst im nächsten Block, bis dahin wäre der Unterschied nur Verzögerung.
    private const long SettleMilliseconds = 250;

    private KeysParameters? _liveSound;
    private KeysParameters? _staticSound;
    private string? _staticData;
    private string? _staticPreset;
    private int _staticMacroHash;
    private long _settleUntil;
    private List<MonoKnobViewModel>? _liveKnobs;

    object? ISoundEditor.LiveSound => _liveSound;

    object? ISoundEditor.StaticSound => _liveSound is null ? null : _staticSound;

    /// <summary>Das spielende Instrument der Spur (null, solange die Engine es noch nicht übernommen hat).</summary>
    internal KeysInstrument? Instrument => _track.Runtime.InstrumentNode.Instrument as KeysInstrument;

    // Alle Regler der Module und Reiter.
    private List<MonoKnobViewModel> LiveKnobs => _liveKnobs ??= [.. AllSections.SelectMany(section => section.AllControls)
        .SelectMany(control => control is MonoSharedSlotViewModel slot ? (IEnumerable<MonoControlViewModel>)[slot.Primary, slot.Alternative] : [control])
        .OfType<MonoKnobViewModel>().Distinct()];

    /// <summary>Aus der Ansicht, etwa 30-mal je Sekunde: zeigt, was gerade klingt.</summary>
    public void RefreshLive() => RefreshLiveControls(Environment.TickCount64);

    /// <summary>Liest, was gerade klingt, und gibt es an Regler und Bild (Zeit in Millisekunden, für Tests vorgebbar).</summary>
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
            _staticSound = InstrumentFactory.CreatePresetParameters(Definition) is KeysParameters stored
                ? InstrumentMacros.WithKeysMacros(stored, Definition.InstrumentMacros)
                : null;
            _settleUntil = nowMilliseconds + SettleMilliseconds;
        }

        _liveSound = nowMilliseconds >= _settleUntil ? Instrument?.Parameters : null;
        foreach (MonoKnobViewModel knob in LiveKnobs)
        {
            knob.UpdateLive(nowMilliseconds);
        }

        // Bild der Mechanik: der Deckel, wie er gerade klingt (Pad, Morph, Automation).
        if (_liveSound is { } live && Math.Abs(live.Layer(SelectedLayer).Lid - _resolvedSound.Layer(SelectedLayer).Lid) > 1e-6)
        {
            _resolvedSound = live;
            _mechanicsDisplay.Refresh();
            OnPropertyChanged(nameof(SoundingSound));
        }
    }
}
