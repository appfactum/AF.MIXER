using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Engine.Playback;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Bewegung beim Spielen (wie bei AF Poly, AF Wave und AF Mono): Regler, die das Pad (Pad-Ziele, Morph) oder die
/// Automation der Karte gerade bewegt, zeigen die klingende Stellung als wandernden Punkt auf ihrem Ring; die Zugriegel
/// zeigen ihren Schatten dort, wo sie gerade klingen. Verglichen wird, was die Orgel spielt, mit dem Klang samt den
/// gespeicherten Reglern der Karte – ohne Pad.
/// </summary>
public sealed partial class OrganEditorViewModel
{
    // So lange nach einer Änderung von Klang oder Karte keine neue Bewegung erkennen: Die Engine übernimmt die Änderung
    // erst im nächsten Block, bis dahin wäre der Unterschied nur Verzögerung.
    private const long SettleMilliseconds = 250;

    private TonewheelOrganParameters? _liveSound;
    private TonewheelOrganParameters? _staticSound;
    private string? _staticData;
    private string? _staticPreset;
    private int _staticMacroHash;
    private long _settleUntil;
    private List<MonoKnobViewModel>? _liveKnobs;

    object? ISoundEditor.LiveSound => _liveSound;

    object? ISoundEditor.StaticSound => _liveSound is null ? null : _staticSound;

    /// <summary>Die spielende Orgel der Spur (null, solange die Engine sie noch nicht übernommen hat).</summary>
    internal TonewheelOrgan? Organ => _track.Runtime.InstrumentNode.Instrument as TonewheelOrgan;

    // Alle Regler der Module (Vorstufe, Perkussion, Vibrato, Leslie, Combo-Orgel).
    private List<MonoKnobViewModel> LiveKnobs => _liveKnobs ??= [.. AllSections.SelectMany(section => section.AllControls).Concat(_comboControls)
        .OfType<MonoKnobViewModel>().Distinct()];

    /// <summary>Aus der Ansicht, etwa 30-mal je Sekunde: zeigt, was gerade klingt.</summary>
    public void RefreshLive() => RefreshLiveControls(Environment.TickCount64);

    /// <summary>Liest, was gerade klingt, und gibt es an Regler und Zugriegel (Zeit in Millisekunden, für Tests vorgebbar).</summary>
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
            _staticSound = InstrumentFactory.CreatePresetParameters(Definition) is TonewheelOrganParameters stored
                ? InstrumentMacros.WithOrganMacros(stored, Definition.InstrumentMacros)
                : null;
            _settleUntil = nowMilliseconds + SettleMilliseconds;
        }

        _liveSound = nowMilliseconds >= _settleUntil ? Organ?.Parameters : null;
        foreach (MonoKnobViewModel knob in LiveKnobs)
        {
            knob.UpdateLive(nowMilliseconds);
        }

        // Zugriegel: der Schatten folgt dem, was klingt (auch der Automation der Zugriegel auf der Karte).
        if (_liveSound is { } live && !SameDrawbars(live, _resolvedSound))
        {
            _resolvedSound = live;
            UpperManual.Refresh();
            LowerManual.Refresh();
            Pedal.Refresh();
            VoxManual.Refresh();
            OnPropertyChanged(nameof(SoundingSound));
        }
    }

    private static bool SameDrawbars(TonewheelOrganParameters first, TonewheelOrganParameters second)
        => first.ActiveUpperDrawbars.AsSpan().SequenceEqual(second.ActiveUpperDrawbars) && first.ActiveLowerDrawbars.AsSpan().SequenceEqual(second.ActiveLowerDrawbars)
           && first.PedalDrawbars.AsSpan().SequenceEqual(second.PedalDrawbars) && first.VoxDrawbars.AsSpan().SequenceEqual(second.VoxDrawbars);
}
