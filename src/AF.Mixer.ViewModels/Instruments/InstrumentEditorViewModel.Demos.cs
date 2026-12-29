using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Klangbeispiele im Kopf des Instrument-Fensters: drei kurze Phrasen, passend zur Art des Instruments, die beim
/// Anklicken in Schleife spielen (noch ein Klick hält an). Sie laufen auf dem Instrument der Spur – jede Änderung am
/// Klang ist sofort zu hören.
/// </summary>
public sealed partial class InstrumentEditorViewModel
{
    private IReadOnlyList<InstrumentDemoViewModel> _demos = [];
    private DemoFamily? _demoFamily;

    /// <summary>Die drei Klangbeispiele dieses Instruments.</summary>
    public IReadOnlyList<InstrumentDemoViewModel> Demos
    {
        get
        {
            DemoFamily family = FamilyOf(Track.Runtime.Definition.InstrumentKind);
            if (_demoFamily != family)
            {
                StopDemos();
                _demoFamily = family;
                _demos = [.. InstrumentDemos.For(family).Select(demo => new InstrumentDemoViewModel(
                    this, demo, _localizationService[demo.TitleKey], _localizationService["Help_" + demo.TitleKey]))];
            }

            return _demos;
        }
    }

    /// <summary>Art des Instruments für die Auswahl der Beispiele.</summary>
    public static DemoFamily FamilyOf(InstrumentKind kind) => kind switch
    {
        InstrumentKind.Keys or InstrumentKind.Piano or InstrumentKind.ElectricPiano => DemoFamily.Keys,
        InstrumentKind.Organ => DemoFamily.Organ,
        InstrumentKind.MonoSynth or InstrumentKind.Rack => DemoFamily.Mono,
        InstrumentKind.Poly or InstrumentKind.Wavetable or InstrumentKind.Supersaw => DemoFamily.Poly,
        InstrumentKind.Materia => DemoFamily.Materia,
        InstrumentKind.Vector => DemoFamily.Vector,
        InstrumentKind.Nebula => DemoFamily.Nebula,
        InstrumentKind.Prisma => DemoFamily.Prisma,
        InstrumentKind.Swarm => DemoFamily.Swarm,
        InstrumentKind.FmSynth => DemoFamily.Fm,
        InstrumentKind.DrumMachine or InstrumentKind.Pads => DemoFamily.Drums,
        _ => DemoFamily.General,
    };

    /// <summary>Startet ein Beispiel (ein anderes laufendes wird ersetzt) oder hält das laufende an.</summary>
    internal void ToggleDemo(InstrumentDemoViewModel demo)
    {
        if (ReferenceEquals(Card.ActiveDemoClip, demo.Demo.Clip))
        {
            Card.StopDemo();
        }
        else
        {
            Card.StartDemo(demo.Demo.Clip, demo.Demo.BeatsPerMinute);
        }

        RefreshDemos();
    }

    /// <summary>Hält ein laufendes Beispiel an (Fenster geschlossen, anderes Instrument gewählt).</summary>
    public void StopDemos()
    {
        if (_demos.Any(demo => ReferenceEquals(Card.ActiveDemoClip, demo.Demo.Clip)))
        {
            Card.StopDemo();
        }

        foreach (InstrumentDemoViewModel demo in _demos)
        {
            demo.IsPlaying = false;
            demo.Progress = 0.0;
        }
    }

    /// <summary>Gleicht Knöpfe und Fortschritt mit der Engine ab (je Bild, solange das Fenster offen ist).</summary>
    public void RefreshDemos()
    {
        if (_demos.Count == 0)
        {
            return;
        }

        MidiClipDefinition? active = Card.ActiveDemoClip;
        double progress = active is null ? 0.0 : Card.DemoProgress;
        foreach (InstrumentDemoViewModel demo in _demos)
        {
            bool isPlaying = ReferenceEquals(active, demo.Demo.Clip);
            demo.IsPlaying = isPlaying;
            demo.Progress = isPlaying ? progress : 0.0;
        }
    }
}
