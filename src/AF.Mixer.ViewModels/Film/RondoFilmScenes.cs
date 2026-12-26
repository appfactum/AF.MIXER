using AF.Mixer.Model;
using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels.Rondo;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Fünfter Film: der Ring-Sequenzer AF Rondo.</summary>
public sealed class RondoFilmScenes(MainViewModel main, IFilmAudio audio)
{
    private const double Tempo = 112.0;

    private RondoViewModel Rondo => main.Rondo;

    /// <summary>Bereitet eine Szene vor.</summary>
    public FilmScript Create(string name)
    {
        main.Complexity.SetAll(ComplexityLevel.Expert);
        main.IsBrowserVisible = false;
        main.VirtualKeyboard.IsShown = false;
        main.ActiveView = WorkspaceView.Arrangement;
        FilmPointer.Grab = null;
        FilmPointer.Focus = null;
        FilmPointer.Drag = null;
        FilmPointer.Menu = null;
        FilmPointer.IsPressed = false;
        FilmPointer.Zoom = 1.0;
        return name switch
        {
            "r_open" => open(),
            "r_rings" => rings(),
            "r_chords" => chords(),
            "r_knobs" => knobs(),
            "r_drums" => drums(),
            "r_rules" => rules(),
            "r_vary" => vary(),
            "r_motion" => motion(),
            "r_song" => song(),
            _ => outro(),
        };
    }

    // ===== 1 Aus einem Ring werden fünf =====

    private FilmScript open()
    {
        RondoTour tour = new(main, audio, "Rings", Tempo, "Am F C G");
        RondoPattern full = pluckPattern();
        RondoPattern first = full.Clone();
        first.Rings.RemoveRange(1, first.Rings.Count - 1);
        RondoTour.Rings(tour.Track("Pluck", InstrumentKind.Supersaw, "saw.pluck.soft", -6.0, "track-amber", 0.3), first, 0, 48);
        tour.Pad("poly.ju60-air-pad", InstrumentKind.Poly, -9.0, 0, 48).AutomationLanes.Add(volume((0, 0.35), (16, 0.45), (24, 0.75)));
        tour.Bass("wave.sub-foundation", InstrumentKind.Wavetable, -7.0, 24, 48, 0, 1.5, 3);
        beat(tour, "techno", "pads.techno-minimal", -12.0, 24, 48);
        tour.Say(40, string.Empty, string.Empty);
        for (int ringIndex = 1; ringIndex < full.Rings.Count; ringIndex++)
        {
            RondoRing next = full.Rings[ringIndex];
            tour.Do(ringIndex == 1 ? 7.9 : 13.9 + (ringIndex * 1.0), "Ring", () => Rondo.edit(pattern => pattern.Rings.Add(next.Clone()), "Edit_RondoRing"));
        }

        return tour.Build("Pluck");
    }

    // ===== 2 Ein Muster von Hand =====

