using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>Bausteine der Achtziger-Beispiele: ein Drumcomputer-Kit aus den Werks-Klängen von AF Pads mit Gated Reverb.</summary>
public static partial class ExampleProjects
{
    // Notennummern des Kits (General MIDI).
    private const int Kick = 36;
    private const int Rim = 37;
    private const int Snare = 38;
    private const int Clap = 39;
    private const int TomLow = 41;
    private const int HatClosed = 42;
    private const int TomMid = 45;
    private const int HatOpen = 46;
    private const int TomHigh = 48;
    private const int Crash = 49;
    private const int Tambourine = 54;
    private const int Cowbell = 56;
    private const int Shaker = 70;

    /// <summary>
    /// Drumcomputer der Mitte 80er aus Werks-One-Shots: druckvolle Kick, Snare aus zwei Schichten, Claps, Hi-Hats in einer
    /// Choke-Gruppe, Synth-Toms wie bei Simmons, Tamburin und Kuhglocke. Snare, Clap und Toms schicken auf Bus 1
    /// „Gated Room“: großer Hall, den ein Gate nach <paramref name="gateHoldMilliseconds"/> abschneidet – der Klang der
    /// Achtziger. Das Gate hört auf den Hall selbst: Die Schwelle liegt knapp unter dem Hall eines kräftigen Snare-Schlags
    /// (Anschlag 1,0), leise Schläge bleiben trocken.
    /// Auf der Summe ein Kompressor.
    /// </summary>
    internal static PadsParameters EightiesKit(string name, double gateHoldMilliseconds, double snareSend, double gateThresholdDecibels = -11.0)
    {
        PadsParameters kit = PadsKits.FindByIdentifier("pads.pop-synth")!.CreateParameters();
        foreach (PadSettings pad in kit.Pads)
        {
            pad.Layers = [];
            pad.Name = string.Empty;
            pad.ChokeGroup = 0;
            pad.OutputBus = 0;
            Array.Clear(pad.Sends);
            pad.Effects = [];
        }

        PadSettings Pad(int note, string key, double levelDecibels, double pan = 0.0, double send = 0.0, double tune = 0.0)
        {
            PadSettings pad = kit.Pads[note - PadsParameters.FirstNote];
            pad.Name = PadsContent.NameOf(key) ?? key;
            pad.Layers = [PadsContent.Layer(key)];
            pad.LevelDecibels = levelDecibels;
            pad.Pan = pan;
            pad.TuneSemitones = tune;
            pad.Sends[0] = send;
            return pad;
        }

        Pad(Kick, "kick-punch-05", 0.0);
        Pad(Rim, "rim-04", -9.0, 0.15, send: 0.2);
        PadSettings snare = Pad(Snare, "snare-electro-06", -2.0, 0.05, send: snareSend);
        snare.Layers = [PadsContent.Layer("snare-electro-06"), PadsContent.Layer("snare-fat-04", levelDecibels: -4.0)];
        snare.LayerMode = PadLayerMode.All;
        snare.VelocityToFilter = 0.3;
        Pad(Clap, "clap-06", -5.0, -0.05, send: snareSend * 0.7);
        Pad(40, "snare-fat-06", -3.0, 0.05, send: snareSend);

        // Synth-Toms von tief nach hoch, mit Hall.
        (int Note, int Number, double Pan)[] toms = [(TomLow, 1, -0.35), (43, 2, -0.25), (TomMid, 4, -0.1), (47, 5, 0.1), (TomHigh, 7, 0.25), (50, 8, 0.35)];
        foreach ((int note, int number, double pan) in toms)
        {
            Pad(note, PadsContent.Key("tom-synth", number), -2.0, pan, send: 0.35);
        }

        PadSettings closed = Pad(HatClosed, "hat-closed-04", -9.0, 0.2);
        closed.Layers = [PadsContent.Layer("hat-closed-04"), PadsContent.Layer("hat-closed-05", -0.5), PadsContent.Layer("hat-closed-06", -1.0)];
        closed.LayerMode = PadLayerMode.RoundRobin;
        closed.VelocityToFilter = 0.3;
        Pad(44, "hat-pedal-03", -10.0, 0.2);
        Pad(HatOpen, "hat-open-03", -10.0, 0.2);
        foreach (int note in (int[])[HatClosed, 44, HatOpen])
        {
            kit.Pads[note - PadsParameters.FirstNote].ChokeGroup = 1;
        }

        Pad(Crash, "crash-05", -10.0, -0.3);
        Pad(51, "ride-03", -12.0, 0.3);
        Pad(Tambourine, "tambourine-03", -12.0, 0.3);
        Pad(Cowbell, "cowbell-02", -14.0, -0.2);
        Pad(Shaker, "shaker-04", -13.0, -0.3);
        Pad(75, "clave-02", -13.0, 0.25);

        // Bus 1: großer Hall, vom Gate abgeschnitten; Summe: Kompressor.
        foreach (PadsBusSettings bus in kit.Buses)
        {
            bus.Name = string.Empty;
            bus.Effects = [];
            bus.IsSeparateOutput = false;
        }

        kit.Buses[0].Name = "Gated Room";
        kit.Buses[0].Effects =
        [
            PadEffect(ReverbEffect.Kind, ("size", 85), ("decay", 2.8), ("damping", 35), ("preDelay", 0), ("mix", 100)),
            PadEffect(GateEffect.Kind, ("threshold", gateThresholdDecibels), ("range", -80), ("attack", 0.5), ("hold", gateHoldMilliseconds), ("release", 35)),
        ];
        kit.MasterEffects = [PadEffect(CompressorEffect.Kind, ("threshold", -18), ("ratio", 3), ("attack", 20), ("release", 90), ("makeup", 3))];
        kit.Name = name;
        return kit.Normalize();
    }

    private static PadEffectSettings PadEffect(string kind, params (string Name, double Value)[] parameters)
    {
        PadEffectSettings effect = PadsMixing.Effect(kind);
        foreach ((string parameterName, double value) in parameters)
        {
            effect.Parameters[parameterName] = value;
        }

        return effect;
    }
}
