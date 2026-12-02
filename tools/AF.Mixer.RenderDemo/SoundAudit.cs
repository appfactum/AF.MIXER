using System.Diagnostics;
using System.Numerics;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.RenderDemo;

/// <summary>Messwerte eines Presets (Klang-Optimierung, Etappe 9).</summary>
/// <param name="Kind">Instrument.</param>
/// <param name="Preset">Preset.</param>
/// <param name="RmsDecibels">Mittlerer Pegel der ersten Sekunde eines gehaltenen Dreiklangs (C4–E4–G4), dBFS.</param>
/// <param name="PeakDecibels">Spitzenpegel des Dreiklangs, dBFS.</param>
/// <param name="DcOffset">Gleichanteil (Betrag).</param>
/// <param name="OnsetClickDecibels">Sprung im ersten Sample nach Note-An relativ zum Pegel danach (hoch = Knacken).</param>
/// <param name="ReleaseClickDecibels">Größter Sprung nach Note-Aus relativ zum Pegel davor.</param>
/// <param name="AliasDecibels">Energie zwischen den Obertönen eines C7 relativ zur Gesamtenergie (niedriger = sauberer).</param>
/// <param name="TailDecibels">Pegel 3 s nach Note-Aus (Rauschen, Denormals, Hängenbleiben).</param>
/// <param name="RealtimeFactor">Echtzeitfaktor bei 16 Stimmen.</param>
public sealed record SoundAuditResult(
    InstrumentKind Kind,
    string Preset,
    double RmsDecibels,
    double PeakDecibels,
    double DcOffset,
    double OnsetClickDecibels,
    double ReleaseClickDecibels,
    double AliasDecibels,
    double TailDecibels,
    double RealtimeFactor);

