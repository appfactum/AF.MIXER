using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// Werkzeug für die Produktion eines Beispielprojekts: setzt Effektketten, Sends, Fahrten über die Abschnitte,
/// Echo-Würfe und die Kette der Summe. Die Noten bleiben, wie sie sind.
/// </summary>
internal sealed class SongProducer(ProjectDocument project, Func<string, string> text)
{
    /// <summary>Projekt, das produziert wird.</summary>
    public ProjectDocument Project { get; } = project;

    /// <summary>Spur mit dem Namen des Textschlüssels.</summary>
    public TrackDefinition Track(string nameKey)
    {
        string name = text(nameKey);
        return Project.Tracks.First(track => track.Name == name && track.InstrumentBusSource.Length == 0);
    }

    /// <summary>Eigener Mixer-Kanal des Gated-Reverb-Busses der Drum-Machine.</summary>
    public TrackDefinition GatedRoom => Project.Tracks.First(track => track.InstrumentBusSource.Length > 0);

    /// <summary>Hängt Effekte hinter die vorhandenen; <paramref name="trimDecibels"/> gleicht den Pegel der Spur aus.</summary>
    public static void Chain(TrackDefinition track, double trimDecibels, params ReadOnlySpan<EffectDefinition> effects)
    {
        track.Effects.AddRange(effects);
        track.VolumeDecibels += trimDecibels;
    }

    /// <summary>Setzt Effekte vor die vorhandenen (Klang formen, bevor Echo und Chorus kommen).</summary>
    public static void Before(TrackDefinition track, params EffectDefinition[] effects) => track.Effects.InsertRange(0, effects);

    /// <summary>Setzt die Sends auf Hall und Echo.</summary>
    public static void Sends(TrackDefinition track, double reverb, double echo) => track.SendLevels = [reverb, echo];

    /// <summary>
    /// Ein Wert je Art von Abschnitt; alle übrigen Abschnitte bekommen <paramref name="normal"/>. Der Übergang dauert
    /// <paramref name="glideBeats"/> Schläge und endet genau auf dem neuen Abschnitt.
    /// </summary>
    public void BySection(TrackDefinition track, string targetKey, double normal, double glideBeats, params (string KindKey, double Value)[] values)
    {
        AutomationLaneDefinition lane = new() { TargetKey = targetKey };
        double previous = double.NaN;
        foreach (SongSection section in Project.Sections)
        {
            double value = normal;
            foreach ((string kindKey, double special) in values)
            {
                if (kindKey == section.KindKey)
                {
                    value = special;
                }
            }

            if (!double.IsNaN(previous) && value != previous)
            {
                lane.Points.Add(new AutomationPoint { Beat = section.StartBeat - glideBeats, Value = previous });
            }

            if (value != previous)
            {
                lane.Points.Add(new AutomationPoint { Beat = section.StartBeat, Value = value });
            }

            previous = value;
        }

        track.AutomationLanes.Add(lane);
    }

    /// <summary>Wie <see cref="BySection(TrackDefinition, string, double, double, ValueTuple{string, double}[])"/> für einen Effektregler.</summary>
    public void BySection(TrackDefinition track, EffectDefinition effect, string parameter, double normal, double glideBeats, params (string KindKey, double Value)[] values)
        => BySection(track, RoutingKeys.EffectParameter(effect.Identifier, parameter), normal, glideBeats, values);

