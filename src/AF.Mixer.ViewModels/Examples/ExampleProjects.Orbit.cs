using AF.Mixer.Model;
using AF.Mixer.ViewModels.Rondo;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Umlaufbahnen“: ein ruhiges elektronisches Stück, dessen Bewegung aus AF Rondo kommt – eine eigene Komposition. Nur die
/// Akkordfläche ist ausgeschrieben; Zupfklang, Glocken, Bass und Schlagzeug rechnen ihre Noten aus Ringen. Der Bass macht
/// der Kick Platz, die Glocken folgen den Akkorden, und die Automation von „Dichte“ führt durch das Stück.
/// </summary>
public static partial class ExampleProjects
{
    // ── Elektronisch: „Umlaufbahnen“ (a-Moll, 112 BPM) ───────────────────────────────────────────────────────────────
    private static ProjectDocument CreateOrbit(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 112, keyRoot: 9, isMinor: true);
        builder.Section("intro", "Am F C G Am F C G");
        builder.Section("verse", "Am F C G Am F Dm G");
        builder.Section("prechorus", "Dm F Am G");
        builder.Section("chorus", "F G Am C F G Am Am");
        builder.Section("breakdown", "Dm Am F C Dm Am F G");
        builder.Section("chorus", "F G Am C F G Am Am");
        builder.Section("outro", "F G Am Am");
        double verse = builder.SectionStart(1);
        double prechorus = builder.SectionStart(2);
        double chorus = builder.SectionStart(3);
        double breakdown = builder.SectionStart(4);
        double finalChorus = builder.SectionStart(5);
        double outro = builder.SectionStart(6);
        double end = builder.SongLengthBeats;

        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Poly, "poly.ju60-air-pad", "track-teal", -10.0, 60, ChordPattern.Sustain);
        pad.SendLevels = [0.3, 0.0];

        // Schlagzeug zuerst: Darauf hört der Bass.
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.techno-minimal", "track-grey", -11.5);
        RondoPattern groove = RondoPresets.Find("techno")!.Create();
        groove.Swing = 0.18;
        groove.Rules.Add(new RondoRule { Condition = RondoCondition.EveryNthPass, PassInterval = 4, Action = RondoAction.Roll });
        addRondo(drums, text("Rondo_Preset_techno"), groove, verse + 16, breakdown);
        addRondo(drums, text("Rondo_Preset_techno"), groove, finalChorus, outro + 8);

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Wavetable, "wave.sub-foundation", "track-green", -5.5);
        RondoPattern bassLine = RondoPresets.Find("pulse")!.Create();
        bassLine.Range = 0.25;
        bassLine.Rules.Add(new RondoRule { Condition = RondoCondition.SourcePlays, SourceTrackIdentifier = drums.Identifier, SourceNoteNumber = 36, Action = RondoAction.Rest });
        addRondo(bass, text("Rondo_Preset_pulse"), bassLine, prechorus, breakdown);
        addRondo(bass, text("Rondo_Preset_pulse"), bassLine, finalChorus, outro + 8);

        // Zupfklang: elf Schritte gegen sieben Tonhöhen; „Dichte“ und „Umfang“ wachsen bis zum Refrain.
        TrackDefinition pluck = builder.Melody("Example_Track_Pluck", InstrumentKind.Supersaw, "saw.pluck.soft", "track-amber", -9.5);
        pluck.SendLevels = [0.25, 0.35];
        RondoPattern orbit = RondoPresets.Find("eleven")!.Create();
        orbit.CenterNote = 57;
        orbit.Swing = 0.12;
        orbit.MotionTarget = "cutoff";
        orbit.MotionDepth = 0.25;
        orbit.Rules.Add(new RondoRule { Condition = RondoCondition.NewChord, Action = RondoAction.RootNote });
        addRondo(pluck, text("Rondo_Preset_eleven"), orbit, 0, end - 4);
        automateRondo(pluck, RondoMacro.Density, (0, 0.2), (verse, 0.5), (chorus - 0.1, 0.62), (chorus, 0.75), (breakdown - 0.1, 0.75), (breakdown, 0.3), (finalChorus - 0.1, 0.62), (finalChorus, 0.78), (outro, 0.5), (end, 0.1));
        automateRondo(pluck, RondoMacro.Range, (0, 0.3), (prechorus, 0.35), (chorus, 0.45), (breakdown, 0.3), (finalChorus, 0.45), (end, 0.25));

        // Glocken: lange, leise Töne im Achtelraster; im Refrain betont jeder zweite Durchlauf seinen Schluss.
        TrackDefinition bells = builder.Melody("Example_Track_Bells", InstrumentKind.FmSynth, "fm.marimba", "track-violet", -7.0);
        bells.SendLevels = [0.5, 0.3];
        RondoPattern lantern = RondoPresets.Find("lantern")!.Create();
        lantern.CenterNote = 62;
        lantern.Range = 0.42;
        lantern.Surprise = 0.25;
        lantern.Seed = 23;
        addRondo(bells, text("Rondo_Preset_lantern"), lantern, 16, chorus);
        RondoPattern accented = lantern.Clone();
        accented.Rules.Add(new RondoRule { Condition = RondoCondition.EveryNthPass, PassInterval = 2, Action = RondoAction.Accent });
        addRondo(bells, text("Rondo_Preset_lantern"), accented, chorus, end - 4);

        // Zweite Stimme aus gehaltenen Akkorden im Refrain.
        TrackDefinition strings = builder.Melody("Example_Track_Strings", InstrumentKind.Swarm, "swarm.great-strings", "track-blue", -12.0);
        RondoPattern swell = RondoPresets.Find("swell")!.Create();
        swell.CenterNote = 57;
        addRondo(strings, text("Rondo_Preset_swell"), swell, chorus, breakdown);
        addRondo(strings, text("Rondo_Preset_swell"), swell, finalChorus, end);

        ProjectDocument project = builder.Finish();
        new RondoConductor(() => project, () => null, () => []).Update();
        return project;
    }

    private static void addRondo(TrackDefinition track, string name, RondoPattern pattern, double startBeat, double endBeat)
    {
        RondoContent content = new() { Pattern = pattern.Clone() };
        content.KeepCurrent();
        track.Clips.Add(new MidiClipDefinition { Name = name, StartBeat = startBeat, LengthBeats = endBeat - startBeat, Rondo = content });
    }

    private static void automateRondo(TrackDefinition track, RondoMacro macro, params (double Beat, double Value)[] points)
        => track.AutomationLanes.Add(new AutomationLaneDefinition
        {
            TargetKey = RoutingKeys.RondoMacro(macro),
            Points = [.. points.Select(point => new AutomationPoint { Beat = point.Beat, Value = point.Value })],
        });
}
