using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Sampler;

/// <summary>Wie der AF Sampler arbeitet.</summary>
public enum SamplerMode
{
    /// <summary>Samples auf Tasten (einzelne Zonen, Anschlagsschichten, SF2/SFZ).</summary>
    Zones,

    /// <summary>Ein Song oder Loop in Stücken (Chops) auf Pads und Tasten, wie in Serato Sample.</summary>
    Chops,
}

/// <summary>Wie die Tonhöhe einer Zone oder eines Chops auf andere Tasten reagiert.</summary>
public enum SamplerPitchMode
{
    /// <summary>Wie ein Bandgerät: höher klingt kürzer.</summary>
    Repitch,

    /// <summary>Jede Taste gleich lang (Tonhöhe ohne Tempoänderung).</summary>
    KeepTempo,

    /// <summary>Wie <see cref="KeepTempo"/>, die Länge folgt zusätzlich dem Projekttempo.</summary>
    ProjectTempo,
}

/// <summary>Die vier Stems eines Songs (Reihenfolge = Bit in <see cref="SamplerChopSettings.StemMask"/>).</summary>
public enum SamplerStem
{
    /// <summary>Gesang.</summary>
    Vocals,

    /// <summary>Melodie und Harmonie (alles außer Gesang, Bass und Drums).</summary>
    Melody,

    /// <summary>Bass.</summary>
    Bass,

    /// <summary>Drums.</summary>
    Drums,
}

/// <summary>Eine eigene Zone: ein Sample (oder Ausschnitt) auf einem Tasten- und Anschlagsbereich.</summary>
public sealed class SamplerZoneSettings
{
    /// <summary>Name (Standard: Dateiname).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Datei (WAV, AIFF, FLAC, MP3 …).</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Erstes Sample.</summary>
    public long Start { get; set; }

    /// <summary>Ende (exklusiv); 0 = Dateiende.</summary>
    public long End { get; set; }

    /// <summary>Schleife.</summary>
    public SampleLoopMode LoopMode { get; set; } = SampleLoopMode.NoLoop;

    /// <summary>Schleifenanfang.</summary>
    public long LoopStart { get; set; }

    /// <summary>Schleifenende (exklusiv); 0 = Ende.</summary>
    public long LoopEnd { get; set; }

    /// <summary>Überblendung am Schleifenende in Millisekunden.</summary>
    public double LoopCrossfadeMilliseconds { get; set; }

    /// <summary>Tiefste Taste.</summary>
    public int LowKey { get; set; }

    /// <summary>Höchste Taste.</summary>
    public int HighKey { get; set; } = 127;

    /// <summary>Grundton: auf dieser Taste klingt das Sample unverändert.</summary>
    public int RootKey { get; set; } = 60;

    /// <summary>Feinstimmung in Cent.</summary>
    public double TuneCents { get; set; }

    /// <summary>Kleinster Anschlag.</summary>
    public int LowVelocity { get; set; } = 1;

    /// <summary>Größter Anschlag.</summary>
    public int HighVelocity { get; set; } = 127;

    /// <summary>Pegel in dB.</summary>
    public double VolumeDecibels { get; set; }

    /// <summary>Panorama −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Länge der Wechselfolge (1 = keine).</summary>
    public int SequenceLength { get; set; } = 1;

    /// <summary>Platz in der Wechselfolge.</summary>
    public int SequencePosition { get; set; } = 1;

    /// <summary>Gruppe zum Abwürgen (0 = keine).</summary>
    public int Group { get; set; }

    /// <summary>Verstummt, wenn eine Zone dieser Gruppe startet (0 = nie).</summary>
    public int OffByGroup { get; set; }

    /// <summary>Beim Anschlag oder beim Loslassen.</summary>
    public SampleTrigger Trigger { get; set; }

    /// <summary>Rückwärts.</summary>
    public bool IsReverse { get; set; }

    /// <summary>Spielweise der Tonhöhe.</summary>
    public SamplerPitchMode PitchMode { get; set; }

    /// <summary>Einblenden in Millisekunden.</summary>
    public double FadeInMilliseconds { get; set; }