    private FilmScript rings()
    {
        RondoTour tour = new(main, audio, "By Hand", Tempo, "Am F C G");
        RondoPattern pattern = pluckPattern();
        fill(pattern.Rings[0], 16, 0.0);
        fill(pattern.Rings[1], 8, 0.0);
        fill(pattern.Rings[2], 5, 0.7);
        fill(pattern.Rings[3], 4, 0.3);
        RondoTour.Rings(tour.Track("Pluck", InstrumentKind.Supersaw, "saw.pluck.soft", -5.0, "track-amber", 0.3), pattern, 0, 100);
        tour.Pad("poly.ju60-air-pad", InstrumentKind.Poly, -14.0, 0, 100);
        tour.Bass("wave.sub-foundation", InstrumentKind.Wavetable, -9.0, 16, 100, 0, 2.5);
        beat(tour, "half", "pads.techno-minimal", -14.0, 36, 100);

        tour.Say(16, "Draw the rhythm", "Click the steps you want to hear, the song keeps playing");
        tour.Camera(0.5, "stage", 1.45);
        tour.Click(2.5, 0, 0);
        tour.Click(4.25, 0, 3);
        tour.Click(6.0, 0, 6);
        tour.Click(7.75, 0, 10);
        tour.Click(9.5, 0, 12);
        tour.Click(11.25, 0, 14);
        tour.Say(20, "Shape the melody", "Drag along a ring, every step snaps to a note of the chord");
        tour.Sweep(2.5, 7.5, 1, 0.0, 0.35, 0.7, 0.5, 0.85, 0.6, 0.35, 0.15);
        tour.Sweep(12.0, 16.5, 1, 0.5, 0.8, 0.35, 1.0, 0.65, 0.85, 0.5, 0.0);
        tour.Say(20, "Every ring has its own length", "Seven pitches against sixteen steps: the melody shifts on every pass");
        tour.Camera(0.3, "rings", 1.6);
        tour.Press(4.0, () => RondoTour.Named(tour.Text("Rondo_FewerSteps"), Rondo.Rings[1]), () => Rondo.Rings[1].FewerStepsCommand.Execute(null));
        tour.Camera(7.0, "stage", 1.45);
        tour.Point(7.0, () => null);
        tour.Say(16, "Strength and length", "One ring sets the accents, another makes notes short or long");
        tour.Sweep(2.5, 5.5, 2, 1.0, 0.4, 0.75, 0.35, 0.9);
        tour.Sweep(9.0, 12.0, 3, 0.2, 0.75, 0.25, 0.9);
        tour.Say(16, "Circles or rows", "Unroll the rings whenever lanes are easier to read");
        tour.Camera(0.2, "all", 1.0);
        tour.Press(2.5, () => RondoTour.Named(tour.Text("Rondo_Unroll")), () => Rondo.IsUnrolled = true);
        tour.Sweep(7.0, 10.5, 1, 0.0, 0.35, 0.65, 1.0, 0.65, 0.35, 0.5);
        tour.Press(13.0, () => RondoTour.Named(tour.Text("Rondo_Roll")), () => Rondo.IsUnrolled = false);
        return tour.Build("Pluck");
    }

    // ===== 3 Akkorde =====

    private FilmScript chords()
    {
        RondoTour tour = new(main, audio, "In Key", Tempo, "F G Em Am");
        RondoPattern pattern = RondoPresets.Find("firefly")!.Create();
        pattern.CenterNote = 60;
        pattern.Range = 0.4;
        pattern.Progression = [6, 7, 5, 1];
        RondoTour.Rings(tour.Track("Electric Piano", InstrumentKind.Keys, "keys.chorus-tine", -4.0, "track-amber", 0.25), pattern, 0, 64);
        tour.Pad("poly.obx-warm-strings", InstrumentKind.Poly, -15.0, 0, 16);
        tour.Bass("mono.round-bass", InstrumentKind.MonoSynth, -10.0, 0, 16, 0, 1.5, 2.5);
        beat(tour, "boombap", "pads.hiphop-lofi-study", -13.0, 0, 64);

        tour.Say(12, "Always in key", "Rondo reads the chords of your song and picks its notes from them");
        tour.Camera(1.0, "chords", 1.7);
        tour.Say(22, "Or write your own progression", "Click a chord and pick another one from the key");
        tour.Press(3.0, () => RondoTour.Named(tour.Text("Rondo_ChordsOwn")), () => Rondo.UsesOwnChords = true);
        tour.Menu(8.0, () => new FilmFocus(Rondo.Chords[1]), () => Rondo.Chords[1].Menu, 3, 3.0);
        tour.Menu(14.5, () => new FilmFocus(Rondo.Chords[2]), () => Rondo.Chords[2].Menu, 2, 3.0);
        tour.Say(22, "Up to four voices", "One pattern plays whole chords, as high or low as you like");
        tour.Camera(0.2, "voices", 1.7);
        tour.Menu(3.0, () => RondoTour.Named(Rondo.VoicesText), () => Rondo.VoicesMenu, 2, 2.6);
        tour.Press(10.0, () => RondoTour.Named(tour.Text("Rondo_OctaveDown")), () => Rondo.OctaveDownCommand.Execute(null));
        tour.Camera(12.0, "all", 1.0);
        tour.Point(12.0, () => null);
        return tour.Build("Electric Piano");
    }

