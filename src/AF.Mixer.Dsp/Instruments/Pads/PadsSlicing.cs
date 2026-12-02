using AF.Mixer.Dsp.Analysis;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Eine Note des Musters, das einen zerlegten Loop nachspielt.</summary>
/// <param name="StartBeat">Beginn in Schlägen.</param>
/// <param name="LengthBeats">Länge in Schlägen.</param>
/// <param name="NoteNumber">Note des Pads.</param>
/// <param name="Velocity">Anschlag 0 … 1.</param>
public readonly record struct PadsPatternNote(double StartBeat, double LengthBeats, int NoteNumber, double Velocity);

/// <summary>Ergebnis des Zerlegens auf Pads.</summary>
/// <param name="Pads">Belegte Pads (Nummern 0 … 63) in der Reihenfolge der Stücke.</param>
/// <param name="Pattern">Muster, das den Loop im Original nachspielt.</param>
/// <param name="LengthBeats">Länge des Loops in Schlägen.</param>
/// <param name="BeatsPerMinute">Tempo des Loops.</param>
/// <param name="ChokeGroup">Choke-Gruppe der Stücke (0 = keine).</param>
public sealed record PadsSliceResult(IReadOnlyList<int> Pads, IReadOnlyList<PadsPatternNote> Pattern, double LengthBeats, double BeatsPerMinute, int ChokeGroup);

