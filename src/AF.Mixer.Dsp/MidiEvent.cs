namespace AF.Mixer.Dsp;

/// <summary>Art eines Noten-Ereignisses.</summary>
public enum MidiEventType
{
    /// <summary>Taste gedrückt.</summary>
    NoteOn,

    /// <summary>Taste losgelassen.</summary>
    NoteOff,

    /// <summary>Alle Töne sofort beenden (z. B. bei Stopp).</summary>
    AllNotesOff,

    /// <summary>Haltepedal (CC 64): <see cref="MidiEvent.Velocity"/> ≥ 0,5 = gedrückt.</summary>
    SustainPedal,

    /// <summary>Modulationsrad (CC 1): <see cref="MidiEvent.Velocity"/> = Stellung 0 bis 1.</summary>
    ModulationWheel,

    /// <summary>Tonhöhenrad: <see cref="MidiEvent.Velocity"/> = Stellung −1 bis +1 (0 = Mitte).</summary>
    PitchBend,

    /// <summary>Kanal-Aftertouch (Druck auf die Tasten): <see cref="MidiEvent.Velocity"/> = 0 bis 1.</summary>
    ChannelPressure,

    /// <summary>Polyfoner Aftertouch einer Taste (<see cref="MidiEvent.NoteNumber"/>): <see cref="MidiEvent.Velocity"/> = 0 bis 1.</summary>
    PolyPressure,

    /// <summary>Blaswandler (CC 2): <see cref="MidiEvent.Velocity"/> = 0 bis 1.</summary>
    Breath,

    /// <summary>Gleiten / Klangfarbe (CC 74, bei MPE die dritte Dimension): <see cref="MidiEvent.Velocity"/> = 0 bis 1.</summary>
    Slide,

    /// <summary>Schwellpedal (CC 11): <see cref="MidiEvent.Velocity"/> = 0 bis 1.</summary>
    Expression,

    /// <summary>Sostenuto-Pedal (CC 66): <see cref="MidiEvent.Velocity"/> ≥ 0,5 = gedrückt.</summary>
    SostenutoPedal,

    /// <summary>Leise-Pedal / una corda (CC 67): <see cref="MidiEvent.Velocity"/> = 0 bis 1.</summary>
    SoftPedal,

    /// <summary>
    /// Parameter-Lock für den gleich folgenden Anschlag derselben Note (AF Pads): <see cref="MidiEvent.Channel"/> = Art
    /// (<see cref="ParameterLockKind"/>), <see cref="MidiEvent.Velocity"/> = Wert. Andere Instrumente ignorieren ihn.
    /// </summary>
    ParameterLock,

    /// <summary>Jeder andere Regler: <see cref="MidiEvent.NoteNumber"/> = Reglernummer, <see cref="MidiEvent.Velocity"/> = 0 bis 1.</summary>
    ControlChange,

    /// <summary>
    /// Tonhöhe einer einzelnen Note (MIDI 2.0): <see cref="MidiEvent.Velocity"/> = Verstimmung in Halbtönen. Gilt für die
    /// Taste, bis ein neuer Wert oder <see cref="AllNotesOff"/> kommt.
    /// </summary>
    NotePitch,

    /// <summary>Klangfarbe einer einzelnen Note (MIDI 2.0): 0 bis 1; negativ = wieder der Regler des Kanals.</summary>
    NoteTimbre,

    /// <summary>Lautstärke einer einzelnen Note (MIDI 2.0): 0 bis 1 (1 = unverändert).</summary>
    NoteVolume,

    /// <summary>Panorama einer einzelnen Note (MIDI 2.0): −1 bis +1.</summary>
    NotePan,
}

/// <summary>Arten von Parameter-Locks (<see cref="MidiEventType.ParameterLock"/>).</summary>
public static class ParameterLockKind
{
    /// <summary>Tonhöhe in Halbtönen.</summary>
    public const int Pitch = 0;

    /// <summary>Filter in Oktaven.</summary>
    public const int Filter = 1;

    /// <summary>Start als Anteil des Ausschnitts.</summary>
    public const int Start = 2;

    /// <summary>Länge als Anteil des Ausschnitts.</summary>
    public const int Length = 3;

    /// <summary>Spielweise (1 = Flam, 2 = Drag).</summary>
    public const int Articulation = 4;

    /// <summary>Anzahl der Arten.</summary>
    public const int Count = 5;
}

/// <summary>
/// Sample-genaues Noten-Ereignis innerhalb eines Verarbeitungsblocks.
/// </summary>
/// <param name="SampleOffset">Position im Block, ab der das Ereignis gilt.</param>
/// <param name="EventType">Art des Ereignisses.</param>
/// <param name="NoteNumber">MIDI-Notennummer 0 bis 127.</param>
/// <param name="Velocity">Anschlagstärke 0 bis 1; bei Reglern die Stellung 0 bis 1 (Tonhöhenrad −1 bis +1).</param>
/// <param name="Channel">MIDI-Kanal 0 bis 15 (0 = Kanal 1). Nur bei MPE von Bedeutung: dort hat jede Note ihren eigenen Kanal.</param>
/// <param name="Pan">Stereoposition der Note −1 … +1 (Drum-Editor); Instrumente ohne Unterstützung ignorieren sie.</param>
public readonly record struct MidiEvent(int SampleOffset, MidiEventType EventType, int NoteNumber, float Velocity, int Channel = 0, float Pan = 0f)
{
    /// <summary>Größte Verstimmung einer einzelnen Note in Halbtönen.</summary>
    public const float MaximumNotePitch = 127f;

    /// <summary>True für Regler, die zu einer einzelnen Taste gehören.</summary>
    public bool IsNoteExpression => EventType is MidiEventType.PolyPressure or MidiEventType.NotePitch or MidiEventType.NoteTimbre or MidiEventType.NoteVolume or MidiEventType.NotePan;

    /// <summary>Kleinster erlaubter Wert eines Reglers.</summary>
    public static float MinimumValue(MidiEventType eventType) => eventType switch
    {
        MidiEventType.NotePitch => -MaximumNotePitch,
        MidiEventType.PitchBend or MidiEventType.NoteTimbre or MidiEventType.NotePan => -1f,
        _ => 0f,
    };

    /// <summary>Größter erlaubter Wert eines Reglers.</summary>
    public static float MaximumValue(MidiEventType eventType) => eventType == MidiEventType.NotePitch ? MaximumNotePitch : 1f;
}
