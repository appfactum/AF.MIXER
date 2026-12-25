using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Bewegung eines Schnellreglers durch einen Rondo-Clip (unveränderliche Kopie für den Steuer-Thread).</summary>
/// <param name="StartBeat">Beginn des Clips.</param>
/// <param name="EndBeat">Ende des Clips.</param>
/// <param name="Pattern">Kopie des Musters.</param>
internal sealed record RondoMotionSpan(double StartBeat, double EndBeat, RondoPattern Pattern);

/// <summary>AF Rondo in der Engine: Ring „Bewegung“ auf Schnellreglern und das Spiel mit gehaltenen Tasten.</summary>
public sealed partial class PlaybackEngine
{
    private const double LiveSequenceBeats = 64.0;

    /// <summary>
    /// Übernimmt Muster, die Schnellregler bewegen. Nach jeder Änderung an den Rondo-Clips einer Spur aufrufen (UI-Thread).
    /// </summary>
    public void RefreshRondoMotion(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        RondoMotionSpan[] spans = [.. track.Definition.Clips
            .Where(clip => clip.Rondo is { Pattern.MotionTarget.Length: > 0 })
            .Select(clip => new RondoMotionSpan(clip.StartBeat, clip.StartBeat + clip.LengthBeats, clip.Rondo!.Pattern.Clone()))];
        string[] targets = [.. motionTargets(track.Definition).Order(StringComparer.Ordinal)];
        bool hasOtherTargets = !targets.SequenceEqual(track.RondoMotionTargets, StringComparer.Ordinal);
        track.RondoMotions = spans;
        track.RondoMotionTargets = targets;
        if (hasOtherTargets)
        {
            RefreshAutomation();
        }
    }

    /// <summary>Übernimmt das Muster für das Spiel mit gehaltenen Tasten (<see cref="TrackDefinition.LiveRondo"/>).</summary>
    public void RefreshLiveRondo(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        track.InstrumentNode.LiveSequence = track.Definition.LiveRondo is RondoPattern pattern ? CreateLiveSequence(pattern, Project) : null;
    }

    /// <summary>Rechnet ein Muster in eine Sequenz um, deren Töne erst die gehaltenen Tasten bestimmen.</summary>
    public static LiveSequence CreateLiveSequence(RondoPattern pattern, ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(project);
        RondoPattern live = pattern.Clone();
        live.PhaseBeats = 0.0;
        int[] scaleSteps = project.KeyIsMinor ? [0, 2, 3, 5, 7, 8, 10] : [0, 2, 4, 5, 7, 9, 11];
        int scaleMask = 0;
        foreach (int scaleStep in scaleSteps)
        {
            scaleMask |= 1 << ((project.KeyRootPitchClass + scaleStep) % 12);
        }

        // Ganze Durchläufe, damit die Schleife ohne Sprung schließt; dabei mindestens vier, für „jeden 4. Durchlauf“.
        double passBeats = live.PassBeats();
        double lengthBeats = passBeats * Math.Max(4.0, Math.Floor(LiveSequenceBeats / passBeats));
        List<LiveSequenceStep> steps = [];
        foreach (RondoNote note in RondoComposer.Compose(live, new RondoContext { KeyRootPitchClass = project.KeyRootPitchClass, ScaleSteps = scaleSteps }, lengthBeats))
        {
            if (!note.Sounds)
            {
                continue;
            }

            int fixedNote = live.IsDrums ? note.NoteNumber : -1;
            double repeatBeats = note.LengthBeats / note.Repeats;
            for (int repeatIndex = 0; repeatIndex < note.Repeats; repeatIndex++)
            {
                steps.Add(new LiveSequenceStep(note.StartBeat + (repeatIndex * repeatBeats), note.Repeats > 1 ? repeatBeats * 0.9 : note.LengthBeats, note.ToneIndex, note.OctaveShift, (float)note.Velocity, fixedNote));
            }
        }

        return new LiveSequence(steps, lengthBeats, scaleMask, live.ToneSource == RondoToneSource.ScaleTones);
    }

    // Wert des Rings „Bewegung“ für einen Schnellregler an der Songstelle oder im laufenden Launcher-Clip; NaN = keiner.
    private double rondoMotionAt(TrackRuntime track, string macroIdentifier, double beat, out double depth)
    {
        depth = 0.0;
        if (track.Launcher.ActiveClip is { } launcherClip)
        {
            if (launcherClip.Rondo?.Pattern is not RondoPattern launched || launched.MotionTarget != macroIdentifier)
            {
                return double.NaN;
            }

            depth = launched.MotionDepth;
            return RondoComposer.MotionAt(launched, launched.PhaseBeats + (track.Launcher.Progress(PositionSamples, SamplesPerBeat) * launcherClip.LengthBeats));
        }

        foreach (RondoMotionSpan span in track.RondoMotions)
        {
            if (beat >= span.StartBeat && beat < span.EndBeat && span.Pattern.MotionTarget == macroIdentifier)
            {
                depth = span.Pattern.MotionDepth;
                return RondoComposer.MotionAt(span.Pattern, span.Pattern.PhaseBeats + beat - span.StartBeat);
            }
        }

        return double.NaN;
    }

    // Verschiebt einen Reglerwert um einen Anteil seines Reglerwegs (Frequenzen also in gleichen Tonschritten).
    private static double shiftByMotion(EffectParameterInfo info, double value, double share)
        => info.FromNormalized(Math.Clamp(info.ToNormalized(value) + share, 0.0, 1.0));

    private static HashSet<string> motionTargets(TrackDefinition definition)
    {
        HashSet<string> targets = new(StringComparer.Ordinal);
        foreach (MidiClipDefinition clip in definition.Clips.Concat(definition.LauncherSlots.Select(slot => slot.Clip)))
        {
            if (clip.Rondo?.Pattern is { MotionTarget.Length: > 0 } pattern && pattern.Ring(RondoRingKind.Motion) is not null)
            {
                targets.Add(pattern.MotionTarget);
            }
        }

        return targets;
    }
}