    /// <summary>
    /// Echo-Wurf: Der Send auf das Echo springt für die letzten <paramref name="beats"/> Schläge vor jedem Abschnitt der
    /// genannten Arten auf <paramref name="level"/> – die letzten Töne wehen in den neuen Teil hinein.
    /// </summary>
    public void EchoThrows(TrackDefinition track, double level, double beats, params string[] intoSections)
    {
        double normal = track.SendLevels[1];
        AutomationLaneDefinition lane = new() { TargetKey = RoutingKeys.Send(1), Points = [new AutomationPoint { Beat = 0.0, Value = normal }] };
        foreach (SongSection section in Project.Sections.Where(section => section.StartBeat > 0.0 && intoSections.Contains(section.KindKey)))
        {
            double start = section.StartBeat - beats;
            lane.Points.Add(new AutomationPoint { Beat = start - 0.05, Value = normal });
            lane.Points.Add(new AutomationPoint { Beat = start, Value = level });
            lane.Points.Add(new AutomationPoint { Beat = section.StartBeat - 0.05, Value = level });
            lane.Points.Add(new AutomationPoint { Beat = section.StartBeat, Value = normal });
        }

        track.AutomationLanes.Add(lane);
    }

    /// <summary>Öffnet oder schließt einen Regler über einen ganzen Abschnitt; davor und danach gilt <paramref name="rest"/>.</summary>
    public void Sweep(TrackDefinition track, EffectDefinition effect, string parameter, int sectionIndex, double from, double to, double rest)
    {
        SongSection section = Project.Sections[sectionIndex];
        double end = section.StartBeat + section.LengthBeats;
        AutomationLaneDefinition lane = new() { TargetKey = RoutingKeys.EffectParameter(effect.Identifier, parameter) };
        if (section.StartBeat > 0.0)
        {
            lane.Points.Add(new AutomationPoint { Beat = section.StartBeat - 0.05, Value = rest });
        }

        lane.Points.Add(new AutomationPoint { Beat = section.StartBeat, Value = from });
        lane.Points.Add(new AutomationPoint { Beat = end - 0.05, Value = to, Shape = AutomationCurveShape.Curve, Tension = 0.5 });
        lane.Points.Add(new AutomationPoint { Beat = end, Value = rest });
        track.AutomationLanes.Add(lane);
    }

    /// <summary>Hall-Bus: Größe, Nachhall und Vorverzögerung; unten entrümpelt, damit der Bass klar bleibt.</summary>
    public void Hall(double size, double decay, double preDelay, double lowCut = 320, double damping = 35)
        => Project.ReturnBuses[0].Effects = [ExampleProjects.Effect("reverb", ("size", size), ("decay", decay), ("damping", damping), ("preDelay", preDelay), ("lowCut", lowCut), ("mix", 100))];

    /// <summary>Hall-Bus mit einem echten Raum (Faltung).</summary>
    public void Room(double type, double decay, double preDelay)
        => Project.ReturnBuses[0].Effects = [ExampleProjects.Effect("convolution", ("type", type), ("decay", decay), ("damping", 35), ("preDelay", preDelay), ("mix", 100)), ExampleProjects.Effect("eq", ("lowCut", 260))];

    /// <summary>Echo-Bus: Notenwert (Index), Rückkopplung und Klang der Wiederholungen; ein Chorus verbreitert sie.</summary>
    public void Echo(double sync, double feedback, double highCut)
        => Project.ReturnBuses[1].Effects =
        [
            ExampleProjects.Effect("delay", ("sync", sync), ("feedback", feedback), ("pingPong", 1), ("lowCut", 350), ("highCut", highCut), ("mix", 100)),
            ExampleProjects.Effect("chorus", ("rate", 0.4), ("depth", 3), ("mix", 35)),
        ];

