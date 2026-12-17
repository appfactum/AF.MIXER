using System.Collections.Concurrent;
using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Ein spielfertiger Klang: Samples links (und rechts) mit ihrer Abtastrate.</summary>
/// <param name="Name">Name (Datei oder Synth-Klang).</param>
/// <param name="Left">Linker Kanal (bei Mono der einzige).</param>
/// <param name="Right">Rechter Kanal oder null bei Mono.</param>
/// <param name="SampleRate">Abtastrate.</param>
public sealed record PadSample(string Name, float[] Left, float[]? Right, int SampleRate)
{
    /// <summary>Länge in Samples.</summary>
    public int Length => Left.Length;

    /// <summary>Stereo.</summary>
    public bool IsStereo => Right is not null;
}

/// <summary>Eine spielfertige Ebene: Klang, Ausschnitt (im Nulldurchgang), Ausblenden am Ende, Pegel, Stimmung.</summary>
internal sealed record PadPreparedLayer(PadSample Sample, int StartIndex, int EndIndex, int FadeInSamples, int FadeOutSamples, double Gain, double PitchSemitones, double Pan, int VelocityLow, int VelocityHigh);

/// <summary>Alle spielfertigen Ebenen eines Kits (je Pad) und die angelegten Effekte.</summary>
internal sealed record PadsPrepared(PadPreparedLayer[][] Layers, int MissingFileCount)
{
    /// <summary>Effekte von Pads, Bussen und Summe (angelegt und vorbereitet).</summary>
    public PadsEffectSet? Effects { get; init; }
}