    // ===== 4 Vier große Regler =====

    private FilmScript knobs()
    {
        RondoTour tour = new(main, audio, "Four Knobs", Tempo, "Am C G F");
        RondoPattern pattern = RondoPresets.Find("eleven")!.Create();
        pattern.CenterNote = 57;
        RondoTour.Rings(tour.Track("Marimba", InstrumentKind.FmSynth, "fm.marimba", -3.0, "track-violet", 0.35), pattern, 0, 60);
        tour.Pad("poly.p5-soft-pad", InstrumentKind.Poly, -13.0, 0, 60);
        tour.Bass("mono.round-bass", InstrumentKind.MonoSynth, -10.0, 0, 60, 0, 1.5, 3);
        beat(tour, "house", "pads.house-deep", -15.0, 0, 60);
        tour.Say(14, "Density", "From a few notes to every single step");
        tour.Camera(0.5, "knobs", 1.45);
        tour.Turn(2.5, 12.5, RondoMacro.Density, 0.5, 0.12, 1.0, 0.55);
        tour.Say(12, "Range", "From one repeated note to wide leaps");
        tour.Turn(1.8, 10.5, RondoMacro.Range, 0.5, 0.03, 0.8, 0.45);
        tour.Say(12, "Surprise", "Lets the pattern wander, and still plays the same way every time");
        tour.Turn(1.8, 9.0, RondoMacro.Surprise, 0.0, 0.85, 0.35);
        tour.Say(10, "Swing", "Leans the off-beats back");
        tour.Turn(1.8, 6.0, RondoMacro.Swing, 0.0, 0.6);
        return tour.Build("Marimba");
    }

    // ===== 5 Schlagzeug =====

    private FilmScript drums()
    {
        RondoTour tour = new(main, audio, "Drum Rings", Tempo, "Am F C G");
        RondoTour.Rings(tour.Track("Drums", InstrumentKind.Pads, "pads.house-deep", -8.0, "track-red", 0.08), RondoPresets.Find("house")!.Create(), 0, 60);
        tour.Pad("saw.pump.chords", InstrumentKind.Supersaw, -15.0, 16, 60);
        tour.Bass("mono.rubber-bass", InstrumentKind.MonoSynth, -10.0, 16, 60, 0, 0.75, 1.5, 2.5, 3.25);
        tour.Say(16, "Drums, too", "One ring for every sound, tall bars hit harder");
        tour.Camera(1.0, "stage", 1.35);
        tour.Say(16, "Add a sound", "Up to eight rings in one pattern");
        tour.Camera(0.2, "all", 1.0);
        tour.Press(2.5, () => RondoTour.Named(tour.Text("Rondo_AddDrum")), () => Rondo.AddDrumRingCommand.Execute(null));
        tour.Camera(3.5, "stage", 1.45);
        tour.Click(5.5, 4, 3, 0.75);
        tour.Click(7.25, 4, 6, 0.6);
        tour.Click(9.0, 4, 10, 0.9);
        tour.Say(16, "Let it drift", "Eleven steps against sixteen, and the groove keeps moving");
        tour.Camera(0.2, "drumrings", 1.5);
        for (int press = 0; press < 5; press++)
        {
            double offset = 2.5 + (press * 0.75);
            tour.Press(offset, () => RondoTour.Named(tour.Text("Rondo_FewerSteps"), Rondo.Rings[4]), () => Rondo.Rings[4].FewerStepsCommand.Execute(null));
        }

        tour.Camera(7.5, "stage", 1.35);
        tour.Point(7.5, () => null);
        return tour.Build("Drums");
    }

    // ===== 6 Regeln =====

