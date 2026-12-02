using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Export;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Ein gespielter Ton eines Werks-Songs: Beginn und Länge in Schlägen, Note, Anschlag.</summary>
/// <param name="Beat">Beginn in Schlägen ab dem Anfang.</param>
/// <param name="Note">MIDI-Note.</param>
/// <param name="Length">Länge in Schlägen.</param>
/// <param name="Velocity">Anschlag 0 … 1.</param>
public readonly record struct SamplerFactoryNote(double Beat, int Note, double Length, double Velocity);

/// <summary>Eine Stimme eines Werks-Songs: Instrument, Preset, Noten und Pegel.</summary>
/// <param name="Source">Instrument.</param>
/// <param name="Preset">Preset des Instruments.</param>
/// <param name="Notes">Noten.</param>
/// <param name="Gain">Pegel im Mix.</param>
public sealed record SamplerFactoryPart(InstrumentKind Source, string Preset, IReadOnlyList<SamplerFactoryNote> Notes, double Gain = 1.0);

/// <summary>Werks-Song für die Art Chops: Schlagzeug-Loop von AF Pads und weitere Stimmen, Tempo, Tonart, Takte.</summary>
/// <param name="BeatsPerMinute">Tempo.</param>
/// <param name="KeyRoot">Grundton 0 … 11 (−1 = keine Tonart, z. B. nur Schlagzeug).</param>
/// <param name="IsMinor">Moll.</param>
/// <param name="Bars">Länge in Takten (4/4).</param>
/// <param name="DrumLoop">Name des Loops von AF Pads (leer = keiner).</param>
/// <param name="Parts">Weitere Stimmen.</param>
/// <param name="ChopBeats">Länge eines Chops in Schlägen.</param>
public sealed record SamplerFactorySong(double BeatsPerMinute, int KeyRoot, bool IsMinor, int Bars, string DrumLoop, IReadOnlyList<SamplerFactoryPart> Parts, double ChopBeats);

/// <summary>
/// Ein Werksklang des AF Sampler, gesampelt aus einem eigenen Instrument: Tonumfang, Abstand der Grundtöne,
/// Haltedauer und Ausklang je Ton, Anschlagsschichten, Schleife; oder ein Werks-Song für die Art Chops.
/// </summary>
/// <param name="Identifier">Kennung („sampler.grand“).</param>
/// <param name="Name">Name.</param>
/// <param name="Category">Kategorie.</param>
/// <param name="Source">Instrument, aus dem gesampelt wird.</param>
/// <param name="SourcePreset">Preset des Instruments.</param>
/// <param name="LowNote">Tiefster Grundton.</param>
/// <param name="HighNote">Höchster Grundton.</param>
/// <param name="Step">Abstand der Grundtöne in Halbtönen.</param>
/// <param name="HoldSeconds">Wie lange jeder Ton gehalten wird.</param>
/// <param name="TailSeconds">Ausklang nach dem Loslassen.</param>
/// <param name="Velocities">Anschläge der Schichten (aufsteigend).</param>
/// <param name="Loops">Schleife im gehaltenen Teil (Flächen, Orgel).</param>
/// <param name="Shape">Einstellungen des Klangs (Hüllkurve, Seite Klang).</param>
/// <param name="GainDecibels">Pegel der Samples (gleicht die Instrumente aneinander an).</param>
public sealed record SamplerFactorySound(
    string Identifier,
    LocalizedName Name,
    string Category,
    InstrumentKind Source,
    string SourcePreset,
    int LowNote,
    int HighNote,
    int Step,
    double HoldSeconds,
    double TailSeconds,
    IReadOnlyList<double> Velocities,
    bool Loops = false,
    Action<SamplerParameters>? Shape = null,
    double GainDecibels = 0.0)
{
    /// <summary>Werks-Song (Art Chops) statt gesampelter Töne.</summary>
    public SamplerFactorySong? Song { get; init; }

    /// <summary>Gesampelte Grundtöne.</summary>
    public IReadOnlyList<int> RootNotes
    {
        get
        {
            List<int> notes = [];
            for (int note = LowNote; note <= HighNote; note += Math.Max(1, Step))
            {
                notes.Add(note);
            }

            return notes;
        }
    }
}