    /// <summary>Ausblenden in Millisekunden.</summary>
    public double FadeOutMilliseconds { get; set; }

    /// <summary>Kopie.</summary>
    public SamplerZoneSettings Clone() => (SamplerZoneSettings)MemberwiseClone();

    internal void Normalize()
    {
        Name ??= string.Empty;
        FilePath ??= string.Empty;
        LowKey = Math.Clamp(LowKey, 0, 127);
        HighKey = Math.Clamp(HighKey, LowKey, 127);
        RootKey = Math.Clamp(RootKey, 0, 127);
        LowVelocity = Math.Clamp(LowVelocity, 1, 127);
        HighVelocity = Math.Clamp(HighVelocity, LowVelocity, 127);
        TuneCents = Math.Clamp(TuneCents, -1_200.0, 1_200.0);
        VolumeDecibels = Math.Clamp(VolumeDecibels, -60.0, 24.0);
        Pan = Math.Clamp(Pan, -1.0, 1.0);
        SequenceLength = Math.Clamp(SequenceLength, 1, 16);
        SequencePosition = Math.Clamp(SequencePosition, 1, SequenceLength);
        Group = Math.Max(0, Group);
        OffByGroup = Math.Max(0, OffByGroup);
        Start = Math.Max(0, Start);
        End = Math.Max(0, End);
        LoopStart = Math.Max(0, LoopStart);
        LoopEnd = Math.Max(0, LoopEnd);
        LoopCrossfadeMilliseconds = Math.Clamp(LoopCrossfadeMilliseconds, 0.0, 2_000.0);
        FadeInMilliseconds = Math.Clamp(FadeInMilliseconds, 0.0, 10_000.0);
        FadeOutMilliseconds = Math.Clamp(FadeOutMilliseconds, 0.0, 10_000.0);
    }
}

/// <summary>Der Song der Art Chops: Datei, erkanntes Tempo und erkannte Tonart, Stems.</summary>
public sealed class SamplerSongSettings
{
    /// <summary>Datei.</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Tempo in Schlägen pro Minute (erkannt oder korrigiert); 0 = unbekannt.</summary>
    public double TempoBeatsPerMinute { get; set; }

    /// <summary>Lage der ersten Eins in Sekunden.</summary>
    public double FirstBeatSeconds { get; set; }

    /// <summary>Grundton der Tonart 0 = C … 11 = H; −1 = unbekannt.</summary>
    public int KeyRootPitchClass { get; set; } = -1;

    /// <summary>Moll statt Dur.</summary>
    public bool IsMinor { get; set; }

    /// <summary>Folgt dem Projekttempo.</summary>
    public bool FollowsProjectTempo { get; set; } = true;

    /// <summary>Folgt der Projekttonart (kleinster Schritt).</summary>
    public bool FollowsProjectKey { get; set; } = true;

    /// <summary>
    /// Halbtöne in die Projekttonart (von der Oberfläche aus erkannter Tonart und Projekttonart berechnet); wirkt, solange
    /// <see cref="FollowsProjectKey"/> an ist.
    /// </summary>
    public int ProjectKeyShiftSemitones { get; set; }

    /// <summary>Ordner mit den Stem-Dateien (<see cref="SamplerStems.FileStem"/>); leer = noch nicht getrennt.</summary>
    public string StemsFolder { get; set; } = string.Empty;

    /// <summary>Für den ganzen Song eingeschaltete Stems (Bit je <see cref="SamplerStem"/>).</summary>
    public int StemMask { get; set; } = SamplerStems.AllStems;

    /// <summary>Kopie.</summary>
    public SamplerSongSettings Clone() => (SamplerSongSettings)MemberwiseClone();

    internal void Normalize()
    {
        FilePath ??= string.Empty;
        StemsFolder ??= string.Empty;
        TempoBeatsPerMinute = TempoBeatsPerMinute <= 0.0 || !double.IsFinite(TempoBeatsPerMinute) ? 0.0 : Math.Clamp(TempoBeatsPerMinute, 30.0, 300.0);
        FirstBeatSeconds = double.IsFinite(FirstBeatSeconds) ? Math.Max(0.0, FirstBeatSeconds) : 0.0;
        KeyRootPitchClass = KeyRootPitchClass is < 0 or > 11 ? -1 : KeyRootPitchClass;
        ProjectKeyShiftSemitones = Math.Clamp(ProjectKeyShiftSemitones, -6, 6);
        StemMask &= SamplerStems.AllStems;
    }
}