    private FilmScript rules()
    {
        RondoTour tour = new(main, audio, "House Rules", Tempo, "Dm Am F G");
        TrackDefinition kit = tour.Track("Drums", InstrumentKind.Pads, "pads.house-deep", -11.0, "track-red", 0.08);
        RondoPattern groove = RondoPresets.Find("house")!.Create();
        groove.Rules.Add(new RondoRule { Condition = RondoCondition.EveryNthPass, PassInterval = 2, Action = RondoAction.Roll });
        RondoTour.Rings(kit, groove, 0, 64);
        RondoPattern line = RondoPresets.Find("pulse")!.Create();
        line.Range = 0.3;
        line.Rules.Add(new RondoRule { IsEnabled = false, Condition = RondoCondition.SourcePlays, SourceTrackIdentifier = kit.Identifier, SourceNoteNumber = 36, Action = RondoAction.Rest });
        RondoTour.Rings(tour.Track("Bass", InstrumentKind.MonoSynth, "mono.round-bass", -5.0, "track-green", 0.0), line, 0, 64);
        tour.Pad("poly.ju60-strings", InstrumentKind.Poly, -14.0, 0, 64);
        tour.Say(22, "Rules in plain words", "While the kick plays, the bass makes room");
        tour.Camera(1.0, "rules", 1.6);
        tour.Press(8.0, () => RondoTour.Named(tour.Text("Rondo_RuleEnabled"), Rondo.Rules[0]), () => Rondo.Rules[0].IsEnabled = true);
        tour.Point(10.5, () => null);
        tour.Say(20, "Build your own", "Pick a condition, then pick what should happen");
        tour.Press(2.0, () => RondoTour.Named(tour.Text("Rondo_AddRule")), () => Rondo.AddRuleCommand.Execute(null));
        tour.Menu(5.5, () => RondoTour.Named(Rondo.Rules[1].ConditionText, Rondo.Rules[1]), () => Rondo.Rules[1].ConditionMenu, 5, 2.6);
        tour.Menu(11.0, () => RondoTour.Named(Rondo.Rules[1].ActionText, Rondo.Rules[1]), () => Rondo.Rules[1].ActionMenu, 2, 2.6);
        tour.Say(14, "Drums follow rules, too", "Here, every second pass ends with a roll");
        tour.Target(0.0, "rondo", "Drums");
        tour.Camera(0.0, "all", 1.0);
        return tour.Build("Bass");
    }

    // ===== 7 Variationen und Stammbaum =====

    private FilmScript vary()
    {
        RondoTour tour = new(main, audio, "Family Tree", Tempo, "F C G Am");
        RondoPattern pattern = RondoPresets.Find("firefly")!.Create();
        pattern.CenterNote = 57;
        RondoTour.Rings(tour.Track("Harp", InstrumentKind.Wavetable, "wave.harp", -3.0, "track-blue", 0.4), pattern, 0, 76);
        tour.Pad("poly.obx-warm-strings", InstrumentKind.Poly, -13.0, 0, 76);
        tour.Bass("wave.sub-foundation", InstrumentKind.Wavetable, -8.0, 0, 76, 0, 2.5);
        beat(tour, "techno", "pads.techno-minimal", -15.0, 24, 76);
        tour.Say(24, "Six suggestions", "Click one and it takes over on the next bar, without a gap");
        tour.Camera(1.0, "variations", 1.7);
        variation(tour, 5.0, 1);
        tour.Camera(7.5, "all", 1.0);
        tour.Camera(11.5, "variations", 1.7);
        variation(tour, 13.5, 4);
        tour.Camera(15.8, "all", 1.0);
        tour.Say(18, "From similar to wild", "You decide how far the suggestions may go");
        tour.Camera(0.2, "variations", 1.7);
        tour.Point(1.0, () => RondoTour.Named(tour.Text("Rondo_Distance"), null, share(Rondo.VariationDistance)));
        tour.Do(2.4, "Greifen", () => FilmPointer.IsPressed = true);
        tour.Glide(2.5, 6.0, part =>
        {
            Rondo.VariationDistance = Math.Round(InstrumentTour.Mix(0.3, 0.95, InstrumentTour.Ease(part)), 2);
            FilmPointer.Focus = RondoTour.Named(tour.Text("Rondo_Distance"), null, share(Rondo.VariationDistance));
        });
        tour.Do(6.2, "Loslassen", () => FilmPointer.IsPressed = false);
        variation(tour, 9.0, 2);
        tour.Camera(11.5, "all", 1.0);
        tour.Say(10, "Hold a ring", "What you like stays, no suggestion will touch it");
        tour.Camera(0.2, "rings", 1.6);
        tour.Press(3.0, () => RondoTour.Named(tour.Text("Rondo_Hold"), Rondo.Rings[0]), () => Rondo.Rings[0].IsHeld = true);
        tour.Say(16, "The family tree", "Earlier versions stay within reach, one click brings them back");
        tour.Camera(0.2, "tree", 1.7);
        tour.Press(4.0, () => new FilmFocus(Rondo.TreeNodes[0]), () => Rondo.TreeNodes[0].ReturnCommand.Execute(null));
        tour.Press(10.0, () => new FilmFocus(Rondo.TreeNodes[2]), () => Rondo.TreeNodes[2].ReturnCommand.Execute(null));
        return tour.Build("Harp");

        static double share(double distance) => 0.04 + ((distance - 0.05) / 0.95 * 0.92);
    }