/// <summary>
/// Werksklänge des AF Sampler: aus den eigenen Instrumenten gesampelt (AF Keys, AF Organ, AF Poly, AF Wave, AF Mono,
/// FM-Synth) und zwei Werks-Songs zum Zerlegen. Die Samples werden beim ersten Gebrauch gerechnet und im
/// Zwischenspeicher (Lokale Anwendungsdaten\AF.MIXER\Sampler) abgelegt; Projekte verweisen nur auf die Kennung
/// („afmixer-factory:…“), sodass sie auf jedem Rechner gleich klingen.
/// </summary>
public static class SamplerFactorySounds
{
    /// <summary>Abtastrate der Werks-Samples.</summary>
    public const int SampleRate = 44_100;

    /// <summary>Stand der Rechnung (ändert sich, wenn die Klänge anders gerechnet werden; alte Dateien gelten dann nicht mehr).</summary>
    public const int RenderVersion = 1;

    private const int BlockSize = 256;
    private const string SongPart = "song";
    private static readonly object s_renderLock = new();
    private static readonly Lazy<IReadOnlyList<SamplerFactorySound>> s_all = new(CreateAll);

    /// <summary>Ordner des Zwischenspeichers (Tests setzen einen eigenen; leer = nicht auf die Platte schreiben).</summary>
    public static string CacheFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AF.MIXER", "Sampler", "Factory");

    /// <summary>Alle Werksklänge.</summary>
    public static IReadOnlyList<SamplerFactorySound> All => s_all.Value;

    /// <summary>Werksklang zu einer Kennung; null, wenn es keiner ist.</summary>
    public static SamplerFactorySound? FindByIdentifier(string? identifier)
        => string.IsNullOrEmpty(identifier) ? null : All.FirstOrDefault(sound => sound.Identifier == identifier);

    /// <summary>Meldet den Rechner der Werks-Samples beim Sampler an (einmal, von der Engine).</summary>
    internal static void Register() => SamplerZoneBuilder.FactoryLoader = Load;

