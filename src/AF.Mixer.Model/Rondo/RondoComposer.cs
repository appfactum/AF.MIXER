namespace AF.Mixer.Model;

/// <summary>Akkord ab einer Stelle im Song.</summary>
/// <param name="StartBeat">Beginn in Schlägen (gilt bis zum nächsten Eintrag).</param>
/// <param name="RootPitchClass">Grundton 0 (C) … 11.</param>
/// <param name="Intervals">Töne über dem Grundton in Halbtönen, aufsteigend, beginnend mit 0.</param>
/// <param name="Name">Anzeigename („Am“).</param>
public sealed record RondoChord(double StartBeat, int RootPitchClass, IReadOnlyList<int> Intervals, string Name = "");

/// <summary>Noten einer anderen Spur, auf die eine Regel hört (absolute Schläge).</summary>
public sealed class RondoListenSource
{
    private readonly double[] _starts;
    private readonly double[] _latestEnds;

    /// <summary>Erzeugt die Quelle aus Beginn und Ende der Noten.</summary>
    public RondoListenSource(IEnumerable<(double Start, double End)> notes)
    {
        (double Start, double End)[] sorted = [.. notes.OrderBy(note => note.Start)];
        _starts = new double[sorted.Length];
        _latestEnds = new double[sorted.Length];
        double latestEnd = double.NegativeInfinity;
        for (int noteIndex = 0; noteIndex < sorted.Length; noteIndex++)
        {
            latestEnd = Math.Max(latestEnd, sorted[noteIndex].End);
            _starts[noteIndex] = sorted[noteIndex].Start;
            _latestEnds[noteIndex] = latestEnd;
        }
    }

    /// <summary>True, wenn zwischen zwei Stellen etwas klingt.</summary>
    public bool Sounds(double fromBeat, double toBeat)
    {
        // Letzte Note, die vor dem Ende des Bereichs beginnt; das späteste Ende bis dahin entscheidet.
        int position = Array.BinarySearch(_starts, toBeat);
        position = position < 0 ? ~position : position;
        while (position > 0 && _starts[position - 1] >= toBeat)
        {
            position--;
        }

        return position > 0 && _latestEnds[position - 1] > fromBeat;
    }
}

/// <summary>Was der Rechner über den Song weiß.</summary>
public sealed class RondoContext
{
    /// <summary>Beginn des Clips im Song in Schlägen.</summary>
    public double ClipStartBeat { get; init; }

    /// <summary>Grundton der Tonart 0 … 11.</summary>
    public int KeyRootPitchClass { get; init; }

    /// <summary>Halbtonstufen der Tonleiter über dem Grundton.</summary>
    public IReadOnlyList<int> ScaleSteps { get; init; } = [0, 2, 4, 5, 7, 9, 11];

    /// <summary>Akkorde nach Beginn sortiert (absolute Schläge); leer = Dreiklang auf dem Grundton der Tonart.</summary>
    public IReadOnlyList<RondoChord> Chords { get; init; } = [];

    /// <summary>Taktanfänge (absolute Schläge), aufsteigend; leer = Viervierteltakt.</summary>
    public IReadOnlyList<double> BarStarts { get; init; } = [];

    /// <summary>Quelle je Regel (gleiche Reihenfolge wie die Regeln); null = Regel wirkt nicht.</summary>
    public IReadOnlyList<RondoListenSource?> RuleSources { get; init; } = [];

    /// <summary>Automatisierter Wert eines großen Reglers an einer Songstelle; null = der Regler des Musters gilt.</summary>
    public Func<RondoMacro, double, double>? AutomatedMacro { get; init; }
}

/// <summary>Warum ein Ton nicht klingt.</summary>
public enum RondoOmission
{
    /// <summary>Er klingt.</summary>
    None,

    /// <summary>Der Zufall lässt ihn weg.</summary>
    Chance,

    /// <summary>Eine Regel lässt ihn weg.</summary>
    Rule,
}

