namespace AF.Mixer.Model;

/// <summary>Woher die Stimme für Vocoder, Tonhöhe und Modulation kommt.</summary>
public enum VoiceSourceKind
{
    /// <summary>Mitgelieferter Satz.</summary>
    BuiltIn,

    /// <summary>Andere Spur (z. B. Gesang).</summary>
    Track,

    /// <summary>Mikrofon oder anderer Live-Eingang.</summary>
    Microphone,

    /// <summary>Aufnahme oder getippter, von Windows gesprochener Satz.</summary>
    Sample,
}

/// <summary>Stimme einer Instrument-Spur (AF Mono, AF Poly, AF Rack) oder eines Vocoder-Effekts.</summary>
public sealed class VoiceSourceDefinition
{
    /// <summary>Art der Quelle.</summary>
    public VoiceSourceKind Kind { get; set; }

    /// <summary>Kennung des mitgelieferten Satzes.</summary>
    public string BuiltInIdentifier { get; set; } = "machine";

    /// <summary>Spur mit der Stimme.</summary>
    public Guid TrackIdentifier { get; set; }

    /// <summary>Vor dem Fader abgreifen: Die Stimmspur darf dann stumm sein.</summary>
    public bool IsPreFader { get; set; } = true;

    /// <summary>Live-Eingang.</summary>
    public RecordingSourceDefinition Input { get; set; } = new();

    /// <summary>Erster Kanal des Live-Eingangs.</summary>
    public int InputChannel { get; set; }

    /// <summary>Audiodatei der Aufnahme (absolut oder relativ zum Projektordner).</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Getippter Satz, aus dem die Aufnahme entstand; leer bei anderen Aufnahmen.</summary>
    public string Phrase { get; set; } = string.Empty;

    /// <summary>Windows-Stimme des getippten Satzes.</summary>
    public string PhraseVoice { get; set; } = string.Empty;

    /// <summary>Aufnahme bei jeder Taste neu beginnen, sonst nur bei der ersten nach einer Pause.</summary>
    public bool IsRetriggered { get; set; } = true;

    /// <summary>Aufnahme wiederholen, solange Tasten gehalten werden.</summary>
    public bool IsLooped { get; set; } = true;

    /// <summary>Aufnahme auf ganze Schläge des Songtempos bringen.</summary>
    public bool IsTempoFitted { get; set; } = true;

    /// <summary>Die Quelle liefert ein laufendes Signal (Spur oder Mikrofon) statt einer Aufnahme.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsLiveSignal => Kind is VoiceSourceKind.Track or VoiceSourceKind.Microphone;

    /// <summary>Unabhängige Kopie.</summary>
    public VoiceSourceDefinition Clone()
    {
        VoiceSourceDefinition copy = (VoiceSourceDefinition)MemberwiseClone();
        copy.Input = Input.Clone();
        return copy;
    }

    /// <summary>True, wenn alle Felder gleich sind.</summary>
    public bool IsSameAs(VoiceSourceDefinition other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Kind == other.Kind && BuiltInIdentifier == other.BuiltInIdentifier && TrackIdentifier == other.TrackIdentifier && IsPreFader == other.IsPreFader
            && Input.IsSameAs(other.Input) && InputChannel == other.InputChannel && FilePath == other.FilePath && Phrase == other.Phrase && PhraseVoice == other.PhraseVoice
            && IsRetriggered == other.IsRetriggered && IsLooped == other.IsLooped && IsTempoFitted == other.IsTempoFitted;
    }
}