    /// <summary>
    /// Kette der Summe: Equalizer (Tiefen aufräumen, Glanz), Mehrband-Kompressor als Kleber, etwas Band-Sättigung,
    /// Limiter. <paramref name="airDecibels"/> hebt die Höhen, <paramref name="glueDecibels"/> senkt die Schwellen.
    /// </summary>
    public void Master(double lowDecibels, double airDecibels, double glueDecibels, double inputGainDecibels, double warmth = 3.0)
    {
        EffectDefinition limiter = Project.MasterEffects.First(effect => effect.Kind == "limiter");
        limiter.Parameters["inputGain"] = inputGainDecibels;
        limiter.Parameters["ceiling"] = -1.0;
        Project.MasterEffects.Clear();
        Project.MasterEffects.AddRange(
        [
            ExampleProjects.Effect("eq", ("lowCut", 28), ("lowFrequency", 70), ("lowGain", lowDecibels), ("midFrequency", 320), ("midGain", -1.5), ("midQuality", 0.8), ("highFrequency", 7_000), ("highGain", airDecibels)),
            ExampleProjects.Effect("multiband", ("lowCrossover", 140), ("highCrossover", 3_500), ("lowThreshold", -22 - glueDecibels), ("midThreshold", -24 - glueDecibels), ("highThreshold", -34 - glueDecibels), ("ratio", 2), ("attack", 25), ("release", 180), ("lowGain", 1), ("midGain", 1.5), ("highGain", 2)),
            ExampleProjects.Effect("saturation", ("drive", warmth), ("character", 0), ("output", 0), ("mix", 50)),
            limiter,
        ]);
    }

    /// <summary>
    /// Mehr Kontrast: Refrain und Drop spielen voll, Pre-Chorus etwas und alle übrigen Abschnitte um
    /// <paramref name="decibels"/> leiser (Lautstärke der Summe). Ein schon vorhandenes Ausblenden bleibt dahinter stehen.
    /// </summary>
    public void Lift(double decibels)
    {
        AutomationLaneDefinition? lane = Project.MasterAutomation.Find(candidate => candidate.TargetKey == RoutingKeys.Volume);
        if (lane is null)
        {
            lane = new AutomationLaneDefinition { TargetKey = RoutingKeys.Volume };
            Project.MasterAutomation.Add(lane);
        }

        double end = lane.Points.Count > 0 ? lane.Points.Min(point => point.Beat) : double.MaxValue;
        List<AutomationPoint> lift = [];
        double previous = double.NaN;
        foreach (SongSection section in Project.Sections.Where(section => section.StartBeat < end))
        {
            double value = section.KindKey is "chorus" or "drop" ? 0.0 : section.KindKey == "prechorus" ? -decibels / 2.0 : -decibels;
            if (value != previous)
            {
                if (!double.IsNaN(previous))
                {
                    lift.Add(new AutomationPoint { Beat = section.StartBeat - 0.5, Value = previous });
                }

                lift.Add(new AutomationPoint { Beat = section.StartBeat, Value = value });
            }

            previous = value;
        }

        lane.Points.InsertRange(0, lift);
    }

    /// <summary>
    /// Build-up auf der ganzen Mischung: In den letzten <paramref name="beats"/> Schlägen vor den Abschnitten der Art
    /// <paramref name="intoSection"/> steigt er auf <paramref name="amount"/> Prozent, auf der Eins fällt er auf null.
    /// </summary>
    public void BuildUps(double amount, double beats, string intoSection, double noise = 25, double wash = 45)
    {
        EffectDefinition buildup = ExampleProjects.Effect("buildup", ("amount", 0), ("filter", 700), ("resonance", 25), ("noise", noise), ("wash", wash));
        Project.MasterEffects.Insert(0, buildup);
        AutomationLaneDefinition lane = new() { TargetKey = RoutingKeys.EffectParameter(buildup.Identifier, "amount"), Points = [new AutomationPoint { Beat = 0.0, Value = 0.0 }] };
        foreach (SongSection section in Project.Sections.Where(section => section.KindKey == intoSection && section.StartBeat > 0.0))
        {
            lane.Points.Add(new AutomationPoint { Beat = section.StartBeat - beats, Value = 0.0 });
            lane.Points.Add(new AutomationPoint { Beat = section.StartBeat - 0.05, Value = amount, Shape = AutomationCurveShape.Curve, Tension = 0.4 });
            lane.Points.Add(new AutomationPoint { Beat = section.StartBeat, Value = 0.0 });
        }

        Project.MasterAutomation.Add(lane);
    }
}