    /// <summary>Pfad eines Werks-Samples (Grundton, Schicht).</summary>
    public static string SamplePath(SamplerFactorySound sound, int note, int layer)
    {
        ArgumentNullException.ThrowIfNull(sound);
        return SamplerZoneBuilder.FactoryScheme + sound.Identifier + "/" + note.ToString(CultureInfo.InvariantCulture) + "/" + layer.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Pfad des Werks-Songs eines Klangs.</summary>
    public static string SongPath(SamplerFactorySound sound)
    {
        ArgumentNullException.ThrowIfNull(sound);
        return SamplerZoneBuilder.FactoryScheme + sound.Identifier + "/" + SongPart;
    }

    /// <summary>Klang zum Werksklang: Zonen mit den Werks-Samples bzw. Song mit Chops.</summary>
    public static SamplerParameters CreateParameters(SamplerFactorySound sound)
    {
        ArgumentNullException.ThrowIfNull(sound);
        SamplerParameters parameters = sound.Song is { } song ? CreateChops(sound, song) : CreateZones(sound);
        sound.Shape?.Invoke(parameters);
        return parameters.Normalize();
    }

    /// <summary>Rechnet ein Werks-Sample (bzw. liest es aus dem Zwischenspeicher); null, wenn der Pfad keins ist.</summary>
    public static SampleData? Load(string path)
    {
        if (!TryParse(path, out SamplerFactorySound? sound, out int note, out int layer) || sound is null)
        {
            return null;
        }

        string? cacheFile = CacheFile(path);
        if (cacheFile is not null && File.Exists(cacheFile))
        {
            try
            {
                SampleData cached = WaveFileReader.Read(cacheFile);
                return cached with { Name = SampleName(sound, note, layer) };
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or EndOfStreamException)
            {
                // Beschädigt: neu rechnen.
            }
        }

        (float[] left, float[] right) = sound.Song is { } song ? RenderSong(song) : RenderNote(sound, note, sound.Velocities[Math.Clamp(layer, 0, sound.Velocities.Count - 1)]);
        SampleData data = new(SampleName(sound, note, layer), left, SampleRate, right);
        if (cacheFile is not null)
        {
            WriteCache(cacheFile, left, right);
        }

        return data;
    }

    /// <summary>
    /// Legt einen Werks-Song als WAV-Datei ab (für die Stem-Trennung, die eine Datei braucht): im Projektordner unter
    /// „Samples“, sonst im Zwischenspeicher. Liefert den Pfad; null, wenn es kein Werks-Song ist oder nicht klappt.
    /// </summary>
    public static string? ExportSong(string factoryPath, string? projectFolder)
    {
        if (SoundOf(factoryPath) is not { Song: not null } sound || SamplerZoneBuilder.LoadFile(factoryPath) is not { } data)
        {
            return null;
        }

        string folder = !string.IsNullOrWhiteSpace(projectFolder) ? Path.Combine(projectFolder, "Samples")
            : !string.IsNullOrWhiteSpace(CacheFolder) ? Path.Combine(CacheFolder, "Songs")
            : Path.Combine(Path.GetTempPath(), "AF.MIXER", "Sampler");
        string target = Path.Combine(folder, sound.Name.English + ".wav");
        if (!File.Exists(target))
        {
            WriteCache(target, data.Samples, data.RightSamples ?? data.Samples);
        }

        return File.Exists(target) ? target : null;
    }

    /// <summary>Der Werksklang, aus dem ein Werks-Pfad stammt; null, wenn es keiner ist.</summary>
    public static SamplerFactorySound? SoundOf(string? path)
        => TryParse(path, out SamplerFactorySound? sound, out _, out _) ? sound : null;

    private static string SampleName(SamplerFactorySound sound, int note, int layer)
        => sound.Song is not null ? sound.Identifier
            : SamplerEditorNoteName(note) + (sound.Velocities.Count > 1 ? " v" + (layer + 1).ToString(CultureInfo.InvariantCulture) : string.Empty);

    private static string SamplerEditorNoteName(int note)
    {
        string[] names = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
        return names[((note % 12) + 12) % 12] + ((note / 12) - 1).ToString(CultureInfo.InvariantCulture);
    }

    private static bool TryParse(string? path, out SamplerFactorySound? sound, out int note, out int layer)
    {
        sound = null;
        note = 0;
        layer = 0;
        if (!SamplerZoneBuilder.IsFactoryPath(path))
        {
            return false;
        }

        string[] parts = path![SamplerZoneBuilder.FactoryScheme.Length..].Split('/');
        sound = FindByIdentifier(parts[0]);
        if (sound is null)
        {
            return false;
        }

        if (sound.Song is not null)
        {
            return parts.Length == 2 && parts[1] == SongPart;
        }

        return parts.Length == 3
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out note)
            && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out layer)
            && sound.RootNotes.Contains(note)
            && layer >= 0 && layer < sound.Velocities.Count;
    }

    private static string? CacheFile(string path)
    {
        if (string.IsNullOrWhiteSpace(CacheFolder))
        {
            return null;
        }

        string name = path[SamplerZoneBuilder.FactoryScheme.Length..].Replace('/', '_');
        return Path.Combine(CacheFolder, FormattableString.Invariant($"{name}-v{RenderVersion}.wav"));
    }

    private static void WriteCache(string filePath, float[] left, float[] right)
    {
        try
        {
            if (Path.GetDirectoryName(filePath) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }

            string partial = filePath + ".part";
            using (WaveFileWriter writer = new(partial, SampleRate, 2))
            {
                float[] interleaved = new float[left.Length * 2];
                for (int index = 0; index < left.Length; index++)
                {
                    interleaved[2 * index] = left[index];
                    interleaved[(2 * index) + 1] = right[index];
                }

                writer.WriteInterleavedSamples(interleaved);
            }

            File.Move(partial, filePath, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Ohne Zwischenspeicher wird beim nächsten Mal neu gerechnet.
        }
    }

    // Zonen: je Grundton und Schicht eine Zone, Tasten bis zur Mitte zum Nachbarn, Anschlag in gleichen Teilen.
    private static SamplerParameters CreateZones(SamplerFactorySound sound)
    {
        SamplerParameters parameters = new() { Mode = SamplerMode.Zones };
        IReadOnlyList<int> roots = sound.RootNotes;
        int layers = sound.Velocities.Count;
        long holdFrames = (long)(sound.HoldSeconds * SampleRate);
        for (int index = 0; index < roots.Count; index++)
        {
            int root = roots[index];
            int low = index == 0 ? 0 : roots[index - 1] + ((root - roots[index - 1]) / 2) + 1;
            int high = index == roots.Count - 1 ? 127 : root + ((roots[index + 1] - root) / 2);
            for (int layer = 0; layer < layers; layer++)
            {
                SamplerZoneSettings zone = new()
                {
                    Name = SamplerEditorNoteName(root) + (layers > 1 ? " v" + (layer + 1).ToString(CultureInfo.InvariantCulture) : string.Empty),
                    FilePath = SamplePath(sound, root, layer),
                    LowKey = low,
                    HighKey = high,
                    RootKey = root,
                    LowVelocity = layer == 0 ? 1 : (int)Math.Round(127.0 * layer / layers) + 1,
                    HighVelocity = layer == layers - 1 ? 127 : (int)Math.Round(127.0 * (layer + 1) / layers),
                };
                if (sound.Loops)
                {
                    zone.LoopMode = SampleLoopMode.Sustain;
                    zone.LoopStart = (long)(holdFrames * 0.4);
                    zone.LoopEnd = (long)(holdFrames * 0.95);
                    zone.LoopCrossfadeMilliseconds = 150.0;
                }

                parameters.Zones.Add(zone);
            }
        }

        parameters.VelocitySensitivity = layers > 1 ? 0.35 : 0.6;
        parameters.ReleaseMilliseconds = Math.Clamp(sound.TailSeconds * 600.0, 60.0, 2_000.0);
        return parameters;
    }

    // Chops: der Song in gleich langen Stücken ab C1, Tempo und Tonart bekannt (folgt dem Projekt).
    private static SamplerParameters CreateChops(SamplerFactorySound sound, SamplerFactorySong song)
    {
        SamplerParameters parameters = new() { Mode = SamplerMode.Chops };
        parameters.Song.FilePath = SongPath(sound);
        parameters.Song.TempoBeatsPerMinute = song.BeatsPerMinute;
        parameters.Song.FirstBeatSeconds = 0.0;
        parameters.Song.KeyRootPitchClass = song.KeyRoot;
        parameters.Song.IsMinor = song.IsMinor;
        double framesPerBeat = SampleRate * 60.0 / song.BeatsPerMinute;
        int count = (int)Math.Round(song.Bars * 4 / song.ChopBeats);
        for (int index = 0; index < Math.Min(count, 32); index++)
        {
            parameters.Chops.Add(new SamplerChopSettings
            {
                Start = (long)Math.Round(index * song.ChopBeats * framesPerBeat),
                End = (long)Math.Round((index + 1) * song.ChopBeats * framesPerBeat),
            });
        }

        return parameters;
    }

    // Ein Ton: halten, loslassen, ausklingen lassen; Stille am Ende abschneiden, kurz ausblenden.
    private static (float[] Left, float[] Right) RenderNote(SamplerFactorySound sound, int note, double velocity)
    {
        IInstrument instrument = CreateSource(sound.Source, sound.SourcePreset, 120.0);
        int hold = (int)(sound.HoldSeconds * SampleRate);
        int total = hold + (int)(sound.TailSeconds * SampleRate);
        float[] left = new float[total];
        float[] right = new float[total];
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, (float)velocity));
        RenderInto(instrument, left, right, 0, hold);
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, note, 0f));
        RenderInto(instrument, left, right, hold, total);
        // Pegel wie das Preset im eigenen Instrument (Abgleich der Werksklänge auf −20 LUFS), dazu der Feinabgleich des Samplers.
        double trim = InstrumentLevelCalibration.TrimDecibels(new TrackDefinition { InstrumentKind = sound.Source, PresetIdentifier = sound.SourcePreset });
        float gain = (float)Math.Pow(10.0, (trim + sound.GainDecibels) / 20.0);
        for (int index = 0; index < total; index++)
        {
            left[index] *= gain;
            right[index] *= gain;
        }

        int length = TrimmedLength(left, right, Math.Min(total, hold + (SampleRate / 20)));
        Array.Resize(ref left, length);
        Array.Resize(ref right, length);
        FadeOut(left, right, Math.Min(length, SampleRate / 100));
        return (left, right);
    }

    // Song: Loop von AF Pads (wiederholt) und die Stimmen, zusammengemischt; Spitze auf 0,8.
    private static (float[] Left, float[] Right) RenderSong(SamplerFactorySong song)
    {
        double framesPerBeat = SampleRate * 60.0 / song.BeatsPerMinute;
        int length = (int)Math.Round(song.Bars * 4 * framesPerBeat);
        float[] left = new float[length];
        float[] right = new float[length];
        if (PadsContent.Loops.FirstOrDefault(loop => loop.Name.StartsWith(song.DrumLoop, StringComparison.Ordinal)) is { } drumLoop
            && PadsContent.Render(drumLoop.Key) is { } drums)
        {
            double ratio = drums.SampleRate / (double)SampleRate * (drumLoop.BeatsPerMinute / song.BeatsPerMinute);
            int loopLength = drumLoop.LengthSamples(drums.SampleRate);
            for (int index = 0; index < length; index++)
            {
                double source = (index * ratio) % loopLength;
                int position = (int)source;
                double fraction = source - position;
                int next = (position + 1) % loopLength;
                float[] drumRight = drums.Right ?? drums.Left;
                left[index] += (float)((drums.Left[position] * (1.0 - fraction)) + (drums.Left[next] * fraction));
                right[index] += (float)((drumRight[position] * (1.0 - fraction)) + (drumRight[next] * fraction));
            }
        }

        foreach (SamplerFactoryPart part in song.Parts)
        {
            RenderPart(part, framesPerBeat, song.BeatsPerMinute, left, right);
        }

        float peak = 0f;
        for (int index = 0; index < length; index++)
        {
            peak = Math.Max(peak, Math.Max(Math.Abs(left[index]), Math.Abs(right[index])));
        }

        if (peak > 1e-6f)
        {
            float gain = 0.8f / peak;
            for (int index = 0; index < length; index++)
            {
                left[index] *= gain;
                right[index] *= gain;
            }
        }

        return (left, right);
    }

    private static void RenderPart(SamplerFactoryPart part, double framesPerBeat, double beatsPerMinute, float[] mixLeft, float[] mixRight)
    {
        IInstrument instrument = CreateSource(part.Source, part.Preset, beatsPerMinute);
        int length = mixLeft.Length;
        float[] left = new float[length];
        float[] right = new float[length];
        List<(int Frame, MidiEvent Event)> events = [];
        foreach (SamplerFactoryNote note in part.Notes)
        {
            int on = (int)Math.Round(note.Beat * framesPerBeat);
            int off = (int)Math.Round((note.Beat + note.Length) * framesPerBeat);
            events.Add((on, new MidiEvent(0, MidiEventType.NoteOn, note.Note, (float)note.Velocity)));
            events.Add((Math.Min(off, length - 1), new MidiEvent(0, MidiEventType.NoteOff, note.Note, 0f)));
        }

        int position = 0;
        foreach ((int frame, MidiEvent midiEvent) in events.OrderBy(entry => entry.Frame).ThenBy(entry => entry.Event.EventType == MidiEventType.NoteOn ? 1 : 0))
        {
            if (frame > position)
            {
                RenderInto(instrument, left, right, position, Math.Min(frame, length));
                position = Math.Min(frame, length);
            }

            instrument.HandleEvent(midiEvent);
        }

        RenderInto(instrument, left, right, position, length);
        for (int index = 0; index < length; index++)
        {
            mixLeft[index] += (float)(left[index] * part.Gain);
            mixRight[index] += (float)(right[index] * part.Gain);
        }
    }

    private static IInstrument CreateSource(InstrumentKind kind, string preset, double beatsPerMinute)
    {
        IInstrument instrument;
        lock (s_renderLock)
        {
            using (RenderScope.BeginOffline())
            {
                instrument = InstrumentFactory.Create(new TrackDefinition { InstrumentKind = kind, PresetIdentifier = preset }).Instrument;
            }
        }

        instrument.Prepare(SampleRate, BlockSize);
        if (instrument is ITempoAwareInstrument tempoAware)
        {
            tempoAware.SetTempo(beatsPerMinute);
        }

        return instrument;
    }

    private static void RenderInto(IInstrument instrument, float[] left, float[] right, int from, int to)
    {
        for (int position = from; position < to; position += BlockSize)
        {
            int count = Math.Min(BlockSize, to - position);
            instrument.Render(left.AsSpan(position, count), right.AsSpan(position, count));
        }
    }

    private static int TrimmedLength(float[] left, float[] right, int minimum)
    {
        const float Silence = 1e-4f;
        int length = left.Length;
        while (length > minimum && Math.Abs(left[length - 1]) < Silence && Math.Abs(right[length - 1]) < Silence)
        {
            length--;
        }

        return Math.Max(1, length);
    }

    private static void FadeOut(float[] left, float[] right, int frames)
    {
        int length = left.Length;
        for (int index = 0; index < frames; index++)
        {
            float gain = index / (float)frames;
            left[length - 1 - index] *= gain;
            right[length - 1 - index] *= gain;
        }
    }

    private static List<SamplerFactorySound> CreateAll()
    {
        const string Keys = "AF Sampler · Keys";
        const string Pads = "AF Sampler · Pads & Strings";
        const string Bass = "AF Sampler · Bass";
        const string Lead = "AF Sampler · Lead & Brass";
        const string Mallets = "AF Sampler · Mallets & Bells";
        const string Plucks = "AF Sampler · Plucks";
        const string Chops = "AF Sampler · Chops";
        double[] two = [0.42, 0.9];
        double[] one = [0.8];
        return
        [
            new("sampler.grand", new("Sampled Grand", "Gesampelter Flügel"), Keys, InstrumentKind.Keys, "piano.concert-grand", 24, 96, 6, 3.0, 1.2, two,
                GainDecibels: 2.2, Shape: sound => sound.ReleaseMilliseconds = 450.0),
            new("sampler.tine", new("Sampled Tine Piano", "Gesampeltes Tine-Piano"), Keys, InstrumentKind.Keys, "epiano.classic-tine", 28, 100, 6, 2.6, 0.9, two,
                GainDecibels: 1.2, Shape: sound => sound.ReleaseMilliseconds = 350.0),
            new("sampler.clav", new("Sampled Clavinet", "Gesampeltes Clavinet"), Keys, InstrumentKind.Keys, "keys.funk-clav", 36, 96, 6, 1.2, 0.25, one,
                GainDecibels: 3.5, Shape: sound => sound.ReleaseMilliseconds = 90.0),
            new("sampler.organ", new("Sampled Jazz Organ", "Gesampelte Jazz-Orgel"), Keys, InstrumentKind.Organ, "organ.jazz-trio", 36, 96, 6, 2.4, 0.4, one, Loops: true,
                GainDecibels: 4.8, Shape: sound => (sound.AttackMilliseconds, sound.ReleaseMilliseconds) = (4.0, 120.0)),
            new("sampler.juno-strings", new("Sampled Juno Strings", "Gesampelte Juno-Streicher"), Pads, InstrumentKind.Poly, "poly.ju60-strings", 36, 96, 6, 3.0, 1.2, one, Loops: true,
                GainDecibels: 4.0, Shape: sound => (sound.AttackMilliseconds, sound.ReleaseMilliseconds) = (60.0, 900.0)),
            new("sampler.glass-pad", new("Sampled Glass Pad", "Gesampelte Glas-Fläche"), Pads, InstrumentKind.Wavetable, "wave.glass-pad", 36, 96, 6, 3.2, 1.4, one, Loops: true,
                GainDecibels: 4.3, Shape: sound =>
                {
                    (sound.AttackMilliseconds, sound.ReleaseMilliseconds) = (120.0, 1_400.0);
                    sound.Tone.FilterMode = SamplerFilterMode.LowPass;
                    sound.Tone.CutoffHz = 9_000.0;
                    sound.Tone.Slots.Add(new SamplerModSlot { Source = SamplerModSource.Lfo, Target = SamplerModTarget.Cutoff, Amount = 0.15 });
                    sound.Tone.LfoRateHertz = 0.3;
                }),
            new("sampler.choir", new("Sampled Aah Choir", "Gesampelter Aah-Chor"), Pads, InstrumentKind.Wavetable, "wave.aah-choir", 40, 88, 6, 3.0, 1.2, one, Loops: true,
                GainDecibels: 4.2, Shape: sound => (sound.AttackMilliseconds, sound.ReleaseMilliseconds) = (90.0, 1_000.0)),
            new("sampler.round-bass", new("Sampled Round Bass", "Gesampelter Runder Bass"), Bass, InstrumentKind.MonoSynth, "mono.round-bass", 24, 60, 3, 1.4, 0.3, one,
                GainDecibels: 3.8, Shape: sound =>
                {
                    sound.IsMonophonic = true;
                    sound.GlideMilliseconds = 0.0;
                    sound.ReleaseMilliseconds = 80.0;
                }),
            new("sampler.fm-bass", new("Sampled FM Bass", "Gesampelter FM-Bass"), Bass, InstrumentKind.FmSynth, "dx7rom.bass-1", 24, 60, 3, 1.2, 0.3, two,
                GainDecibels: 3.1, Shape: sound => sound.ReleaseMilliseconds = 80.0),
            new("sampler.sync-lead", new("Sampled Sync Lead", "Gesampelter Sync-Lead"), Lead, InstrumentKind.Poly, "poly.jp8-sync-lead", 48, 96, 6, 2.0, 0.5, one, Loops: true,
                GainDecibels: 8.5, Shape: sound =>
                {
                    sound.IsMonophonic = true;
                    sound.GlideMilliseconds = 40.0;
                    sound.ReleaseMilliseconds = 160.0;
                    sound.Tone.Slots.Add(new SamplerModSlot { Source = SamplerModSource.ModWheel, Target = SamplerModTarget.Pitch, Amount = 0.02 });
                }),
            new("sampler.synth-brass", new("Sampled Synth Brass", "Gesampeltes Synth-Brass"), Lead, InstrumentKind.Poly, "poly.p5-brass", 36, 96, 6, 2.2, 0.6, one, Loops: true,
                GainDecibels: 3.5, Shape: sound =>
                {
                    sound.ReleaseMilliseconds = 260.0;
                    sound.Tone.FilterMode = SamplerFilterMode.LowPass;
                    sound.Tone.CutoffHz = 2_400.0;
                    sound.Tone.FilterEnvelopeOctaves = 2.5;
                    sound.Tone.FilterAttackMilliseconds = 40.0;
                    sound.Tone.FilterDecayMilliseconds = 600.0;
                    sound.Tone.FilterSustain = 0.4;
                }),
            new("sampler.vibes", new("Sampled Vibraphone", "Gesampeltes Vibraphon"), Mallets, InstrumentKind.FmSynth, "dx7rom.vibe-1", 48, 96, 6, 2.6, 1.0, one,
                GainDecibels: 4.0, Shape: sound => sound.ReleaseMilliseconds = 700.0),
            new("sampler.tubular-bells", new("Sampled Tubular Bells", "Gesampelte Röhrenglocken"), Mallets, InstrumentKind.FmSynth, "dx7rom.tub-bells", 48, 84, 6, 3.0, 2.0, one,
                GainDecibels: 4.1, Shape: sound => sound.ReleaseMilliseconds = 1_800.0),
            new("sampler.marimba", new("Sampled Marimba", "Gesampelte Marimba"), Mallets, InstrumentKind.Wavetable, "wave.marimba", 36, 96, 6, 1.4, 0.4, two,
                GainDecibels: 2.2, Shape: sound => sound.ReleaseMilliseconds = 300.0),
            new("sampler.harp", new("Sampled Harp Pluck", "Gesampelte Harfe"), Plucks, InstrumentKind.Wavetable, "wave.harp", 36, 96, 6, 2.0, 0.8, one,
                GainDecibels: 4.3, Shape: sound => sound.ReleaseMilliseconds = 600.0),
            new("sampler.koto", new("Sampled Koto", "Gesampeltes Koto"), Plucks, InstrumentKind.FmSynth, "dx7rom.koto", 40, 88, 6, 2.0, 0.6, one,
                GainDecibels: 4.0, Shape: sound => sound.ReleaseMilliseconds = 400.0),
            new("sampler.break-chops", new("Break Chops 130", "Break-Chops 130"), Chops, InstrumentKind.Pads, string.Empty, 0, 0, 1, 0.0, 0.0, one)
            {
                Song = new SamplerFactorySong(130.0, -1, false, 2, "Breakbeat", [], 0.5),
            },
            new("sampler.soul-chops", new("Soul Song Chops 86", "Soul-Song-Chops 86"), Chops, InstrumentKind.Pads, string.Empty, 0, 0, 1, 0.0, 0.0, one)
            {
                Song = new SamplerFactorySong(86.0, 9, true, 4, "Dusty", SoulParts(), 1.0),
            },
        ];
    }

    // Vier Takte in a-Moll: Am7 – Dm7 – G7 – Cmaj7 auf dem Tine-Piano, Grundtöne im Bass.
    private static List<SamplerFactoryPart> SoulParts()
    {
        int[][] chords = [[57, 60, 64, 67], [57, 60, 62, 65], [55, 59, 62, 65], [55, 59, 60, 64]];
        int[] roots = [33, 38, 31, 36];
        List<SamplerFactoryNote> keys = [];
        List<SamplerFactoryNote> bass = [];
        for (int bar = 0; bar < 4; bar++)
        {
            double start = bar * 4.0;
            foreach (int note in chords[bar])
            {
                keys.Add(new SamplerFactoryNote(start, note, 1.5, 0.62));
                keys.Add(new SamplerFactoryNote(start + 2.5, note, 1.25, 0.5));
            }

            bass.Add(new SamplerFactoryNote(start, roots[bar], 1.5, 0.8));
            bass.Add(new SamplerFactoryNote(start + 1.75, roots[bar] + 12, 0.25, 0.6));
            bass.Add(new SamplerFactoryNote(start + 2.5, roots[bar], 1.0, 0.75));
        }

        return
        [
            new SamplerFactoryPart(InstrumentKind.Keys, "epiano.classic-tine", keys, 0.7),
            new SamplerFactoryPart(InstrumentKind.MonoSynth, "mono.round-bass", bass, 0.8),
        ];
    }
}