/// <summary>Ein Chop: ein Ausschnitt des Songs mit eigenen Werten (Pad und Taste ergeben sich aus der Nummer).</summary>
public sealed class SamplerChopSettings
{
    /// <summary>Anfang im Song (Samples).</summary>
    public long Start { get; set; }

    /// <summary>Ende im Song (Samples, exklusiv).</summary>
    public long End { get; set; }

    /// <summary>Tonart-Versatz in Halbtönen.</summary>
    public double TransposeSemitones { get; set; }

    /// <summary>Tempo-Faktor (1 = Song bzw. Projekt).</summary>
    public double TempoFactor { get; set; } = 1.0;

    /// <summary>Pegel in dB.</summary>
    public double VolumeDecibels { get; set; }

    /// <summary>Tiefpass-Eckfrequenz in Hz; 0 = offen.</summary>
    public double FilterCutoffHz { get; set; }

    /// <summary>Resonanz 0 … 1.</summary>
    public double FilterResonance { get; set; }

    /// <summary>Anstieg in Millisekunden.</summary>
    public double AttackMilliseconds { get; set; }

    /// <summary>Ausklang in Millisekunden.</summary>
    public double ReleaseMilliseconds { get; set; } = 120.0;

    /// <summary>Rückwärts.</summary>
    public bool IsReverse { get; set; }

    /// <summary>Anstoßen: spielt immer bis zum Ende; sonst (Halten) nur, solange die Taste gedrückt ist.</summary>
    public bool IsOneShot { get; set; }

    /// <summary>Eingeschaltete Stems dieses Chops (Bit je <see cref="SamplerStem"/>).</summary>
    public int StemMask { get; set; } = SamplerStems.AllStems;

    /// <summary>Leeres Pad (Platz in der Reihe ohne Klang, etwa nach Leeren oder Tauschen).</summary>
    public bool IsEmpty { get; set; }

    /// <summary>Kopie.</summary>
    public SamplerChopSettings Clone() => (SamplerChopSettings)MemberwiseClone();

    internal void Normalize()
    {
        Start = Math.Max(0, Start);
        End = Math.Max(Start + 1, End);
        TransposeSemitones = Math.Clamp(TransposeSemitones, -24.0, 24.0);
        TempoFactor = Math.Clamp(double.IsFinite(TempoFactor) ? TempoFactor : 1.0, 0.25, 4.0);
        VolumeDecibels = Math.Clamp(VolumeDecibels, -60.0, 12.0);
        FilterCutoffHz = FilterCutoffHz <= 0.0 ? 0.0 : Math.Clamp(FilterCutoffHz, 20.0, 20_000.0);
        FilterResonance = Math.Clamp(FilterResonance, 0.0, 1.0);
        AttackMilliseconds = Math.Clamp(AttackMilliseconds, 0.0, 10_000.0);
        ReleaseMilliseconds = Math.Clamp(ReleaseMilliseconds, 1.0, 10_000.0);
        StemMask &= SamplerStems.AllStems;
    }
}

/// <summary>Der ganze Klang des AF Sampler (gespeichert im Projekt).</summary>
public sealed class SamplerParameters
{
    /// <summary>Höchstzahl der Chops (zwei Bänke zu 16 Pads).</summary>
    public const int MaximumChops = 32;

    /// <summary>Standard-Taste des ersten Chops (C1).</summary>
    public const int DefaultChopBaseNote = 24;

    /// <summary>Art.</summary>
    public SamplerMode Mode { get; set; }

    /// <summary>Name des Klangs (leer: aus Datei oder Bibliothek).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Lautstärke 0 … 1.</summary>
    public double Volume { get; set; } = 0.8;

    /// <summary>Mono statt Poly (eine Note zur Zeit, wie Serato „Mono“).</summary>
    public bool IsMonophonic { get; set; }