/// <summary>Misst alle Werks-Presets mit denselben Phrasen.</summary>
public static class SoundAudit
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;
    private const double Tempo = 120;

    // C7 sowie eine und zwei Oktaven darunter (Fußlagen der Orgel, Sub-Oszillatoren).
    private static readonly double[] CandidateFundamentals = [2093.0, 1046.5, 523.25];

    /// <summary>Alle Presets aller eingebauten Instrumente.</summary>
    public static List<SoundAuditResult> Run(Action<string>? progress = null)
    {
        List<SoundAuditResult> results = [];
        foreach (InstrumentKindInfo kindInfo in InstrumentCatalog.Kinds.Where(info => info.Kind != InstrumentKind.Sampler))
        {
            foreach (InstrumentPresetInfo preset in InstrumentCatalog.PresetsFor(kindInfo.Kind))
            {
                progress?.Invoke($"{kindInfo.Kind}/{preset.Identifier}");
                results.Add(Measure(kindInfo.Kind, preset.Identifier));
            }
        }

        return results;
    }

    /// <summary>Misst ein Preset.</summary>
    public static SoundAuditResult Measure(InstrumentKind kind, string presetIdentifier)
    {
        bool isDrum = kind == InstrumentKind.DrumMachine;

        // 1) Dreiklang 2 s halten, 4 s Ausklang.
        int[] chord = isDrum ? [36, 38, 42] : [60, 64, 67];
        float[] chordRender = Render(kind, presetIdentifier, [.. chord.Select(note => (0.0, 4.0, note, 0.8))], seconds: 6, out _);
        float[] left = Channel(chordRender, 0);
        double rms = Rms(left, 0, Seconds(1.0));
        double peak = left.Max(Math.Abs);
        double dc = Math.Abs(left.Average(sample => (double)sample));

        // 2) Einzelton A3: Sprung beim Einsatz und beim Loslassen (1 s).
        float[] single = Channel(Render(kind, presetIdentifier, [(0.0, 2.0, 57, 0.8)], seconds: 5, out _), 0);
        int onset = Array.FindIndex(single, sample => Math.Abs(sample) > 1e-5f);
        double onsetClick = double.NaN;
        if (onset >= 0)
        {
            double firstStep = Math.Abs(single[onset]);
            double after = Rms(single, onset, onset + Seconds(0.02));
            onsetClick = Decibels(firstStep / Math.Max(after, 1e-9));
        }

        int release = Seconds(1.0);
        double before = Rms(single, release - Seconds(0.02), release);
        double releaseStep = 0;
        for (int index = release; index < release + Seconds(0.03); index++)
        {
            releaseStep = Math.Max(releaseStep, Math.Abs(SecondDifference(single, index)));
        }

        double steadyStep = 0;
        for (int index = release - Seconds(0.03); index < release; index++)
        {
            steadyStep = Math.Max(steadyStep, Math.Abs(SecondDifference(single, index)));
        }

        double releaseClick = Decibels(releaseStep / Math.Max(steadyStep, Math.Max(before * 0.01, 1e-9)));
        double tail = Decibels(Rms(single, Seconds(4.0), Seconds(4.5)));

        // 3) C7 halten: Energie zwischen den Obertönen.
        double alias = double.NaN;
        if (!isDrum)
        {
            float[] high = Channel(Render(kind, presetIdentifier, [(0.0, 4.0, 96, 0.8)], seconds: 1.2, out _), 0);
            alias = CandidateFundamentals.Min(fundamental => InharmonicRatio(high, Seconds(0.4), fundamental));
        }

        // 4) 16 Stimmen, 5 s.
        (double, double, int, double)[] cluster = [.. Enumerable.Range(0, 16).Select(index => (0.0, 10.0, (isDrum ? 36 : 48) + index * (isDrum ? 1 : 2), 0.7))];
        Render(kind, presetIdentifier, cluster, seconds: 5, out double realtimeFactor);
        return new SoundAuditResult(kind, presetIdentifier, Decibels(rms), Decibels(peak), dc, onsetClick, releaseClick, alias, tail, realtimeFactor);
    }

    private static int Seconds(double seconds) => (int)(seconds * SampleRate);

    private static double SecondDifference(float[] samples, int index)
        => index < 2 || index >= samples.Length ? 0 : samples[index] - (2 * samples[index - 1]) + samples[index - 2];

    private static double Decibels(double value) => 20 * Math.Log10(Math.Max(value, 1e-9));

    private static float[] Channel(float[] interleaved, int channel)
    {
        float[] result = new float[interleaved.Length / 2];
        for (int index = 0; index < result.Length; index++)
        {
            result[index] = interleaved[(index * 2) + channel];
        }

        return result;
    }

    private static double Rms(float[] samples, int start, int end)
    {
        start = Math.Clamp(start, 0, samples.Length);
        end = Math.Clamp(end, start, samples.Length);
        if (end == start)
        {
            return 0;
        }

        double sum = 0;
        for (int index = start; index < end; index++)
        {
            sum += samples[index] * (double)samples[index];
        }

        return Math.Sqrt(sum / (end - start));
    }

    // Anteil der Energie, der nicht in ±1,5 % um ein Vielfaches der Grundfrequenz liegt (Aliasing, Rauschen).
    private static double InharmonicRatio(float[] samples, int start, double fundamental)
    {
        const int size = 16_384;
        Complex[] bins = new Complex[size];
        for (int index = 0; index < size; index++)
        {
            double window = 0.5 - (0.5 * Math.Cos(2 * Math.PI * index / (size - 1)));
            bins[index] = new Complex(start + index < samples.Length ? samples[start + index] * window : 0, 0);
        }

        Fft(bins);
        double total = 0;
        double inharmonic = 0;
        double binHertz = SampleRate / (double)size;
        for (int bin = (int)(60 / binHertz); bin < size / 2; bin++)
        {
            double frequency = bin * binHertz;
            double energy = bins[bin].Magnitude * bins[bin].Magnitude;
            total += energy;
            double harmonic = Math.Round(frequency / fundamental);
            bool isHarmonic = harmonic >= 1 && Math.Abs(frequency - (harmonic * fundamental)) < Math.Max(4 * binHertz, harmonic * fundamental * 0.015);
            if (!isHarmonic)
            {
                inharmonic += energy;
            }
        }

        return 10 * Math.Log10(Math.Max(inharmonic, 1e-20) / Math.Max(total, 1e-20));
    }

    private static void Fft(Complex[] data)
    {
        int count = data.Length;
        for (int index = 1, reversed = 0; index < count; index++)
        {
            int bit = count >> 1;
            for (; (reversed & bit) != 0; bit >>= 1)
            {
                reversed ^= bit;
            }

            reversed ^= bit;
            if (index < reversed)
            {
                (data[index], data[reversed]) = (data[reversed], data[index]);
            }
        }

        for (int length = 2; length <= count; length <<= 1)
        {
            Complex step = Complex.FromPolarCoordinates(1, -2 * Math.PI / length);
            for (int offset = 0; offset < count; offset += length)
            {
                Complex twiddle = Complex.One;
                for (int index = 0; index < length / 2; index++)
                {
                    Complex even = data[offset + index];
                    Complex odd = data[offset + index + (length / 2)] * twiddle;
                    data[offset + index] = even + odd;
                    data[offset + index + (length / 2)] = even - odd;
                    twiddle *= step;
                }
            }
        }
    }

    /// <summary>Rendert eine Spur mit den Noten (Beginn und Länge in Schlägen bei 120 BPM).</summary>
    public static float[] Render(InstrumentKind kind, string presetIdentifier, IReadOnlyList<(double Start, double Length, int Note, double Velocity)> notes, double seconds, out double realtimeFactor)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = Tempo };
        MidiClipDefinition clip = new() { LengthBeats = 64 };
        foreach ((double start, double length, int note, double velocity) in notes)
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = start, LengthBeats = length, NoteNumber = note, Velocity = velocity });
        }

        project.Tracks.Add(new TrackDefinition { Name = "Audit", InstrumentKind = kind, PresetIdentifier = presetIdentifier, Clips = [clip] });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.AppliesMacrosSynchronously = true;
        engine.StopsAtSongEnd = false;
        engine.Prepare(SampleRate, BlockSize);
        engine.Play();
        int frames = (int)(seconds * SampleRate);
        float[] output = new float[frames * 2];
        float[] block = new float[BlockSize * 2];
        Stopwatch stopwatch = Stopwatch.StartNew();
        for (int frame = 0; frame < frames; frame += BlockSize)
        {
            engine.RenderInterleaved(block);
            int count = Math.Min(BlockSize, frames - frame) * 2;
            Array.Copy(block, 0, output, frame * 2, count);
        }

        stopwatch.Stop();
        realtimeFactor = seconds / Math.Max(stopwatch.Elapsed.TotalSeconds, 1e-6);
        return output;
    }
}