/// <summary>
/// Legt Stücke eines Loops auf Pads (zerstörungsfrei: jedes Pad verweist mit Start und Ende auf die Quelle) und baut
/// das Muster für den Drum-Editor. Dazu „Auf Tonart stimmen“ (Tonhöhe per YIN, Ziel der nächste Ton der Tonart) und
/// das Anpassen von Loops ans Projekttempo per Zeitdehnung. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class PadsSlicing
{
    /// <summary>
    /// Ausgleich der Ausgangsreserve von AF Pads (<see cref="PadsInstrument.OutputHeadroom"/>, etwa −10,5 dB) für Stücke
    /// eines Loops: Ein Stück klingt auf dem Pad (voller Anschlag) so laut wie im Loop und beim Vorhören.
    /// </summary>
    public static readonly double SliceLevelDecibels = -20.0 * Math.Log10(PadsInstrument.OutputHeadroom);

    /// <summary>
    /// Bereitet ein Pad für ein Stück vor: Ebene mit Ausgleich der Ausgangsreserve (fest, auch wenn die Quelle ein Pad mit
    /// eigenem Ebenenpegel war – das Vorhören spielt das Stück ebenfalls unverändert), Klangformung des bisherigen Pads
    /// (Pegel, Panorama, Stimmung, Filter, Verzerrung, Bit-Tiefe) zurück auf neutral – sonst klänge das Stück z. B. auf dem
    /// Becken-Pad (−8 dB) viel leiser. Choke-Gruppe und Mischpult-Weg des Pads bleiben.
    /// </summary>
    public static void PrepareSlicePad(PadSettings pad, PadLayerSettings layer)
    {
        ArgumentNullException.ThrowIfNull(pad);
        ArgumentNullException.ThrowIfNull(layer);
        layer.LevelDecibels = SliceLevelDecibels;
        pad.LevelDecibels = 0.0;
        pad.Pan = 0.0;
        pad.TuneSemitones = 0.0;
        pad.FineCents = 0.0;
        pad.FilterType = PadFilterType.Off;
        pad.Drive = 0.0;
        pad.BitDepth = 0;
    }

    private static readonly int[] s_majorScale = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] s_minorScale = [0, 2, 3, 5, 7, 8, 10];

    /// <summary>
    /// Legt die Stücke (Startstellen in Samples, das letzte endet am Ende der Quelle) auf freie Pads ab
    /// <paramref name="firstPad"/>. Mit <paramref name="chokeTogether"/> schneiden sich die Stücke gegenseitig ab
    /// (eine freie Choke-Gruppe), wie beim Original-Loop.
    /// </summary>
    public static PadsSliceResult ToPads(PadsParameters kit, PadLayerSettings source, PadSample sample, IReadOnlyList<int> starts, double beatsPerMinute,
        int firstPad = 0, bool chokeTogether = true, string? baseName = null)
    {
        ArgumentNullException.ThrowIfNull(kit);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(starts);
        int length = sample.Length;

        // Stellen in den nächsten Nulldurchgang legen (wie beim Abspielen): das Muster triggert genau dort, wo das
        // Stück beginnt.
        int snap = PadSamples.SnapWindow(sample.SampleRate);
        int[] points = [.. starts.Where(start => start >= 0 && start < length)
            .Select(start => start == 0 ? 0 : PadSamples.NearestZeroCrossing(sample.Left, start, snap) is >= 0 and var crossing ? crossing : start)
            .Distinct().Order()];
        int[] freePads = [.. Enumerable.Range(Math.Clamp(firstPad, 0, PadsParameters.PadCount), PadsParameters.PadCount - Math.Clamp(firstPad, 0, PadsParameters.PadCount))
            .Where(index => !kit.Pads[index].HasSound)];
        int count = Math.Min(points.Length, freePads.Length);
        int chokeGroup = 0;
        if (chokeTogether && count > 1)
        {
            HashSet<int> used = [.. kit.Pads.Select(pad => pad.ChokeGroup)];
            chokeGroup = Enumerable.Range(1, PadsParameters.ChokeGroupCount).Reverse().FirstOrDefault(group => !used.Contains(group));
        }

        double samplesPerBeat = sample.SampleRate * 60.0 / beatsPerMinute;
        string name = string.IsNullOrWhiteSpace(baseName) ? sample.Name : baseName;
        List<int> assigned = [];
        List<PadsPatternNote> pattern = [];
        for (int slice = 0; slice < count; slice++)
        {
            int start = points[slice];
            int end = slice + 1 < points.Length ? points[slice + 1] : length;
            PadLayerSettings layer = source.Clone();
            layer.StartFraction = start / (double)length;
            layer.EndFraction = end / (double)length;
            layer.VelocityLow = 1;
            layer.VelocityHigh = 127;
            PadSettings pad = kit.Pads[freePads[slice]];
            PrepareSlicePad(pad, layer);
            pad.Name = string.Create(CultureInfo.InvariantCulture, $"{name} {slice + 1:00}");
            pad.Layers = [layer];
            pad.LayerMode = PadLayerMode.Velocity;
            pad.PlayMode = PadPlayMode.OneShot;
            pad.EnvelopeMode = PadEnvelopeMode.Off;
            pad.IsReversed = false;
            pad.ChokeGroup = chokeGroup;
            pad.ChokeMode = PadChokeMode.Cut;
            assigned.Add(freePads[slice]);
            pattern.Add(new PadsPatternNote(start / samplesPerBeat, (end - start) / samplesPerBeat, pad.NoteNumber, 1.0));
        }

        return new PadsSliceResult(assigned, pattern, length / samplesPerBeat, beatsPerMinute, chokeGroup);
    }

    /// <summary>
    /// Tonhöhe eines Ausschnitts als MIDI-Note mit Bruchteil (z. B. 31,17); null bei Geräuschen. Der Anschlag
    /// (erste 30 ms) wird übersprungen; mehrere Fenster, der Median der klaren Ergebnisse zählt – so stört der
    /// Tonhöhen-Abfall am Anfang einer 808 nicht.
    /// </summary>
    public static double? DetectPitch(PadSample sample, int start = 0, int end = -1)
    {
        ArgumentNullException.ThrowIfNull(sample);
        float[] mono = PadsSlicer.MonoSum(sample.Left, sample.Right);
        end = end < 0 ? mono.Length : Math.Min(end, mono.Length);
        int skip = (int)(0.030 * sample.SampleRate);
        int window = (int)(0.120 * sample.SampleRate);
        List<double> notes = [];
        for (int position = start + skip; position + window <= end && notes.Count < 6; position += window / 2)
        {
            if (PitchDetector.Detect(mono.AsSpan(position, window), sample.SampleRate, 440.0, 28.0, 2_000.0) is { Clarity: > 0.8 } reading)
            {
                notes.Add(69.0 + (12.0 * Math.Log2(reading.FrequencyHz / 440.0)));
            }
        }

        if (notes.Count == 0)
        {
            return null;
        }

        notes.Sort();
        return notes[notes.Count / 2];
    }

    /// <summary>Nächster Ton der Tonart zu einer Tonhöhe (MIDI-Note mit Bruchteil).</summary>
    public static int NearestScaleNote(double note, int keyRootPitchClass, bool isMinor)
    {
        int[] scale = isMinor ? s_minorScale : s_majorScale;
        int best = (int)Math.Round(note);
        double bestDistance = double.MaxValue;
        for (int candidate = (int)Math.Floor(note) - 2; candidate <= (int)Math.Ceiling(note) + 2; candidate++)
        {
            int step = (((candidate - keyRootPitchClass) % 12) + 12) % 12;
            double distance = Math.Abs(candidate - note);
            if (Array.IndexOf(scale, step) >= 0 && distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>
    /// „Auf Tonart stimmen“: erkennt die Tonhöhe der ersten Ebene eines Pads und stellt Halbtöne und Cent des Pads so
    /// ein, dass es auf dem nächsten Ton der Tonart klingt. Liefert die erkannte Tonhöhe oder null (keine erkennbar).
    /// </summary>
    public static double? TuneToKey(PadsParameters kit, int padIndex, int keyRootPitchClass, bool isMinor)
    {
        ArgumentNullException.ThrowIfNull(kit);
        if ((uint)padIndex >= PadsParameters.PadCount || kit.Pads[padIndex].Layers.Count == 0)
        {
            return null;
        }

        PadSettings pad = kit.Pads[padIndex];
        PadLayerSettings layer = pad.Layers[0];
        if (PadSamples.Load(layer) is not { } sample)
        {
            return null;
        }

        int start = (int)(layer.StartFraction * sample.Length);
        int end = (int)(layer.EndFraction * sample.Length);
        if (DetectPitch(sample, start, end) is not double detected)
        {
            return null;
        }

        double sounding = detected + layer.TuneSemitones;
        int target = NearestScaleNote(sounding, keyRootPitchClass, isMinor);
        double correction = target - sounding;
        pad.TuneSemitones = Math.Round(correction);
        pad.FineCents = Math.Round((correction - pad.TuneSemitones) * 100.0, 1);
        return detected;
    }

    /// <summary>
    /// Passt einen Loop ans Projekttempo an: alle Ebenen des Pads werden ohne Tonhöhenänderung gedehnt
    /// (Loop-Tempo ÷ Projekttempo); 0 als Loop-Tempo nimmt die Schätzung aus der Länge.
    /// </summary>
    public static double MatchTempo(PadSettings pad, double projectBeatsPerMinute, double loopBeatsPerMinute = 0.0)
    {
        ArgumentNullException.ThrowIfNull(pad);
        if (pad.Layers.Count == 0 || projectBeatsPerMinute <= 0.0)
        {
            return 1.0;
        }

        if (loopBeatsPerMinute <= 0.0)
        {
            PadLayerSettings first = pad.Layers[0];
            double factor = first.StretchFactor;
            first.StretchFactor = 1.0;
            PadSample? sample = PadSamples.Load(first);
            first.StretchFactor = factor;
            if (sample is null)
            {
                return 1.0;
            }

            int excerpt = (int)((first.EndFraction - first.StartFraction) * sample.Length);
            loopBeatsPerMinute = PadsSlicer.EstimateTempo(excerpt, sample.SampleRate);
        }

        double lengthFactor = Math.Clamp(loopBeatsPerMinute / projectBeatsPerMinute, 0.25, 4.0);
        foreach (PadLayerSettings layer in pad.Layers)
        {
            layer.StretchFactor = lengthFactor;
        }

        return lengthFactor;
    }
}