/// <summary>
/// Lädt und rechnet die Klänge der Ebenen: WAV-Dateien werden gelesen, Synth-Klänge einmal mit der Drum-Maschine
/// gerechnet (fester Startwert: immer gleich) und auf eine Spitze von −2 dBFS gebracht. Beide landen in einem
/// Zwischenspeicher, damit ein Kit mit 32 Pads in Bruchteilen einer Sekunde lädt. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class PadSamples
{
    /// <summary>Spitze gerechneter Synth-Klänge.</summary>
    public const float SynthPeak = 0.8f;

    private const int RenderSampleRate = 48_000;
    private const double MaximumRenderSeconds = 6.0;
    private const double SnapMilliseconds = 2.0;
    private const double EdgeFadeMilliseconds = 1.0;

    private static readonly ConcurrentDictionary<string, PadSample?> s_cache = new(StringComparer.Ordinal);

    /// <summary>Leert den Zwischenspeicher (z. B. wenn sich Dateien geändert haben).</summary>
    public static void ClearCache() => s_cache.Clear();

    /// <summary>Klang einer Ebene (aus dem Zwischenspeicher); null, wenn die Datei fehlt oder unlesbar ist.</summary>
    public static PadSample? Load(PadLayerSettings layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        PadSample? source = s_cache.GetOrAdd(layer.BaseSoundKey, _ => layer.Source switch
        {
            PadLayerSource.File => LoadFile(layer.FilePath),
            PadLayerSource.Factory => PadsContent.Render(layer.FactoryKey),
            _ => RenderSynth(layer),
        });
        if (source is null || !layer.IsStretched)
        {
            return source;
        }

        double factor = layer.StretchFactor;
        return s_cache.GetOrAdd(layer.SoundKey, _ => Stretch(source, factor));
    }

    /// <summary>Dehnt einen Klang ohne Tonhöhenänderung (WSOLA).</summary>
    public static PadSample Stretch(PadSample sample, double lengthFactor)
    {
        ArgumentNullException.ThrowIfNull(sample);
        (float[] left, float[] right) = TimeStretch.Stretch(sample.Left, sample.Right ?? sample.Left, sample.SampleRate, lengthFactor);
        return new PadSample(sample.Name, left, sample.IsStereo ? right : null, sample.SampleRate);
    }

    /// <summary>Liest Formate außer WAV (AIFF, FLAC, MP3, Ogg …); von der Engine gesetzt. Ohne Leser nur WAV.</summary>
    public static Func<string, SampleData?>? ExternalLoader { get; set; }

    /// <summary>Legt einen Klang unter einem Schlüssel ab (für aufgenommene oder gerechnete Klänge).</summary>
    public static void Store(string key, PadSample sample) => s_cache[key] = sample;

    /// <summary>Liest eine Audiodatei (WAV, mit dem Leser der Engine auch AIFF, FLAC, MP3, Ogg); null, wenn sie fehlt oder unlesbar ist.</summary>
    public static PadSample? LoadFile(string path)
    {
        // Heruntergeladene Bibliotheken (VCSL): Pfad im Bibliotheksordner.
        path = LibrarySamplePaths.Resolve(path);
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        SampleData? data = null;
        if (Path.GetExtension(path).Equals(".wav", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                data = WaveFileReader.Read(path);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException or EndOfStreamException)
            {
                data = null;
            }
        }

        if (data is null && ExternalLoader is { } loader)
        {
            try
            {
                data = loader(path);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException)
            {
                data = null;
            }
        }

        return data is null || data.Samples.Length == 0 ? null : new PadSample(Path.GetFileNameWithoutExtension(path), data.Samples, data.RightSamples, data.SampleRate);
    }

    /// <summary>Rechnet einen Synth-Klang der Drum-Maschine (Anschlag voll, Mitte, bis er verklungen ist).</summary>
    public static PadSample RenderSynth(PadLayerSettings layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        DrumKitParameters kit = new() { CircuitStyle = layer.SynthStyle, OutputGain = 1.0 };
        DrumSoundSettings sound = kit.Sounds[layer.SynthKind];
        sound.Level = 1.0;
        sound.TuneSemitones = layer.SynthTune;
        sound.DecayFactor = layer.SynthDecay;
        sound.Tone = layer.SynthTone;
        sound.Pan = 0.0;
        DrumMachine machine = new(kit);
        machine.Prepare(RenderSampleRate, 512);
        machine.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, NoteFor(layer.SynthKind), 1.0f));
        int maximum = (int)(MaximumRenderSeconds * RenderSampleRate);
        float[] left = new float[RenderSampleRate / 2];
        float[] right = new float[512];
        int rendered = 0;
        int quietBlocks = 0;
        while (rendered < maximum && quietBlocks < 8)
        {
            int length = Math.Min(512, maximum - rendered);
            if (rendered + length > left.Length)
            {
                Array.Resize(ref left, Math.Min(maximum, left.Length * 2));
            }

            Span<float> block = left.AsSpan(rendered, length);
            machine.Render(block, right.AsSpan(0, length));
            float blockPeak = 0f;
            foreach (float value in block)
            {
                blockPeak = Math.Max(blockPeak, Math.Abs(value));
            }

            quietBlocks = blockPeak < 1e-5f ? quietBlocks + 1 : 0;
            rendered += length;
        }

        int end = rendered;
        while (end > 1 && Math.Abs(left[end - 1]) < 1e-5f)
        {
            end--;
        }

        float[] samples = left[..Math.Max(1, end)];
        float peak = samples.Max(MathF.Abs);
        if (peak > 0f)
        {
            float scale = SynthPeak / peak;
            for (int index = 0; index < samples.Length; index++)
            {
                samples[index] *= scale;
            }
        }

        return new PadSample(DrumKitPresets.SoundName(layer.SynthKind).English, samples, null, RenderSampleRate);
    }

    /// <summary>Note der Drum-Maschine für einen Synth-Klang (General MIDI).</summary>
    public static int NoteFor(DrumSoundKind kind) => kind switch
    {
        DrumSoundKind.Kick => 36,
        DrumSoundKind.Rimshot => 37,
        DrumSoundKind.Snare => 38,
        DrumSoundKind.Clap => 39,
        DrumSoundKind.ClosedHiHat => 42,
        DrumSoundKind.OpenHiHat => 46,
        DrumSoundKind.LowTom => 41,
        DrumSoundKind.MidTom => 45,
        DrumSoundKind.HighTom => 48,
        DrumSoundKind.Cowbell => 56,
        _ => 49,
    };

    /// <summary>Bereitet alle Ebenen eines Kits vor (Klänge laden, Ausschnitte in den Nulldurchgang legen).</summary>
    internal static PadsPrepared Prepare(PadsParameters parameters)
    {
        int missing = 0;
        PadPreparedLayer[][] pads = new PadPreparedLayer[PadsParameters.PadCount][];
        for (int padIndex = 0; padIndex < PadsParameters.PadCount; padIndex++)
        {
            List<PadPreparedLayer> layers = [];
            foreach (PadLayerSettings layer in parameters.Pads[padIndex].Layers)
            {
                PadSample? sample = Load(layer);
                if (sample is null || sample.Length < 2)
                {
                    missing += layer.Source == PadLayerSource.File ? 1 : 0;
                    continue;
                }

                layers.Add(PrepareLayer(layer, sample));
            }

            pads[padIndex] = [.. layers];
        }

        return new PadsPrepared(pads, missing);
    }

    // Ausschnitt in den nächsten Nulldurchgang (±2 ms); wo keiner liegt, sorgt eine Blende von 1 ms für saubere Kanten.
    private static PadPreparedLayer PrepareLayer(PadLayerSettings layer, PadSample sample)
    {
        int length = sample.Length;
        int snap = SnapWindow(sample.SampleRate);
        int fade = Math.Max(1, (int)(EdgeFadeMilliseconds * 0.001 * sample.SampleRate));
        int start = (int)Math.Round(layer.StartFraction * length);
        int end = (int)Math.Round(layer.EndFraction * length);
        start = Math.Clamp(start, 0, length - 1);
        end = Math.Clamp(end, start + 1, length);
        int fadeIn = 0;
        int fadeOut = 0;
        if (start > 0)
        {
            int snapped = NearestZeroCrossing(sample.Left, start, snap);
            if (snapped >= 0)
            {
                start = snapped;
            }
            else
            {
                fadeIn = fade;
            }
        }

        if (end < length)
        {
            int snapped = NearestZeroCrossing(sample.Left, end, snap);
            if (snapped > start)
            {
                end = snapped;
            }
            else
            {
                fadeOut = fade;
            }
        }
        else if (Math.Abs(sample.Left[length - 1]) > 1e-3f)
        {
            fadeOut = fade;
        }

        return new PadPreparedLayer(sample, start, end, Math.Min(fadeIn, (end - start) / 2), Math.Min(fadeOut, (end - start) / 2),
            AudioMath.DecibelsToGain(layer.LevelDecibels), layer.TuneSemitones, layer.Pan, layer.VelocityLow, layer.VelocityHigh);
    }

    /// <summary>Suchbereich des Nulldurchgang-Fangs (±2 ms) in Samples.</summary>
    public static int SnapWindow(int sampleRate) => Math.Max(1, (int)(SnapMilliseconds * 0.001 * sampleRate));

    /// <summary>Nächster Nulldurchgang (Vorzeichenwechsel) um eine Stelle; −1, wenn im Fenster keiner liegt.</summary>
    public static int NearestZeroCrossing(float[] samples, int position, int window)
    {
        ArgumentNullException.ThrowIfNull(samples);
        for (int distance = 0; distance <= window; distance++)
        {
            foreach (int candidate in (int[])[position - distance, position + distance])
            {
                if (candidate > 0 && candidate < samples.Length
                    && (samples[candidate] == 0f || (samples[candidate - 1] <= 0f) != (samples[candidate] <= 0f)))
                {
                    return candidate;
                }
            }
        }

        return -1;
    }
}