    /// <summary>Gleiten zwischen Noten in Millisekunden (nur Mono).</summary>
    public double GlideMilliseconds { get; set; }

    /// <summary>SF2- oder SFZ-Bibliothek, solange keine eigenen Zonen angelegt sind.</summary>
    public string LibraryPath { get; set; } = string.Empty;

    /// <summary>Klang in der Bibliothek.</summary>
    public int LibraryPresetIndex { get; set; }

    /// <summary>Eigene Zonen (Art Zonen).</summary>
    public List<SamplerZoneSettings> Zones { get; set; } = [];

    /// <summary>Anstieg der eigenen Zonen in Millisekunden.</summary>
    public double AttackMilliseconds { get; set; } = 1.0;

    /// <summary>Abfall der eigenen Zonen in Millisekunden.</summary>
    public double DecayMilliseconds { get; set; } = 1.0;

    /// <summary>Haltepegel der eigenen Zonen 0 … 1.</summary>
    public double SustainLevel { get; set; } = 1.0;

    /// <summary>Ausklang der eigenen Zonen in Millisekunden.</summary>
    public double ReleaseMilliseconds { get; set; } = 150.0;

    /// <summary>Anteil des Anschlags am Pegel 0 … 1.</summary>
    public double VelocitySensitivity { get; set; } = 0.6;

    /// <summary>Song (Art Chops).</summary>
    public SamplerSongSettings Song { get; set; } = new();

    /// <summary>Chops in Pad-Reihenfolge (höchstens <see cref="MaximumChops"/>).</summary>
    public List<SamplerChopSettings> Chops { get; set; } = [];

    /// <summary>Taste des ersten Chops.</summary>
    public int ChopBaseNote { get; set; } = DefaultChopBaseNote;

    /// <summary>Seite Klang: Tonhöhe, Filter, Verstärker, Modulation, Effekte, X/Y-Pad.</summary>
    public SamplerToneSettings Tone { get; set; } = new();

    /// <summary>Chop im Tastatur-Modus (Index); −1 = aus.</summary>
    public int KeyboardModeChop { get; set; } = -1;

    /// <summary>Grundton des Tastatur-Modus.</summary>
    public int KeyboardModeRootNote { get; set; } = 60;

    /// <summary>Tiefste Taste des Tastatur-Modus.</summary>
    public int KeyboardModeLowNote { get; set; } = 60;

    /// <summary>Höchste Taste des Tastatur-Modus.</summary>
    public int KeyboardModeHighNote { get; set; } = 96;

    /// <summary>Spielweise der Chops im Tastatur-Modus.</summary>
    public SamplerPitchMode KeyboardModePitchMode { get; set; } = SamplerPitchMode.KeepTempo;

    /// <summary>Vorbereitete Zonen (außerhalb des Audio-Threads gebaut); nicht gespeichert.</summary>
    [JsonIgnore]
    internal SamplerPrepared? Prepared { get; set; }

    /// <summary>Klang aus einer SF2- oder SFZ-Bibliothek (oder einer WAV-Datei), wie ältere Sampler-Spuren.</summary>
    public static SamplerParameters FromLibrary(string libraryPath, int presetIndex) => new()
    {
        LibraryPath = libraryPath ?? string.Empty,
        LibraryPresetIndex = Math.Max(0, presetIndex),
    };

    /// <summary>Tiefe Kopie (ohne Vorbereitung).</summary>
    public SamplerParameters Clone()
    {
        SamplerParameters copy = (SamplerParameters)MemberwiseClone();
        copy.Zones = [.. Zones.Select(zone => zone.Clone())];
        copy.Chops = [.. Chops.Select(chop => chop.Clone())];
        copy.Song = Song.Clone();
        copy.Tone = Tone.Clone();
        copy.Prepared = null;
        return copy;
    }

