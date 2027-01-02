namespace AF.Mixer.Dsp.Instruments;

/// <summary>
/// Tonhöhe, Lautstärke und Panorama einzelner Noten (MIDI 2.0, MPE) für Instrumente mit eigener Stimmenverwaltung.
/// Gilt je Taste, bis ein neuer Wert oder <see cref="Reset"/> kommt. Audio-Thread, ohne Speicheranforderung.
/// </summary>
internal sealed class NoteExpressionTable
{
    private const int NoteCount = 128;
    private readonly double[] _pitches = new double[NoteCount];
    private readonly float[] _volumes = new float[NoteCount];
    private readonly float[] _pans = new float[NoteCount];

    /// <summary>Legt die Tabelle in Ruhelage an.</summary>
    public NoteExpressionTable() => Reset();

    /// <summary>Übernimmt ein Ereignis; true, wenn es den Ausdruck einer gültigen Note geändert hat.</summary>
    public bool Handle(in MidiEvent midiEvent)
    {
        int note = midiEvent.NoteNumber;
        if ((uint)note >= NoteCount)
        {
            return false;
        }

        switch (midiEvent.EventType)
        {
            case MidiEventType.NotePitch:
                _pitches[note] = Math.Clamp(midiEvent.Velocity, -MidiEvent.MaximumNotePitch, MidiEvent.MaximumNotePitch);
                return true;
            case MidiEventType.NoteVolume:
                _volumes[note] = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                return true;
            case MidiEventType.NotePan:
                _pans[note] = Math.Clamp(midiEvent.Velocity, -1f, 1f);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Alle Noten in Ruhelage.</summary>
    public void Reset()
    {
        Array.Clear(_pitches);
        Array.Fill(_volumes, 1f);
        Array.Clear(_pans);
    }

    /// <summary>Verstimmung einer Note in Halbtönen.</summary>
    public double Pitch(int note) => (uint)note < NoteCount ? _pitches[note] : 0.0;

    /// <summary>Verstimmung einer Note als Frequenzverhältnis (1 = unverändert).</summary>
    public double PitchRatio(int note) => Pitch(note) is var pitch && pitch == 0.0 ? 1.0 : Math.Pow(2.0, pitch / 12.0);

    /// <summary>Lautstärke einer Note 0 … 1.</summary>
    public float Volume(int note) => (uint)note < NoteCount ? _volumes[note] : 1f;

    /// <summary>Panorama einer Note −1 … +1.</summary>
    public float Pan(int note) => (uint)note < NoteCount ? _pans[note] : 0f;
}