    private void variation(RondoTour tour, double offset, int index)
        => tour.Press(offset, () => new FilmFocus(Rondo.Variations[index]), () => Rondo.ChooseVariation(Rondo.Variations[index]));

    // ===== 8 Bewegung und Einfangen =====

    private FilmScript motion()
    {
        RondoTour tour = new(main, audio, "In Motion", Tempo, "Am G F G");
        RondoPattern pattern = RondoPresets.Find("clockwork")!.Create();
        pattern.CenterNote = 55;
        pattern.MotionDepth = 0.4;
        pattern.Rings[4].StepBeats = 0.5;
        RondoTour.Rings(tour.Track("Pluck", InstrumentKind.Supersaw, "saw.pluck.soft", -5.0, "track-amber", 0.25), pattern, 0, 56);
        TrackDefinition pad = tour.Pad("poly.ju60-air-pad", InstrumentKind.Poly, -11.0, 0, 72);
        pad.Clips.Add(new MidiClipDefinition { StartBeat = 80.0, LengthBeats = 1.0 });
        tour.Bass("wave.sub-foundation", InstrumentKind.Wavetable, -8.0, 0, 72, 0, 1.5, 3);
        beat(tour, "techno", "pads.techno-minimal", -13.0, 8, 72);
        RondoMotionTargetViewModel cutoff() => Rondo.MotionTargets.First(target => target.Identifier == "cutoff");
        tour.Say(28, "The fifth ring moves the sound", "Drag it onto a knob of the instrument");
        tour.Camera(1.0, "motion", 1.6);
        tour.Point(2.5, () => new FilmFocus(null, "MotionHandle"));
        tour.Do(5.0, "Greifen", () => FilmPointer.IsPressed = true);
        tour.Glide(5.2, 8.0, part => FilmPointer.Focus = new FilmFocus(cutoff(), "MotionDrag", InstrumentTour.Ease(part)));
        tour.Do(8.4, "Ablegen", () =>
        {
            FilmPointer.IsPressed = false;
            cutoff().Drop();
        });
        tour.Point(12.0, () => RondoTour.Named(tour.Text("Rondo_MotionDepth"), null, Rondo.MotionDepth));
        tour.Do(13.6, "Greifen", () => FilmPointer.IsPressed = true);
        tour.Glide(13.8, 18.0, part =>
        {
            Rondo.MotionDepth = InstrumentTour.Mix(0.4, 0.95, InstrumentTour.Ease(part));
            FilmPointer.Focus = RondoTour.Named(tour.Text("Rondo_MotionDepth"), null, Rondo.MotionDepth);
        });
        tour.Do(18.2, "Loslassen", () => FilmPointer.IsPressed = false);
        tour.Camera(19.0, "stage", 1.45);
        tour.Sweep(21.0, 25.0, 4, 0.1, 0.3, 0.55, 0.85, 1.0, 0.7, 0.4, 0.15);
        tour.Say(24, "Catch what you just heard", "The last four bars become an ordinary note clip");
        tour.Camera(0.2, "all", 1.0);
        tour.Press(5.0, () => RondoTour.Named(tour.Text("Rondo_Catch")), () => Rondo.CatchCommand.Execute(null));
        tour.Point(7.5, () => null);
        tour.Target(12.0, "main");
        return tour.Build("Pluck");
    }

