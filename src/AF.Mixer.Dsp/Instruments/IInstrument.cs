namespace AF.Mixer.Dsp.Instruments;

/// <summary>
/// Gemeinsame Schnittstelle aller Klangerzeuger (eingebaute Instrumente und später VST3-Adapter).
/// Alle Methoden außer <see cref="Prepare"/> laufen im Echtzeit-Thread und dürfen nichts allokieren.
/// </summary>
public interface IInstrument
{
    /// <summary>Bereitet das Instrument auf Abtastrate und maximale Blockgröße vor (nicht im Echtzeit-Thread).</summary>
    void Prepare(double sampleRate, int maximumBlockSize);

    /// <summary>Verarbeitet ein Ereignis sofort, also am Anfang des nächsten Render-Abschnitts.</summary>
    void HandleEvent(in MidiEvent midiEvent);

    /// <summary>Schreibt (überschreibt) Stereo-Audio in die beiden Puffer.</summary>
    void Render(Span<float> leftChannel, Span<float> rightChannel);

    /// <summary>Beendet alle Töne und löscht innere Zustände.</summary>
    void Reset();
}

/// <summary>Instrument, das das Songtempo kennt (z. B. für LFOs im Takt). Wird zu Beginn jedes Blocks aufgerufen (Echtzeit-Thread).</summary>
public interface ITempoAwareInstrument
{
    /// <summary>Aktuelles Tempo in Schlägen pro Minute.</summary>
    void SetTempo(double beatsPerMinute);
}

/// <summary>
/// Instrument, das die Stelle im Lied kennt (Rhythmus im Takt, z. B. Gate und Pumpen von AF Saw). Die Engine ruft
/// <see cref="SetTransport"/> vor jedem Block auf.
/// </summary>
public interface ITransportAwareInstrument
{
    /// <summary>Stelle im Lied am Blockanfang in Schlägen und ob die Wiedergabe läuft.</summary>
    void SetTransport(double startBeat, bool isPlaying);
}

/// <summary>Instrument, das MPE versteht: Kanäle 2 bis 16 gehören dann je einer Note.</summary>
public interface IMpeInstrument
{
    /// <summary>MPE ist eingeschaltet.</summary>
    bool UsesMpe { get; }

    /// <summary>Bereich des Tonhöhenrads einer Note in Halbtönen.</summary>
    double MpePitchBendSemitones { get; }
}

/// <summary>Instrument, das die Tonart des Songs kennt (z. B. für Intervalle, die zur Tonleiter passen).</summary>
public interface ISongScaleInstrument
{
    /// <summary>Töne der Tonleiter als Bitmaske (Bit 0 = C; alle zwölf = keine Tonart). Beliebiger Thread.</summary>
    int SongScaleMask { get; set; }
}