/// <summary>Ein gerechneter Ton (auch einer, der weggelassen wird – die Vorschau zeigt ihn als Umriss).</summary>
/// <param name="StepNumber">Schritt seit dem Anfang des Musters.</param>
/// <param name="RingIndex">Ring, der den Ton auslöst.</param>
/// <param name="StartBeat">Beginn relativ zum Clip, mit Schwung.</param>
/// <param name="LengthBeats">Dauer.</param>
/// <param name="NoteNumber">MIDI-Note.</param>
/// <param name="Velocity">Anschlagstärke 0 … 1.</param>
/// <param name="Repeats">Schläge des Wirbels.</param>
/// <param name="Glides">Gebunden bis in den nächsten Ton.</param>
/// <param name="Omission">Warum er nicht klingt.</param>
/// <param name="RuleMask">Bit je Regel, die auf ihn gewirkt hat.</param>
/// <param name="ToneIndex">Tonstufe ab dem Grundton (für das Spiel mit gehaltenen Tasten).</param>
/// <param name="OctaveShift">Oktaven durch Regeln.</param>
public readonly record struct RondoNote(
    long StepNumber,
    int RingIndex,
    double StartBeat,
    double LengthBeats,
    int NoteNumber,
    double Velocity,
    int Repeats,
    bool Glides,
    RondoOmission Omission,
    uint RuleMask,
    int ToneIndex,
    int OctaveShift)
{
    /// <summary>Der Ton klingt.</summary>
    public bool Sounds => Omission == RondoOmission.None;
}

/// <summary>
/// Rechnet aus einem Muster Noten. Reine Funktion ohne eigenen Zustand: Jeder Zufallswert hängt nur am Startwert, am
/// Ring und am Schritt. Darum sind Vorschau, Wiedergabe und Export immer gleich.
/// </summary>
public static class RondoComposer
{
    private const int ChanceSalt = 2;
    private const int PitchChanceSalt = 3;
    private const int PitchAmountSalt = 4;
    private const int RollSalt = 5;
    private const int StepChanceSalt = 6;
    private const int DensitySalt = 1;
    private const double LargestSwingShare = 0.5;
    private const double TiedValue = 0.97;
    private const double SilenceAddedVelocity = 0.55;
    private const double DrumHitBeats = 0.2;

    /// <summary>Größte Länge, die gerechnet wird (Schutz vor sehr langen Clips).</summary>
    public const double MaximumLengthBeats = 4_096.0;

    /// <summary>Rechnet alle Töne eines Abschnitts, nach Beginn sortiert.</summary>
    /// <param name="pattern">Muster.</param>
    /// <param name="context">Akkorde, Tonart, andere Spuren.</param>
    /// <param name="lengthBeats">Länge ab dem Anfang des Clips.</param>
    public static List<RondoNote> Compose(RondoPattern pattern, RondoContext context, double lengthBeats)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(context);
        List<RondoNote> notes = [];
        double length = double.IsFinite(lengthBeats) ? Math.Clamp(lengthBeats, 0.0, MaximumLengthBeats) : 0.0;
        double phase = double.IsFinite(pattern.PhaseBeats) ? pattern.PhaseBeats : 0.0;
        for (int ringIndex = 0; ringIndex < pattern.Rings.Count; ringIndex++)
        {
            RondoRing ring = pattern.Rings[ringIndex];
            if (ring.Kind == RondoRingKind.Rhythm || (ring.Kind == RondoRingKind.Drum && !ring.IsMuted))
            {
                composeRing(pattern, context, ring, ringIndex, phase, length, notes);
            }
        }