    // ===== 9 Ein ganzes Stück =====

    private FilmScript song()
    {
        main.OpenExampleProject(ExampleProjectKind.Orbit);
        string named(InstrumentKind kind) => main.Tracks.First(track => track.InstrumentKind == kind).Name;
        RondoTour tour = new(main, audio, "Orbit", Tempo, "Am");
        tour.Say(12, "A whole song made of rings", "Only the pad is written out by hand, the rest is Rondo");
        tour.Target(0.0, "main");
        tour.Say(16, "Automation turns the knobs", "Density and Range grow into the chorus");
        tour.Target(0.0, "rondo", named(InstrumentKind.Supersaw));
        tour.Camera(2.0, "knobs", 1.35);
        tour.Say(12, "Drums in uneven circles", "The rim runs eleven steps while the others count to sixteen");
        tour.Target(0.0, "rondo", named(InstrumentKind.Pads));
        tour.Camera(0.1, "all", 1.0);
        tour.Say(10, "Long notes for the strings", "The same sequencer, a slower pattern");
        tour.Target(0.0, "rondo", named(InstrumentKind.Swarm));
        tour.Say(12, "Included as an example project", "Open it, change a ring, make it yours");
        tour.Target(0.0, "main");
        return tour.Start(named(InstrumentKind.Supersaw), 56.0);
    }

    // ===== 10 Schluss =====

    private FilmScript outro()
    {
        RondoTour tour = new(main, audio, "Afterglow", Tempo, "F G Am Am");
        RondoPattern pattern = pluckPattern();
        pattern.Density = 0.7;
        TrackDefinition pluck = tour.Track("Pluck", InstrumentKind.Supersaw, "saw.pluck.soft", -6.0, "track-amber", 0.35);
        RondoTour.Rings(pluck, pattern, 0, 36);
        pluck.AutomationLanes.Add(new AutomationLaneDefinition { TargetKey = RoutingKeys.RondoMacro(RondoMacro.Density), Points = [new AutomationPoint { Beat = 0, Value = 0.7 }, new AutomationPoint { Beat = 16, Value = 0.6 }, new AutomationPoint { Beat = 28, Value = 0.12 }] });
        tour.Pad("poly.ju60-air-pad", InstrumentKind.Poly, -9.0, 0, 36);
        tour.Bass("wave.sub-foundation", InstrumentKind.Wavetable, -7.0, 0, 24, 0, 1.5, 3);
        beat(tour, "techno", "pads.techno-minimal", -12.0, 0, 24);
        tour.Say(32, string.Empty, string.Empty);
        return tour.Build("Pluck");
    }

    // ===== Bausteine =====

    private static RondoPattern pluckPattern()
    {
        RondoPattern pattern = RondoPresets.Find("eleven")!.Create();
        pattern.CenterNote = 57;
        pattern.MotionTarget = "cutoff";
        pattern.MotionDepth = 0.25;
        return pattern;
    }

    private static void fill(RondoRing ring, int count, double value)
    {
        ring.StepCount = count;
        ring.Steps = [.. Enumerable.Repeat(new RondoStep(value), count)];
    }

    private static void beat(RondoTour tour, string preset, string kit, double decibels, double from, double to)
        => RondoTour.Rings(tour.Track("Drums", InstrumentKind.Pads, kit, decibels, "track-red", 0.08), RondoPresets.Find(preset)!.Create(), from, to, "Groove");

    private static AutomationLaneDefinition volume(params (double Beat, double Value)[] points)
        => new() { TargetKey = RoutingKeys.Volume, Points = [.. points.Select(point => new AutomationPoint { Beat = point.Beat, Value = point.Value })] };
}