    /// <summary>Begrenzt alle Werte; liefert sich selbst.</summary>
    public SamplerParameters Normalize()
    {
        Name ??= string.Empty;
        LibraryPath ??= string.Empty;
        Zones ??= [];
        Chops ??= [];
        Song ??= new SamplerSongSettings();
        Tone = (Tone ?? new SamplerToneSettings()).Normalize();
        Volume = Math.Clamp(double.IsFinite(Volume) ? Volume : 0.8, 0.0, 1.0);
        GlideMilliseconds = Math.Clamp(GlideMilliseconds, 0.0, 2_000.0);
        LibraryPresetIndex = Math.Max(0, LibraryPresetIndex);
        AttackMilliseconds = Math.Clamp(AttackMilliseconds, 0.0, 10_000.0);
        DecayMilliseconds = Math.Clamp(DecayMilliseconds, 1.0, 20_000.0);
        SustainLevel = Math.Clamp(SustainLevel, 0.0, 1.0);
        ReleaseMilliseconds = Math.Clamp(ReleaseMilliseconds, 1.0, 20_000.0);
        VelocitySensitivity = Math.Clamp(VelocitySensitivity, 0.0, 1.0);
        ChopBaseNote = Math.Clamp(ChopBaseNote, 0, 127 - MaximumChops + 1);
        KeyboardModeRootNote = Math.Clamp(KeyboardModeRootNote, 0, 127);
        KeyboardModeLowNote = Math.Clamp(KeyboardModeLowNote, 0, 127);
        KeyboardModeHighNote = Math.Clamp(KeyboardModeHighNote, KeyboardModeLowNote, 127);
        foreach (SamplerZoneSettings zone in Zones)
        {
            zone.Normalize();
        }

        if (Chops.Count > MaximumChops)
        {
            Chops.RemoveRange(MaximumChops, Chops.Count - MaximumChops);
        }

        foreach (SamplerChopSettings chop in Chops)
        {
            chop.Normalize();
        }

        KeyboardModeChop = KeyboardModeChop >= 0 && KeyboardModeChop < Chops.Count ? KeyboardModeChop : -1;
        Song.Normalize();
        return this;
    }
}

/// <summary>Fertig gebaute Zonen und ein Hinweis, was nicht geladen werden konnte.</summary>
/// <param name="Zones">Zonen für die Wiedergabe.</param>
/// <param name="Problem">Ladeproblem (Kennung wie „no-file“, „missing:3“ oder Text); null, wenn alles da ist.</param>
public sealed record SamplerPrepared(IReadOnlyList<SampleZone> Zones, string? Problem)
{
    /// <summary>Zeitdehner für Zonen mit gleicher Länge (vorab angelegt, damit der Audio-Thread nichts anlegen muss).</summary>
    public SamplerStretcherPool? Stretchers { get; init; }

    /// <summary>Einstellungen der Seite Klang, beim Morph überblendet.</summary>
    public SamplerToneSettings? Tone { get; init; }

    /// <summary>Die Seite Klang wirkt hörbar nichts.</summary>
    public bool IsToneNeutral { get; init; } = true;

    /// <summary>Vorbereitete Effekte.</summary>
    internal SamplerEffectChain? Effects { get; init; }
}

/// <summary>Namen und Bits der Stems.</summary>
public static class SamplerStems
{
    /// <summary>Alle vier Stems.</summary>
    public const int AllStems = 0b1111;

    /// <summary>Datei mit dem Fortschritt einer laufenden Trennung (fertige Samples).</summary>
    public const string ProgressFileName = "progress.json";

    /// <summary>Teildatei eines Stems während der Trennung (roh, 32 Bit, links/rechts verschränkt).</summary>
    public static string PartialPath(string folder, SamplerStem stem) => Path.Combine(folder, FileStem(stem) + ".part");

    /// <summary>Dateiname eines Stems ohne Endung (wie HTDemucs: vocals, other, bass, drums).</summary>
    public static string FileStem(SamplerStem stem) => stem switch
    {
        SamplerStem.Vocals => "vocals",
        SamplerStem.Melody => "other",
        SamplerStem.Bass => "bass",
        _ => "drums",
    };

    /// <summary>Bit eines Stems.</summary>
    public static int Bit(SamplerStem stem) => 1 << (int)stem;

    /// <summary>True, wenn der Stem in der Maske eingeschaltet ist.</summary>
    public static bool IsOn(int mask, SamplerStem stem) => (mask & Bit(stem)) != 0;
}