        notes.Sort(static (first, second) =>
        {
            int order = first.StartBeat.CompareTo(second.StartBeat);
            return order != 0 ? order : first.NoteNumber.CompareTo(second.NoteNumber);
        });
        return notes;
    }

    /// <summary>Klingende Töne als Noten eines Clips; gleiche Tonhöhen überlappen sich danach nicht mehr.</summary>
    public static List<NoteDefinition> ToNotes(IReadOnlyList<RondoNote> composedNotes, double lengthBeats)
    {
        ArgumentNullException.ThrowIfNull(composedNotes);
        List<NoteDefinition> notes = new(composedNotes.Count);
        Span<int> previousByPitch = stackalloc int[128];
        previousByPitch.Fill(-1);
        foreach (RondoNote composed in composedNotes)
        {
            if (!composed.Sounds || composed.StartBeat >= lengthBeats)
            {
                continue;
            }

            int previousIndex = previousByPitch[composed.NoteNumber];
            if (previousIndex >= 0)
            {
                NoteDefinition previous = notes[previousIndex];
                if (previous.StartBeat >= composed.StartBeat - 1e-9)
                {
                    // Zwei Ringe treffen denselben Klang zur selben Zeit: der stärkere Schlag gilt.
                    previous.Velocity = Math.Max(previous.Velocity, composed.Velocity);
                    continue;
                }

                previous.LengthBeats = Math.Min(previous.LengthBeats, composed.StartBeat - previous.StartBeat);
            }

            previousByPitch[composed.NoteNumber] = notes.Count;
            notes.Add(new NoteDefinition
            {
                StartBeat = composed.StartBeat,
                LengthBeats = Math.Min(composed.LengthBeats, lengthBeats - composed.StartBeat),
                NoteNumber = composed.NoteNumber,
                Velocity = composed.Velocity,
                Repeats = composed.Repeats,
                Glides = composed.Glides,
            });
        }

        return notes;
    }

    /// <summary>Akkord an einer Songstelle.</summary>
    public static RondoChord ChordAt(RondoContext context, double absoluteBeat)
    {
        ArgumentNullException.ThrowIfNull(context);
        int position = chordIndexAt(context.Chords, absoluteBeat);
        return position >= 0 ? context.Chords[position] : tonic(context);
    }

    /// <summary>
    /// Wert des Rings „Bewegung“ an einer Stelle des Musters, 0 … 1. Am Schrittanfang gleitet der Wert weich vom
    /// vorigen Schritt herüber. NaN, wenn das Muster keinen Regler bewegt.
    /// </summary>
    public static double MotionAt(RondoPattern pattern, double patternBeat)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (pattern.MotionTarget.Length == 0 || pattern.Ring(RondoRingKind.Motion) is not RondoRing ring)
        {
            return double.NaN;
        }

        double stepPosition = patternBeat / ring.SafeStepBeats;
        long stepNumber = ring.StepNumberAt(patternBeat);
        double value = ring.StepAt(ring.IndexAt(stepNumber)).Value;
        double progress = Math.Clamp((stepPosition - stepNumber) / 0.35, 0.0, 1.0);
        if (progress >= 1.0)
        {
            return value;
        }

        double previous = ring.StepAt(ring.IndexAt(stepNumber - 1)).Value;
        double eased = progress * progress * (3.0 - (2.0 * progress));
        return previous + ((value - previous) * eased);
    }

    /// <summary>Fester Zufallswert 0 … 1 aus Startwert, Schritt und Verwendungszweck.</summary>
    public static double Dice(int seed, long stepNumber, int salt)
    {
        ulong hash = ((ulong)(uint)seed * 0x9E3779B97F4A7C15UL) ^ ((ulong)stepNumber * 0xC2B2AE3D27D4EB4FUL) ^ ((ulong)(uint)salt * 0x165667B19E3779F9UL);
        hash ^= hash >> 33;
        hash *= 0xFF51AFD7ED558CCDUL;
        hash ^= hash >> 33;
        hash *= 0xC4CEB9FE1A85EC53UL;
        hash ^= hash >> 33;
        return (hash >> 11) * (1.0 / (1UL << 53));
    }

    private static void composeRing(RondoPattern pattern, RondoContext context, RondoRing ring, int ringIndex, double phase, double length, List<RondoNote> notes)
    {
        bool isDrum = ring.Kind == RondoRingKind.Drum;
        double stepBeats = ring.SafeStepBeats;
        int stepCount = ring.ActiveStepCount;
        int salt = isDrum ? (ringIndex + 1) * 16 : 0;
        RondoRing? pitchRing = isDrum ? null : pattern.Ring(RondoRingKind.Pitch);
        RondoRing? strengthRing = isDrum ? null : pattern.Ring(RondoRingKind.Strength);
        RondoRing? lengthRing = isDrum ? null : pattern.Ring(RondoRingKind.Length);
        int voiceCount = isDrum ? 1 : Math.Clamp(pattern.VoiceCount, 1, 4);
        long firstStep = (long)Math.Ceiling((phase / stepBeats) - 1e-6);
        for (long stepNumber = firstStep; ; stepNumber++)
        {
            double patternBeat = stepNumber * stepBeats;
            double clipBeat = patternBeat - phase;
            if (clipBeat >= length - 1e-9)
            {
                return;
            }

            double absoluteBeat = context.ClipStartBeat + clipBeat;
            double density = macroAt(pattern, context, RondoMacro.Density, absoluteBeat);
            double surprise = macroAt(pattern, context, RondoMacro.Surprise, absoluteBeat);
            int stepIndex = ring.IndexAt(stepNumber);
            RondoStep step = ring.StepAt(stepIndex);
            uint ruleMask = matchRules(pattern, context, ring, stepNumber, absoluteBeat);

            // Dichte: unter der Mitte fallen gezeichnete Schläge weg, darüber kommen leise dazu.
            double densityDice = Dice(pattern.Seed, stepIndex, salt + DensitySalt);
            bool isPlaying = step.IsOn;
            bool isAdded = false;
            if (isPlaying && density < 0.5 && stepIndex != 0 && densityDice < (0.5 - density) * 1.7)
            {
                isPlaying = false;
            }
            else if (!isPlaying && density > 0.5 && densityDice < (density - 0.5) * 1.5)
            {
                isPlaying = isAdded = true;
            }

            if (!isPlaying && hasAction(pattern, ruleMask, RondoAction.Fill))
            {
                isPlaying = isAdded = true;
            }

            if (!isPlaying)
            {
                continue;
            }

            RondoOmission omission = RondoOmission.None;
            if (hasAction(pattern, ruleMask, RondoAction.Rest))
            {
                omission = RondoOmission.Rule;
            }
            else if ((!isAdded && step.Chance < 1.0 && Dice(pattern.Seed, stepNumber, salt + StepChanceSalt) >= step.Chance)
                || (stepIndex != 0 && Dice(pattern.Seed, stepNumber, salt + ChanceSalt) < surprise * (isDrum ? 0.25 : 0.4)))
            {
                omission = RondoOmission.Chance;
            }

            double velocity = isDrum
                ? 0.2 + (0.8 * (isAdded ? 0.35 : step.Value))
                : (0.3 + (0.7 * (strengthRing?.StepAtBeat(patternBeat).Value ?? 0.7))) * (isAdded ? SilenceAddedVelocity : 1.0);
            if (hasAction(pattern, ruleMask, RondoAction.Accent))
            {
                velocity = Math.Min(1.0, (velocity * 1.25) + 0.12);
            }

            int repeats = Math.Clamp(isAdded ? 1 : step.Repeats, 1, NoteTiming.MaximumRepeats);
            if (hasAction(pattern, ruleMask, RondoAction.Roll))
            {
                repeats = Math.Max(repeats, 2);
            }
            else if (repeats == 1 && Dice(pattern.Seed, stepNumber, salt + RollSalt) < surprise * 0.12)
            {
                repeats = 2;
            }

            // Schwung: jeder zweite Schritt kommt später.
            double swing = stepBeats <= 0.5 && (stepNumber & 1L) == 1L ? macroAt(pattern, context, RondoMacro.Swing, absoluteBeat) * LargestSwingShare * stepBeats : 0.0;
            double startBeat = clipBeat + swing;
            if (isDrum)
            {
                double hitBeats = repeats > 1 ? stepBeats : Math.Min(DrumHitBeats, stepBeats);
                notes.Add(new RondoNote(stepNumber, ringIndex, startBeat, hitBeats, Math.Clamp(ring.NoteNumber, 0, 127), velocity, repeats, false, omission, ruleMask, 0, 0));
                continue;
            }

            double pitchValue = pitchRing?.StepAtBeat(patternBeat).Value ?? 0.0;
            if (Dice(pattern.Seed, stepNumber, PitchChanceSalt) < surprise * 0.6)
            {
                pitchValue = Math.Clamp(pitchValue + ((Dice(pattern.Seed, stepNumber, PitchAmountSalt) - 0.5) * 0.8), 0.0, 1.0);
            }

            double range = macroAt(pattern, context, RondoMacro.Range, absoluteBeat);
            int toneIndex = hasAction(pattern, ruleMask, RondoAction.RootNote) ? 0 : ToneIndexOf(pattern, pitchValue, range);
            int octaveShift = (hasAction(pattern, ruleMask, RondoAction.OctaveUp) ? 1 : 0) - (hasAction(pattern, ruleMask, RondoAction.OctaveDown) ? 1 : 0);
            double lengthValue = lengthRing?.StepAtBeat(patternBeat).Value ?? 0.4;
            bool isTied = lengthValue >= TiedValue || hasAction(pattern, ruleMask, RondoAction.LongNote);
            double noteBeats = isTied
                ? tiedLength(ring, stepNumber) + (stepBeats * 0.1)
                : stepBeats * (0.3 + (lengthValue * 2.4));
            if (repeats > 1)
            {
                noteBeats = Math.Min(noteBeats, stepBeats * 1.0);
            }

            RondoChord chord = ChordAt(context, absoluteBeat);
            for (int voiceIndex = 0; voiceIndex < voiceCount; voiceIndex++)
            {
                int voiceTone = toneIndex + (voiceIndex * (pattern.ToneSource == RondoToneSource.ScaleTones ? 2 : 1));
                int noteNumber = foldIntoRange(noteFor(pattern, context, chord, voiceTone) + (octaveShift * 12));
                double voiceVelocity = Math.Clamp(velocity * (voiceIndex == 0 ? 1.0 : 0.85), 0.05, 1.0);
                notes.Add(new RondoNote(stepNumber, ringIndex, startBeat, noteBeats, noteNumber, voiceVelocity, repeats, isTied, omission, ruleMask, voiceTone, octaveShift));
            }
        }
    }

    /// <summary>Tonstufe zu einem Wert des Rings „Tonhöhe“ (0 = Grundton).</summary>
    public static int ToneIndexOf(RondoPattern pattern, double pitchValue, double range)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        return (int)Math.Round(Math.Clamp(pitchValue, 0.0, 1.0) * range * (pattern.ToneSource == RondoToneSource.ScaleTones ? 21.0 : 12.0), MidpointRounding.AwayFromZero);
    }

    /// <summary>MIDI-Note einer Tonstufe im Akkord bzw. in der Tonart.</summary>
    public static int NoteFor(RondoPattern pattern, RondoContext context, double absoluteBeat, int toneIndex)
        => foldIntoRange(noteFor(pattern, context, ChordAt(context, absoluteBeat), toneIndex));

    private static int noteFor(RondoPattern pattern, RondoContext context, RondoChord chord, int toneIndex)
    {
        // Grundton höchstens eine halbe Oktave neben der Lage.
        int rootNote = pattern.CenterNote + ((((chord.RootPitchClass - pattern.CenterNote) % 12) + 18) % 12) - 6;
        if (pattern.ToneSource == RondoToneSource.ChordTones || context.ScaleSteps.Count == 0)
        {
            int toneCount = Math.Max(1, chord.Intervals.Count);
            int octave = floorDivide(toneIndex, toneCount);
            return rootNote + (octave * 12) + (chord.Intervals.Count == 0 ? 0 : chord.Intervals[toneIndex - (octave * toneCount)]);
        }

        // Tonleiter ab dem Akkord-Grundton; leiterfremde Grundtöne beginnen beim nächsten Leiterton darunter.
        int rootStep = ((chord.RootPitchClass - context.KeyRootPitchClass) % 12 + 12) % 12;
        int scaleCount = context.ScaleSteps.Count;
        int startDegree = 0;
        for (int degree = 0; degree < scaleCount; degree++)
        {
            if (context.ScaleSteps[degree] <= rootStep)
            {
                startDegree = degree;
            }
        }

        if (toneIndex == 0)
        {
            return rootNote;
        }

        int targetDegree = startDegree + toneIndex;
        int scaleOctave = floorDivide(targetDegree, scaleCount);
        return rootNote - rootStep + (scaleOctave * 12) + context.ScaleSteps[targetDegree - (scaleOctave * scaleCount)];
    }

    // Zu hohe und zu tiefe Töne wandern oktavweise in den spielbaren Bereich – die Tonhöhenklasse bleibt.
    private static int foldIntoRange(int noteNumber)
    {
        while (noteNumber > 120)
        {
            noteNumber -= 12;
        }

        while (noteNumber < 12)
        {
            noteNumber += 12;
        }

        return noteNumber;
    }

    private static int floorDivide(int dividend, int divisor)
    {
        int quotient = dividend / divisor;
        return dividend % divisor < 0 ? quotient - 1 : quotient;
    }

    private static double macroAt(RondoPattern pattern, RondoContext context, RondoMacro macro, double absoluteBeat)
    {
        double value = context.AutomatedMacro?.Invoke(macro, absoluteBeat) ?? double.NaN;
        return Math.Clamp(double.IsNaN(value) ? pattern.MacroValue(macro) : value, 0.0, 1.0);
    }

    // Gebundener Ton: bis zum nächsten gezeichneten Schlag, höchstens eine Runde.
    private static double tiedLength(RondoRing ring, long stepNumber)
    {
        int count = ring.ActiveStepCount;
        for (int offset = 1; offset <= count; offset++)
        {
            if (ring.StepAt(ring.IndexAt(stepNumber + offset)).IsOn)
            {
                return offset * ring.SafeStepBeats;
            }
        }

        return count * ring.SafeStepBeats;
    }

    private static bool hasAction(RondoPattern pattern, uint ruleMask, RondoAction action)
    {
        for (int ruleIndex = 0; ruleMask != 0; ruleIndex++, ruleMask >>= 1)
        {
            if ((ruleMask & 1u) != 0 && pattern.Rules[ruleIndex].Action == action)
            {
                return true;
            }
        }

        return false;
    }

    private static uint matchRules(RondoPattern pattern, RondoContext context, RondoRing ring, long stepNumber, double absoluteBeat)
    {
        uint mask = 0;
        int ruleCount = Math.Min(pattern.Rules.Count, RondoPattern.MaximumRuleCount);
        for (int ruleIndex = 0; ruleIndex < ruleCount; ruleIndex++)
        {
            RondoRule rule = pattern.Rules[ruleIndex];
            if (rule.IsEnabled && matchesRule(rule, ruleIndex, context, ring, stepNumber, absoluteBeat, pattern))
            {
                mask |= 1u << ruleIndex;
            }
        }

        return mask;
    }

    private static bool matchesRule(RondoRule rule, int ruleIndex, RondoContext context, RondoRing ring, long stepNumber, double absoluteBeat, RondoPattern pattern)
    {
        double stepBeats = ring.SafeStepBeats;
        switch (rule.Condition)
        {
            case RondoCondition.EveryNthPass:
            {
                // Das letzte Viertel des n-ten Durchlaufs.
                double passBeats = pattern.PassBeats();
                double patternBeat = (stepNumber * stepBeats) + 1e-9;
                double passNumber = Math.Floor(patternBeat / passBeats);
                int interval = Math.Clamp(rule.PassInterval, 2, 16);
                return passNumber >= 0 && (long)passNumber % interval == interval - 1 && patternBeat - (passNumber * passBeats) >= passBeats * 0.75;
            }

            case RondoCondition.AfterRest:
                return !ring.StepAt(ring.IndexAt(stepNumber - 1)).IsOn && !ring.StepAt(ring.IndexAt(stepNumber - 2)).IsOn;

            case RondoCondition.SourcePlays:
                return ruleIndex < context.RuleSources.Count && context.RuleSources[ruleIndex] is RondoListenSource playing && playing.Sounds(absoluteBeat - 1e-3, absoluteBeat + (stepBeats * 0.9));

            case RondoCondition.SourceSilent:
                return ruleIndex < context.RuleSources.Count && context.RuleSources[ruleIndex] is RondoListenSource silent && !silent.Sounds(absoluteBeat - 1e-3, absoluteBeat + (stepBeats * 0.9));

            case RondoCondition.NewChord:
            {
                int position = chordIndexAt(context.Chords, absoluteBeat);
                return position >= 0 && absoluteBeat - context.Chords[position].StartBeat < stepBeats - 1e-6
                    && (position == 0 || !isSameChord(context.Chords[position - 1], context.Chords[position]));
            }

            default:
                return absoluteBeat - barStartBefore(context, absoluteBeat) < stepBeats - 1e-6;
        }
    }

    private static bool isSameChord(RondoChord first, RondoChord second)
        => first.RootPitchClass == second.RootPitchClass && first.Intervals.SequenceEqual(second.Intervals);

    private static double barStartBefore(RondoContext context, double absoluteBeat)
    {
        IReadOnlyList<double> barStarts = context.BarStarts;
        int low = 0;
        int high = barStarts.Count;
        while (low < high)
        {
            int middle = (low + high) >> 1;
            if (barStarts[middle] <= absoluteBeat + 1e-6)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low > 0 ? barStarts[low - 1] : Math.Floor((absoluteBeat + 1e-6) / 4.0) * 4.0;
    }

    private static int chordIndexAt(IReadOnlyList<RondoChord> chords, double absoluteBeat)
    {
        int low = 0;
        int high = chords.Count;
        while (low < high)
        {
            int middle = (low + high) >> 1;
            if (chords[middle].StartBeat <= absoluteBeat + 1e-6)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low - 1;
    }

    // Ohne Akkorde: Dreiklang auf dem Grundton der Tonart.
    private static RondoChord tonic(RondoContext context)
        => new(0.0, context.KeyRootPitchClass, context.ScaleSteps.Contains(3) ? MinorTriad : MajorTriad);

    private static readonly int[] MajorTriad = [0, 4, 7];
    private static readonly int[] MinorTriad = [0, 3, 7];
}
