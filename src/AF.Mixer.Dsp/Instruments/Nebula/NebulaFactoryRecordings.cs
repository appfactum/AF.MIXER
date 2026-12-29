using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Gruppen der Werksaufnahmen (Reihenfolge der Auswahl).</summary>
public enum NebulaRecordingFamily
{
    /// <summary>Stimmen.</summary>
    Voice,

    /// <summary>Saiten.</summary>
    Strings,

    /// <summary>Blasinstrumente und Orgel.</summary>
    Winds,

    /// <summary>Glas, Metall und Holz.</summary>
    Struck,

    /// <summary>Natur.</summary>
    Nature,

    /// <summary>Elektronik.</summary>
    Electronic,
}

/// <summary>Eine Werksaufnahme: Name und Rezept. Gerechnet wird sie erst, wenn ein Klang sie braucht.</summary>
/// <param name="Identifier">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Family">Gruppe.</param>
/// <param name="RootFrequency">Grundton in Hertz; 0 = Geräusch.</param>
/// <param name="IsSteady">Der Grundton schwankt nicht: Er muss nicht verfolgt werden (Glocken, Saiten, Orgel).</param>
/// <param name="Render">Rechnet beide Kanäle.</param>
public sealed record NebulaFactoryRecording(string Identifier, LocalizedName Name, NebulaRecordingFamily Family, double RootFrequency, bool IsSteady, Func<(float[] Left, float[] Right)> Render)
{
    /// <summary>Hat einen Grundton.</summary>
    public bool IsPitched => RootFrequency > 0.0;
}

/// <summary>
/// Die Werksaufnahmen von AF Nebula: Instrumente spielt AF GMSynth aus der mitgelieferten Klangbank, alles andere wird
/// berechnet – kein Download, klare Rechte. Eigene Dateien und
/// Sample-Bibliotheken kommen über <see cref="NebulaCloudSettings.FilePath"/> dazu.
/// </summary>
public static partial class NebulaFactoryRecordings
{
    /// <summary>Abtastrate der Aufnahmen.</summary>
    public const int SampleRate = 48_000;

    /// <summary>Aufnahme neuer Klänge.</summary>
    public const string DefaultIdentifier = "voice.choir";

    /// <summary>Alle Werksaufnahmen.</summary>
    public static IReadOnlyList<NebulaFactoryRecording> All { get; } =
    [
        create("voice.choir", "Choir", "Chor", NebulaRecordingFamily.Voice, 220.0, false, sampledChoir),
        create("voice.woman", "Woman Singing", "Frauenstimme", NebulaRecordingFamily.Voice, 220.0, false, () => singer(220.0, true, 11)),
        create("voice.man", "Man Singing", "Männerstimme", NebulaRecordingFamily.Voice, 110.0, false, () => singer(110.0, false, 12)),
        create("voice.throat", "Throat Singing", "Kehlgesang", NebulaRecordingFamily.Voice, 110.0, false, throat),
        create("voice.whisper", "Whisper", "Flüstern", NebulaRecordingFamily.Voice, 0.0, false, whisper),
        create("strings.cello", "Cello", "Cello", NebulaRecordingFamily.Strings, 110.0, false, sampledCello),
        create("strings.violin", "Violin", "Geige", NebulaRecordingFamily.Strings, 440.0, false, sampledViolin),
        create("strings.ensemble", "String Ensemble", "Streicher", NebulaRecordingFamily.Strings, 220.0, false, sampledEnsemble),
        create("strings.guitar", "Nylon Guitar", "Konzertgitarre", NebulaRecordingFamily.Strings, 164.8138, true, sampledGuitar),
        create("strings.harp", "Harp", "Harfe", NebulaRecordingFamily.Strings, 261.6256, true, sampledHarp),
        create("strings.piano", "Felt Piano", "Filzklavier", NebulaRecordingFamily.Strings, 220.0, true, sampledPiano),
        create("winds.flute", "Flute", "Flöte", NebulaRecordingFamily.Winds, 440.0, false, sampledFlute),
        create("winds.bamboo", "Bamboo Flute", "Bambusflöte", NebulaRecordingFamily.Winds, 293.6648, false, sampledBamboo),
        create("winds.clarinet", "Clarinet", "Klarinette", NebulaRecordingFamily.Winds, 220.0, false, sampledClarinet),
        create("winds.horn", "Horn", "Horn", NebulaRecordingFamily.Winds, 174.6141, false, sampledHorn),
        create("winds.organ", "Pipe Organ", "Kirchenorgel", NebulaRecordingFamily.Winds, 220.0, true, sampledOrgan),
        create("glass.harp", "Glass Harp", "Glasharfe", NebulaRecordingFamily.Struck, 440.0, true, glassHarp),
        create("glass.chimes", "Glass Chimes", "Glasspiel", NebulaRecordingFamily.Struck, 880.0, true, chimes),
        create("glass.musicbox", "Music Box", "Spieluhr", NebulaRecordingFamily.Struck, 523.2511, true, sampledMusicBox),
        create("metal.bell", "Church Bell", "Kirchenglocke", NebulaRecordingFamily.Struck, 220.0, true, sampledBell),
        create("metal.bowl", "Singing Bowl", "Klangschale", NebulaRecordingFamily.Struck, 220.0, true, bowl),
        create("metal.gong", "Gong", "Gong", NebulaRecordingFamily.Struck, 0.0, false, gong),
        create("wood.kalimba", "Kalimba", "Kalimba", NebulaRecordingFamily.Struck, 293.6648, true, sampledKalimba),
        create("wood.marimba", "Marimba", "Marimba", NebulaRecordingFamily.Struck, 220.0, true, sampledMarimba),
        create("nature.rain", "Rain", "Regen", NebulaRecordingFamily.Nature, 0.0, false, rain),
        create("nature.wind", "Wind", "Wind", NebulaRecordingFamily.Nature, 0.0, false, wind),
        create("nature.waves", "Waves", "Meeresbrandung", NebulaRecordingFamily.Nature, 0.0, false, waves),
        create("nature.fire", "Campfire", "Lagerfeuer", NebulaRecordingFamily.Nature, 0.0, false, fire),
        create("nature.brook", "Brook", "Bach", NebulaRecordingFamily.Nature, 0.0, false, brook),
        create("nature.night", "Summer Night", "Sommernacht", NebulaRecordingFamily.Nature, 0.0, false, night),
        create("electronic.saw", "Analogue Sweep", "Analoges Filter", NebulaRecordingFamily.Electronic, 110.0, true, analogSweep),
        create("electronic.fm", "FM Growl", "FM-Knurren", NebulaRecordingFamily.Electronic, 110.0, true, frequencyModulation),
        create("electronic.tape", "Tape Loop", "Bandschleife", NebulaRecordingFamily.Electronic, 220.0, false, tape),
        create("electronic.radio", "Shortwave", "Kurzwelle", NebulaRecordingFamily.Electronic, 0.0, false, radio),
        create("electronic.circuit", "Circuit Glitch", "Schaltkreis", NebulaRecordingFamily.Electronic, 0.0, false, circuit),
    ];

    /// <summary>Sucht eine Werksaufnahme.</summary>
    public static NebulaFactoryRecording? Find(string? identifier) => All.FirstOrDefault(recording => recording.Identifier == identifier);

    private static NebulaFactoryRecording create(string identifier, string english, string german, NebulaRecordingFamily family, double rootFrequency, bool isSteady, Func<(float[] Left, float[] Right)> render)
        => new(identifier, new LocalizedName(english, german), family, rootFrequency, isSteady, render);

    private static double ease(double share) => share <= 0.0 ? 0.0 : share >= 1.0 ? 1.0 : share * share * (3.0 - (2.0 * share));

    private static double cents(double value) => Math.Pow(2.0, value / 1_200.0);

    // Ein- und Ausschwingen eines gehaltenen Tons.
    private static double hold(double time, double seconds, double attack, double release)
        => ease(time / attack) * ease((seconds - time) / release);

    // ---- Stimmen ----

    // Resonanzen der Vokale a, e, i, o, u: Frequenz, Breite, Stärke. Männliche Werte; Frauenstimmen liegen rund 17 % höher.
    private static readonly Resonance[][] s_vowels =
    [
        [new(730, 80, 1.0), new(1_090, 95, 0.62), new(2_440, 130, 0.34), new(3_300, 180, 0.3), new(4_200, 260, 0.14)],
        [new(480, 65, 1.0), new(1_840, 110, 0.5), new(2_480, 130, 0.36), new(3_350, 180, 0.28), new(4_250, 260, 0.13)],
        [new(300, 55, 1.0), new(2_290, 120, 0.4), new(2_900, 150, 0.4), new(3_450, 190, 0.3), new(4_300, 270, 0.12)],
        [new(500, 65, 1.0), new(880, 80, 0.56), new(2_410, 130, 0.17), new(3_250, 180, 0.2), new(4_150, 260, 0.09)],
        [new(320, 55, 1.0), new(780, 80, 0.36), new(2_240, 130, 0.09), new(3_200, 180, 0.12), new(4_100, 260, 0.05)],
    ];

    // Überblendet die Resonanzen entlang einer Folge von Vokalen.
    private static Resonance[] vowelAt(double place, ReadOnlySpan<int> order, double size)
    {
        place = Math.Clamp(place, 0.0, order.Length - 1.001);
        int index = (int)place;
        double share = ease((place - index - 0.25) / 0.5);
        Resonance[] from = s_vowels[order[index]];
        Resonance[] to = s_vowels[order[index + 1]];
        Resonance[] mixed = new Resonance[from.Length];
        for (int formant = 0; formant < mixed.Length; formant++)
        {
            double frequency = from[formant].Frequency * Math.Pow(to[formant].Frequency / from[formant].Frequency, share) * size;
            mixed[formant] = new Resonance(frequency, from[formant].Bandwidth + ((to[formant].Bandwidth - from[formant].Bandwidth) * share), from[formant].Gain + ((to[formant].Gain - from[formant].Gain) * share));
        }

        return mixed;
    }

    // Singt eine Folge von Vokalen: Stimmbänder mit weicher Schräge, Resonanzen, Atem.
    private static void sing(NebulaStudio studio, double frequency, double size, int[] order, double level, double pan, double room, double vibratoCents, double breath, double start = 0.0)
    {
        double seconds = studio.Seconds;
        double place = studio.Random();
        double rate = 5.0 + (studio.Random() * 0.9);
        double tune = studio.Around() * 5.0;
        double pace = (order.Length - 1.0) / seconds;
        double pitch(double time)
        {
            double vibrato = Math.Sin((time * Math.Tau * rate) + (place * 9.0) + (0.6 * NebulaStudio.Drift(time, 0.4, place))) * vibratoCents * ease((time - start - 0.35) / 1.1) * (0.8 + (0.3 * NebulaStudio.Drift(time, 0.25, place + 0.4)));
            double slide = -55.0 * Math.Exp(-(time - start) * 11.0);
            return frequency * cents(tune + vibrato + (time >= start ? slide : -55.0) + (NebulaStudio.Drift(time, 0.5, place) * 7.0) + (NebulaStudio.Drift(time, 3.5, place + 0.2) * 2.5));
        }

        double loud(double time) => level * hold(time - start, seconds - start, 0.14, 0.5) * (1.0 + (0.16 * NebulaStudio.Drift(time, 0.35, place + 0.7)) + (0.05 * NebulaStudio.Drift(time, 4.0, place + 0.1)));
        Resonance[] cached = [];
        double cachedTime = -1.0;
        Resonance[] mouth(double time)
        {
            if (time != cachedTime)
            {
                cachedTime = time;
                cached = vowelAt((time * pace) + (0.12 * (place - 0.5)), order, size);
            }

            return cached;
        }

        studio.Tone(pitch, (time, harmonic, tone) =>
        {
            double effort = 0.5 + (0.5 * hold(time - start, seconds - start, 0.5, 0.9));
            double tilt = Math.Pow(harmonic, -0.82 - (0.35 * (1.0 - effort))) / (1.0 + Math.Pow(tone / 6_800.0, 3.0));
            return tilt * NebulaStudio.Body(mouth(time), tone, 0.018);
        }, loud, pan, room);
        studio.Noise(time =>
        {
            Resonance[] formants = mouth(time);
            return [new(formants[1].Frequency, 420.0, 0.35), new(formants[2].Frequency, 600.0, 0.6), new(5_200.0 * size, 3_200.0, 0.5)];
        }, time => loud(time) * breath * (1.0 + (1.6 * Math.Exp(-Math.Max(0.0, time - start) * 9.0))), pan, room);
    }

    private static (float[], float[]) singer(double frequency, bool isWoman, uint seed)
    {
        NebulaStudio studio = new(9.0, seed);
        sing(studio, frequency, isWoman ? 1.17 : 1.0, isWoman ? [0, 0, 1, 2, 3, 4] : [3, 0, 0, 1, 3, 4], 0.5, 0.0, 0.22, isWoman ? 26.0 : 22.0, 0.05);
        return studio.Finish(1.8, 60.0);
    }

    private static (float[], float[]) choir()
    {
        NebulaStudio studio = new(10.0, 5);
        studio.Join(12, (voice, part) =>
        {
            bool isWoman = voice % 2 == 0;
            double pan = ((voice * 0.618) % 1.0 * 1.7) - 0.85;
            sing(part, 220.0 * cents(part.Around() * 7.0), (isWoman ? 1.16 : 1.02) * (1.0 + (part.Around() * 0.03)), [0, 0, 3, 3, 4, 1, 0], 0.14, pan, 0.5, 16.0 + (part.Random() * 10.0), 0.06, part.Random() * 0.12);
        });

        return studio.Finish(2.8, 78.0, 0.6);
    }

    private static (float[], float[]) throat()
    {
        NebulaStudio studio = new(9.0, 14);
        double seconds = studio.Seconds;
        double whistle(double time) => 6.0 + (6.0 * ease((0.5 + (0.5 * NebulaStudio.Drift(time, 0.16, 0.3))) * 1.05));
        studio.Tone(time => 110.0 * cents((NebulaStudio.Drift(time, 0.4, 0.2) * 6.0) - (40.0 * Math.Exp(-time * 9.0))), (time, harmonic, tone) =>
        {
            double distance = Math.Abs(harmonic - whistle(time));
            double ring = 1.3 * Math.Exp(-distance * distance * 3.2);
            double buzz = Math.Pow(harmonic, -0.7) * NebulaStudio.Body([new(330, 90, 0.7), new(620, 110, 0.5), new(2_700, 260, 0.18)], tone, 0.02);
            return (buzz * (harmonic % 2 == 0 ? 1.0 : 0.86)) + (ring * 0.4);
        }, time => 0.45 * hold(time, seconds, 0.25, 0.6) * (1.0 + (0.1 * NebulaStudio.Drift(time, 5.0, 0.8))), 0.0, 0.3);
        studio.Noise(_ => [new(2_600, 1_500, 0.6), new(600, 400, 0.4)], time => 0.018 * hold(time, seconds, 0.2, 0.6));
        return studio.Finish(1.9, 60.0);
    }

    private static (float[], float[]) whisper()
    {
        NebulaStudio studio = new(9.0, 15);
        int[] order = [0, 2, 1, 4, 3, 0, 2, 4, 1, 3, 0, 1, 2, 3];
        for (int voice = 0; voice < 3; voice++)
        {
            double place = studio.Random();
            double size = 1.0 + (0.09 * voice);
            studio.Noise(time =>
            {
                Resonance[] formants = vowelAt(((time * 1.35) + (place * 6.0)) % 12.5, order, size);
                return [new(formants[0].Frequency, 160.0, 0.5), new(formants[1].Frequency, 190.0, 0.9), new(formants[2].Frequency, 260.0, 0.8), new(formants[3].Frequency, 380.0, 0.5), new(7_200.0, 3_600.0, 0.22 + (0.5 * Math.Pow(Math.Max(0.0, NebulaStudio.Drift(time, 1.7, place + 0.3)), 3.0)))];
            }, time =>
            {
                double syllable = 0.5 + (0.5 * Math.Sin((time * Math.Tau * 2.7) + (place * 20.0) + (1.8 * NebulaStudio.Drift(time, 0.7, place))));
                return 0.3 * Math.Pow(syllable, 1.6) * hold(time, 9.0, 0.1, 0.4) * (0.65 + (0.35 * NebulaStudio.Drift(time, 0.4, place + 0.6)));
            }, voice switch { 0 => -0.55, 1 => 0.5, _ => 0.0 }, 0.18);
        }

        return studio.Finish(1.1, 40.0);
    }

    // ---- Saiten ----

    private static readonly Resonance[] s_violinBody = [new(275, 60, 0.9), new(460, 70, 1.3), new(560, 90, 0.9), new(840, 160, 0.5), new(1_250, 320, 0.55), new(2_600, 1_100, 0.95), new(3_900, 1_400, 0.35)];
    private static readonly Resonance[] s_celloBody = [new(98, 26, 0.9), new(180, 40, 1.1), new(245, 60, 0.8), new(420, 120, 0.7), new(820, 260, 0.5), new(1_800, 900, 0.62), new(2_900, 1_200, 0.25)];

    // Gestrichene Saite: Sägezahn des Bogens mit Kontaktstelle, Holzkörper, Bogenhaar; mehrere Spieler ergeben ein Ensemble.
    private static (float[], float[]) bowed(double frequency, int players, uint seed)
    {
        NebulaStudio studio = new(9.0, seed);
        double seconds = studio.Seconds;
        studio.Join(players, (player, part) =>
        {
            bool isLow = frequency < 180.0 || (players > 1 && player % 3 == 2);
            Resonance[] body = [.. (isLow ? s_celloBody : s_violinBody).Select(resonance => resonance with { Frequency = resonance.Frequency * (1.0 + (part.Around() * 0.05)) })];
            double place = part.Random();
            double rate = 5.1 + (part.Random() * 0.9);
            double tune = players == 1 ? 0.0 : part.Around() * 9.0;
            double delay = players == 1 ? 0.0 : part.Random() * 0.09;
            double depth = isLow ? 13.0 : 19.0;
            double pressure(double time) => 0.62 + (0.26 * NebulaStudio.Drift(time, 0.22, place)) + (0.1 * NebulaStudio.Drift(time, 1.3, place + 0.5));
            double pitch(double time) => frequency * cents(tune + (Math.Sin((time * Math.Tau * rate) + (place * 8.0)) * depth * ease((time - delay - 0.3) / 0.9) * (0.75 + (0.35 * NebulaStudio.Drift(time, 0.3, place + 0.2)))) + (NebulaStudio.Drift(time, 0.6, place + 0.8) * 4.0) - (18.0 * Math.Exp(-Math.Max(0.0, time - delay) * 14.0)));
            double loud(double time) => hold(time - delay, seconds - delay, 0.16, 0.5) * (0.6 + (0.55 * pressure(time))) * (players == 1 ? 0.5 : 0.17);
            double contact = 0.115 + (part.Random() * 0.02);
            part.Tone(pitch, (time, harmonic, tone) =>
            {
                double force = pressure(time);
                double bridge = Math.Abs(Math.Sin(Math.PI * harmonic * contact)) + 0.12;
                double brightness = Math.Exp(-tone / (2_400.0 + (4_200.0 * force)));
                return bridge / harmonic * 2.2 * brightness * NebulaStudio.Body(body, tone, 0.24);
            }, loud, players == 1 ? 0.0 : ((player * 0.618) % 1.0 * 1.7) - 0.85, players == 1 ? 0.25 : 0.45);
            part.Noise(time => [new(frequency * 4.0, 900.0, 0.4), new(2_700.0, 1_800.0, 0.6), new(6_500.0, 4_000.0, 0.28)],
                time => loud(time) * (0.045 + (0.12 * Math.Exp(-Math.Max(0.0, time - delay) * 13.0))) * (0.7 + (0.5 * NebulaStudio.Drift(time, 6.0, place + 0.4))), 0.0, 0.2);
        });

        return studio.Finish(players == 1 ? 1.5 : 2.3, players == 1 ? 50.0 : 68.0, 0.4);
    }

    private static (float[], float[]) guitar()
    {
        NebulaStudio studio = new(9.0, 24);
        Resonance[] body = [new(102, 24, 1.6), new(204, 36, 1.4), new(390, 60, 0.7), new(560, 90, 0.5), new(1_100, 240, 0.35)];
        double[] times = [0.0, 1.3, 2.6, 3.9, 5.2, 6.5];
        for (int note = 0; note < times.Length; note++)
        {
            studio.Pluck(times[note], 164.8138, 0.5 * (0.85 + (0.15 * studio.Random())), 3.4, 0.28 + (0.05 * note), 0.13 + (0.045 * (note % 3)), body, studio.Around() * 0.12, 0.12);
        }

        return studio.Finish(1.4, 45.0);
    }

    private static (float[], float[]) harp()
    {
        NebulaStudio studio = new(9.0, 25);
        Resonance[] body = [new(150, 60, 0.8), new(310, 90, 0.6), new(700, 220, 0.3)];
        for (int note = 0; note < 7; note++)
        {
            studio.Pluck(note * 1.22, 261.6256, 0.45, 4.4, 0.42 + (0.05 * (note % 4)), 0.36 + (0.05 * (note % 3)), body, ((note % 3) - 1) * 0.3, 0.2);
        }

        return studio.Finish(2.4, 70.0);
    }

    private static (float[], float[]) piano()
    {
        NebulaStudio studio = new(9.0, 26);
        const double Frequency = 220.0;
        const double Stiffness = 0.00042;
        for (int note = 0; note < 4; note++)
        {
            List<Partial> partials = [];
            double hammer = 0.55 + (0.14 * note);
            for (int harmonic = 1; harmonic <= 34; harmonic++)
            {
                double ratio = harmonic * Math.Sqrt(1.0 + (Stiffness * harmonic * harmonic));
                double strength = Math.Pow(harmonic, -0.75) * Math.Exp(-harmonic / (3.2 + (3.4 * hammer))) * (0.35 + Math.Abs(Math.Sin(Math.PI * harmonic / 8.1)));
                partials.Add(new Partial(ratio, strength, 7.5 / (1.0 + (0.21 * harmonic)), 0.24 + (0.05 * harmonic)));
            }

            studio.Strike(note * 2.2, Frequency, [.. partials], 0.5, 0.62, 0.0, 0.28, 0.0035);
            studio.Strike(note * 2.2, 96.0, [new(1.0, 0.5, 0.12), new(2.7, 0.35, 0.08), new(5.9, 0.2, 0.05)], 0.12, 0.3, 0.0, 0.3, 0.002);
        }

        return studio.Finish(2.2, 62.0);
    }

    // ---- Blasinstrumente ----

    // Gehaltener Rohrton: Teiltöne, Atem und Anblasgeräusch.
    private static (float[], float[]) blown(uint seed, double frequency, Func<double, int, double, double, double> strength, double vibratoCents, double tremolo, double breath, Resonance[] air, double attack = 0.09, double room = 0.32)
    {
        NebulaStudio studio = new(9.0, seed);
        double seconds = studio.Seconds;
        double place = studio.Random();
        double effort(double time) => 0.6 + (0.3 * NebulaStudio.Drift(time, 0.2, place)) + (0.08 * NebulaStudio.Drift(time, 1.7, place + 0.3));
        double wave(double time) => Math.Sin((time * Math.Tau * 4.9) + NebulaStudio.Drift(time, 0.4, place)) * ease((time - 0.8) / 1.4);
        studio.Tone(time => frequency * cents((wave(time) * vibratoCents) + (NebulaStudio.Drift(time, 0.5, place) * 4.0) - (30.0 * Math.Exp(-time * 16.0))),
            (time, harmonic, tone) => strength(time, harmonic, tone, effort(time) + (0.12 * wave(time))),
            time => 0.5 * hold(time, seconds, attack, 0.35) * (1.0 + (tremolo * wave(time)) + (0.1 * NebulaStudio.Drift(time, 0.3, place + 0.6))), 0.0, room);
        studio.Noise(_ => air, time => breath * hold(time, seconds, 0.03, 0.3) * (1.0 + (3.0 * Math.Exp(-time * 18.0)) + (0.35 * NebulaStudio.Drift(time, 5.0, place + 0.9)) + (0.4 * wave(time) * tremolo * 4.0)), 0.0, room);
        return studio.Finish(1.9, 58.0);
    }

    private static (float[], float[]) flute() => blown(31, 440.0,
        (_, harmonic, _, effort) => harmonic switch { 1 => 1.0, 2 => 0.55 * effort, 3 => 0.3 * effort, _ => 0.34 * effort * Math.Pow(0.46, harmonic - 3) },
        9.0, 0.1, 0.045, [new(440, 70, 0.8), new(880, 90, 0.7), new(1_320, 120, 0.5), new(4_600, 3_800, 0.55)]);

    private static (float[], float[]) bamboo()
    {
        NebulaStudio studio = new(9.0, 32);
        double[] starts = [0.0, 3.1, 6.0];
        double[] lengths = [2.9, 2.7, 2.9];
        for (int phrase = 0; phrase < starts.Length; phrase++)
        {
            double begin = starts[phrase];
            double length = lengths[phrase];
            double place = studio.Random();
            double loud(double time) => time < begin || time > begin + length ? 0.0 : hold(time - begin, length, 0.13, 0.9) * (0.75 + (0.3 * NebulaStudio.Drift(time, 0.5, place)));
            studio.Tone(time => 293.6648 * cents((-130.0 * Math.Exp(-Math.Max(0.0, time - begin) * 5.5)) + (Math.Sin(time * Math.Tau * 4.4) * 26.0 * ease((time - begin - 1.0) / 1.2)) + (NebulaStudio.Drift(time, 0.7, place) * 8.0)),
                (time, harmonic, _) => harmonic switch { 1 => 1.0, 2 => 0.42 * loud(time), 3 => 0.36 * loud(time), 4 => 0.12, _ => 0.16 * Math.Pow(0.5, harmonic - 4) }, time => 0.5 * loud(time), 0.0, 0.5);
            studio.Noise(_ => [new(590, 120, 0.9), new(1_180, 240, 0.7), new(3_300, 2_600, 0.8), new(7_400, 4_000, 0.3)],
                time => loud(time) * (0.07 + (0.4 * Math.Exp(-Math.Max(0.0, time - begin) * 9.0)) + (0.05 * NebulaStudio.Drift(time, 6.0, place + 0.5))), 0.0, 0.45);
        }

        return studio.Finish(3.0, 80.0);
    }

    private static (float[], float[]) clarinet() => blown(33, 220.0,
        (_, harmonic, tone, effort) => (harmonic % 2 == 1 ? 1.0 : 0.08 + (0.5 * ease((tone - 1_200.0) / 1_600.0))) * Math.Pow(harmonic, -0.85) * Math.Exp(-tone / (1_300.0 + (2_600.0 * effort))) * NebulaStudio.Body([new(1_500, 500, 0.5), new(3_100, 900, 0.35)], tone, 0.8),
        4.0, 0.03, 0.014, [new(1_600, 900, 0.6), new(4_200, 3_000, 0.5)], 0.06);

    private static (float[], float[]) horn() => blown(34, 174.6141,
        (time, harmonic, tone, effort) => Math.Pow(harmonic, -0.35) / (1.0 + Math.Pow(tone / (420.0 + (1_500.0 * effort * effort * ease(time / 0.35))), 2.6)) * NebulaStudio.Body([new(340, 180, 0.7), new(750, 300, 0.4)], tone, 0.6),
        5.0, 0.04, 0.008, [new(900, 700, 0.6), new(2_400, 1_500, 0.3)], 0.11, 0.45);

    private static (float[], float[]) organ()
    {
        NebulaStudio studio = new(9.0, 35);
        (double Ratio, double Level, double Slope, double Pan)[] pipes = [(1.0, 1.0, 1.5, -0.3), (1.0, 0.5, 0.75, 0.35), (2.0, 0.6, 1.1, 0.2), (4.0, 0.34, 1.2, -0.4), (3.0, 0.2, 1.5, 0.5), (0.5, 0.7, 2.0, 0.0)];
        foreach ((double ratio, double level, double slope, double pan) in pipes)
        {
            double place = studio.Random();
            double tune = studio.Around() * 2.2;
            studio.Tone(time => 220.0 * ratio * cents(tune + (NebulaStudio.Drift(time, 0.5, place) * 1.4)), (_, harmonic, tone) => Math.Pow(harmonic, -slope) / (1.0 + Math.Pow(tone / 6_000.0, 2.0)),
                time => 0.2 * level * hold(time, 9.0, 0.05 + (0.05 * place), 0.3) * (1.0 + (0.02 * NebulaStudio.Drift(time, 2.0, place))), pan, 0.7);
            studio.Noise(_ => [new(220.0 * ratio * 2.0, 200.0, 0.4), new(3_200.0, 2_400.0, 0.5)], time => 0.005 * level * hold(time, 9.0, 0.02, 0.3) * (1.0 + (9.0 * Math.Exp(-time * 26.0))), pan, 0.6);
        }

        return studio.Finish(4.2, 92.0, 0.8);
    }

    // ---- Glas, Metall, Holz ----

    private static (float[], float[]) glassHarp()
    {
        NebulaStudio studio = new(9.0, 41);
        double seconds = studio.Seconds;
        for (int glass = 0; glass < 3; glass++)
        {
            double place = studio.Random();
            double beat = 1.1 + (0.5 * glass);
            studio.Tone(time => 440.0 * cents((glass - 1) * 2.4) * cents(NebulaStudio.Drift(time, 0.7, place) * 1.6),
                (time, harmonic, _) => harmonic switch { 1 => 1.0, 2 => 0.16 + (0.1 * NebulaStudio.Drift(time, 0.6, place)), 3 => 0.09, 4 => 0.13, 5 => 0.04, 7 => 0.05, 9 => 0.025, _ => 0.004 / harmonic },
                time => 0.25 * hold(time, seconds, 0.5, 0.9) * (0.72 + (0.28 * Math.Sin((time * Math.Tau * beat) + (place * 7.0)))) * (1.0 + (0.12 * NebulaStudio.Drift(time, 2.5, place + 0.4))), (glass - 1) * 0.55, 0.5);
        }

        studio.Noise(_ => [new(1_760, 260, 0.6), new(5_600, 2_200, 0.6)], time => 0.012 * hold(time, seconds, 0.3, 0.8) * (0.6 + (0.6 * NebulaStudio.Drift(time, 4.0, 0.2))), 0.0, 0.4);
        return studio.Finish(2.8, 75.0, 0.5);
    }

    private static (float[], float[]) chimes()
    {
        NebulaStudio studio = new(9.0, 42);
        for (int strike = 0; strike < 26; strike++)
        {
            double time = strike * 0.31 * (0.8 + (0.4 * studio.Random()));
            double octave = studio.Random() < 0.3 ? 2.0 : 1.0;
            studio.Strike(time, 880.0 * octave, [new(1.0, 1.0, 2.6, 0.7), new(2.76, 0.55, 1.5, 1.4), new(5.4, 0.34, 0.8, 2.1), new(8.93, 0.18, 0.4)], 0.14 + (0.2 * studio.Random()), 0.75 + (0.2 * studio.Random()), studio.Around() * 0.9, 0.45);
        }

        return studio.Finish(2.6, 72.0);
    }

    private static (float[], float[]) musicBox()
    {
        NebulaStudio studio = new(9.0, 43);
        for (int strike = 0; strike < 14; strike++)
        {
            double time = strike * 0.62;
            studio.Strike(time, 523.2511 * (strike % 4 == 3 ? 2.0 : 1.0), [new(1.0, 1.0, 2.4), new(2.0, 0.12, 1.4), new(6.27, 0.36, 0.55), new(17.5, 0.11, 0.12)], 0.34 + (0.1 * studio.Random()), 0.8, studio.Around() * 0.25, 0.25);
            studio.Strike(time, 1_900.0, [new(1.0, 0.5, 0.02), new(1.83, 0.4, 0.015)], 0.06, 0.9, 0.0, 0.2, 0.0004);
        }

        return studio.Finish(1.6, 48.0);
    }

    private static (float[], float[]) churchBell()
    {
        NebulaStudio studio = new(10.0, 44);
        Partial[] partials = [new(0.5, 0.7, 14.0, 0.35), new(1.0, 1.0, 9.0, 0.6), new(1.183, 0.75, 7.0, 0.8), new(1.506, 0.35, 5.0, 0.7), new(2.0, 0.95, 5.5, 1.1), new(2.514, 0.35, 3.2, 1.0), new(2.662, 0.3, 3.0, 1.4), new(3.011, 0.42, 2.6, 1.2), new(4.166, 0.36, 2.0, 1.9), new(5.433, 0.24, 1.4, 2.2), new(6.796, 0.17, 1.0), new(8.215, 0.11, 0.7)];
        studio.Strike(0.0, 220.0, partials, 0.5, 0.72, 0.0, 0.45, 0.0012);
        studio.Strike(4.9, 220.0, partials, 0.4, 0.6, 0.05, 0.45, 0.0014);
        return studio.Finish(3.4, 85.0, 1.0);
    }

    private static (float[], float[]) bowl()
    {
        NebulaStudio studio = new(10.0, 45);
        studio.Strike(0.0, 220.0, [new(1.0, 1.0, 16.0, 0.9), new(2.71, 0.7, 11.0, 1.7), new(5.02, 0.42, 7.0, 2.6), new(7.86, 0.22, 4.0, 3.4), new(11.1, 0.1, 2.0)], 0.4, 0.42, 0.0, 0.35, 0.004);
        studio.Tone(time => 220.0 * cents(NebulaStudio.Drift(time, 0.3, 0.4) * 1.5), (_, harmonic, _) => harmonic == 1 ? 1.0 : 0.02 / harmonic, time => 0.22 * hold(time - 2.0, 8.0, 3.0, 1.2) * (0.7 + (0.3 * Math.Sin(time * Math.Tau * 1.3))), -0.2, 0.4);
        studio.Tone(time => 220.0 * 2.71 * cents(NebulaStudio.Drift(time, 0.3, 0.9) * 1.5), (_, harmonic, _) => harmonic == 1 ? 1.0 : 0.01, time => 0.1 * hold(time - 2.5, 7.5, 3.0, 1.2) * (0.6 + (0.4 * Math.Sin(time * Math.Tau * 2.1))), 0.3, 0.4);
        return studio.Finish(3.0, 80.0, 0.8);
    }

    private static (float[], float[]) gong()
    {
        NebulaStudio studio = new(10.0, 46);
        for (int side = 0; side < 2; side++)
        {
            List<Partial> partials = [new(1.0, 0.9, 13.0, 0.5), new(1.52, 0.7, 11.0, 0.8)];
            for (int mode = 0; mode < 70; mode++)
            {
                double ratio = 1.9 + (Math.Pow(studio.Random(), 1.5) * 44.0);
                partials.Add(new Partial(ratio, 0.5 / Math.Sqrt(ratio), 9.0 / (1.0 + (0.12 * ratio)), 0.4 + (studio.Random() * 3.0)));
            }

            // Der helle Anteil blüht erst nach dem Schlag auf.
            Partial[] all = [.. partials];
            studio.Strike(0.0, 78.0, [.. all.Where(partial => partial.Ratio < 9.0)], 0.28, 0.45, side == 0 ? -0.6 : 0.6, 0.35, 0.01);
            studio.Strike(0.02, 78.0, [.. all.Where(partial => partial.Ratio >= 9.0)], 0.5, 0.75, side == 0 ? -0.8 : 0.8, 0.35, 0.55);
        }

        return studio.Finish(2.8, 80.0, 1.0);
    }

    private static (float[], float[]) kalimba()
    {
        NebulaStudio studio = new(9.0, 47);
        for (int strike = 0; strike < 9; strike++)
        {
            double time = strike * 0.98;
            studio.Strike(time, 293.6648, [new(1.0, 1.0, 1.9 + (0.3 * studio.Random())), new(2.0, 0.08, 0.9), new(5.4, 0.3, 0.22), new(9.9, 0.14, 0.09)], 0.42, 0.6 + (0.03 * strike), studio.Around() * 0.2, 0.22, 0.0015);
            studio.Strike(time, 210.0, [new(1.0, 0.4, 0.07), new(2.3, 0.3, 0.05), new(4.6, 0.2, 0.03)], 0.2, 0.4, 0.0, 0.2);
        }

        return studio.Finish(1.2, 40.0);
    }

    private static (float[], float[]) marimba()
    {
        NebulaStudio studio = new(9.0, 48);
        for (int strike = 0; strike < 12; strike++)
        {
            double loud = 0.3 + (0.14 * studio.Random());
            studio.Strike(strike * 0.72, 220.0, [new(1.0, 1.0, 1.5), new(3.93, 0.32, 0.5), new(9.24, 0.16, 0.16), new(16.2, 0.07, 0.07)], loud, 0.34 + (0.3 * studio.Random()), studio.Around() * 0.4, 0.3, 0.0022);
        }

        return studio.Finish(1.5, 50.0);
    }

    // ---- Natur ----

    private static (float[], float[]) rain()
    {
        NebulaStudio studio = new(10.0, 51);
        foreach (double pan in (double[])[-0.8, 0.8])
        {
            double place = studio.Random();
            studio.Noise(_ => [new(1_400, 1_600, 0.4), new(5_200, 5_000, 0.75), new(9_500, 6_000, 0.45), new(420, 400, 0.2)], time => 0.05 * (1.0 + (0.2 * NebulaStudio.Drift(time, 0.3, place))), pan, 0.05);
        }

        for (int drop = 0; drop < 900; drop++)
        {
            double size = Math.Pow(studio.Random(), 2.2);
            double tone = 1_100.0 + (5_200.0 * Math.Pow(1.0 - size, 2.0) * studio.Random()) + (600.0 * studio.Random());
            double seconds = 0.012 + (0.05 * size);
            studio.Strike(studio.Random() * 9.9, tone, [new(1.0, 1.0, seconds), new(1.41 + (0.3 * studio.Random()), 0.5, seconds * 0.6), new(2.3, 0.25, seconds * 0.4)], 0.03 + (0.3 * size * size), 0.9, studio.Around(), 0.12, 0.0005);
        }

        return studio.Finish(0.9, 35.0);
    }

    private static (float[], float[]) wind()
    {
        NebulaStudio studio = new(10.0, 52);
        for (int gust = 0; gust < 4; gust++)
        {
            double place = studio.Random();
            double pan = (gust * 0.55) - 0.82;
            double center = 230.0 * Math.Pow(1.75, gust);
            studio.Noise(time => [new(center * Math.Pow(2.0, 0.75 * NebulaStudio.Drift(time, 0.22, place)), center * 0.24, 1.0), new(center * 1.9 * Math.Pow(2.0, 0.6 * NebulaStudio.Drift(time, 0.27, place + 0.3)), center * 0.3, 0.45), new(150.0, 200.0, 0.4)],
                time => 0.2 / (1.0 + (0.5 * gust)) * Math.Pow(Math.Max(0.02, 0.5 + (0.55 * NebulaStudio.Drift(time, 0.2, place + 0.6))), 1.7), pan, 0.25);
        }

        return studio.Finish(1.6, 60.0, 0.6);
    }

    private static (float[], float[]) waves()
    {
        NebulaStudio studio = new(12.0, 53);
        double[] starts = [-1.4, 2.6, 6.9, 10.2];
        for (int wave = 0; wave < starts.Length; wave++)
        {
            foreach (double side in (double[])[-0.75, 0.75])
            {
                double begin = starts[wave] + (studio.Random() * 0.35);
                double place = studio.Random();
                double swell(double time) => time < begin ? 0.0 : Math.Pow(ease((time - begin) / 1.5), 2.0) * Math.Exp(-Math.Max(0.0, time - begin - 1.5) * 0.85);
                studio.Noise(time =>
                {
                    double force = swell(time);
                    return [new(260.0 + (500.0 * force), 500.0, 0.7), new(900.0 + (2_600.0 * force), 2_200.0, 0.7 * force), new(6_500.0, 6_000.0, 0.5 * Math.Pow(force, 2.0) + (0.12 * Math.Exp(-Math.Pow(time - begin - 3.3, 2.0) * 0.8)))];
                }, time => 0.22 * swell(time) * (1.0 + (0.2 * NebulaStudio.Drift(time, 3.0, place))), side, 0.12);
            }
        }

        studio.Noise(_ => [new(130, 160, 0.8), new(420, 400, 0.3)], time => 0.03 * (1.0 + (0.4 * NebulaStudio.Drift(time, 0.2, 0.3))), 0.0, 0.1);
        return studio.Finish(1.2, 55.0, 0.8);
    }

    private static (float[], float[]) fire()
    {
        NebulaStudio studio = new(10.0, 54);
        foreach (double side in (double[])[-0.6, 0.6])
        {
            double place = studio.Random();
            studio.Noise(time => [new(170 + (60 * NebulaStudio.Drift(time, 1.4, place)), 180, 0.9), new(620, 700, 0.35), new(2_600, 2_600, 0.14)], time => 0.06 * (0.7 + (0.5 * NebulaStudio.Drift(time, 2.6, place + 0.4))), side, 0.08);
        }

        double time = 0.0;
        while (time < 9.8)
        {
            // Knistern kommt in Schüben.
            int count = studio.Random() < 0.25 ? 3 + (int)(studio.Random() * 9.0) : 1;
            double pan = studio.Around() * 0.8;
            for (int crack = 0; crack < count; crack++)
            {
                double force = Math.Pow(studio.Random(), 3.0);
                double tone = 900.0 + (4_600.0 * studio.Random());
                studio.Strike(Math.Min(9.9, time + (crack * 0.018 * studio.Random())), tone, [new(1.0, 1.0, 0.006 + (0.02 * force)), new(1.77, 0.7, 0.005), new(2.9, 0.5, 0.004), new(0.31, 0.7 * force, 0.03)], 0.05 + (0.55 * force), 0.95, pan, 0.15, 0.0002);
            }

            time += 0.012 + (0.16 * Math.Pow(studio.Random(), 2.0));
        }

        return studio.Finish(0.7, 30.0);
    }

    private static (float[], float[]) brook()
    {
        NebulaStudio studio = new(10.0, 55);
        studio.Noise(_ => [new(700, 800, 0.4), new(2_600, 2_600, 0.35)], time => 0.018 * (1.0 + (0.3 * NebulaStudio.Drift(time, 0.7, 0.1))), 0.0, 0.1);
        float[] line = new float[(int)(0.16 * SampleRate)];
        for (int bubble = 0; bubble < 1_400; bubble++)
        {
            // Eine Luftblase: kurzer Ton, der im Aufsteigen höher wird.
            double size = studio.Random();
            double tone = 380.0 * Math.Pow(7.0, 1.0 - Math.Pow(size, 0.8));
            double seconds = 0.012 + (0.07 * size * studio.Random());
            double rise = 0.4 + (2.2 * studio.Random());
            double level = (0.03 + (0.2 * Math.Pow(studio.Random(), 2.5))) * (0.5 + size);
            int length = Math.Min(line.Length, (int)(seconds * 2.2 * SampleRate));
            double phase = 0.0;
            for (int index = 0; index < length; index++)
            {
                double at = (double)index / SampleRate;
                line[index] = (float)(Math.Sin(Math.Tau * phase) * level * Math.Min(1.0, index / 40.0) * Math.Exp(-at * 4.6 / seconds) * Math.Min(1.0, (length - index) / 60.0));
                phase += tone * (1.0 + (rise * at / seconds * 0.35)) / SampleRate;
            }

            studio.Place(line.AsSpan(0, length), (int)(studio.Random() * 9.8 * SampleRate), studio.Around() * 0.9, 0.18);
        }

        return studio.Finish(0.9, 38.0);
    }

    private static (float[], float[]) night()
    {
        NebulaStudio studio = new(10.0, 56);
        studio.Noise(_ => [new(260, 260, 0.4), new(4_800, 2_600, 0.25)], time => 0.012 * (1.0 + (0.4 * NebulaStudio.Drift(time, 0.3, 0.6))), 0.0, 0.1);
        for (int cricket = 0; cricket < 5; cricket++)
        {
            double tone = 3_900.0 + (studio.Random() * 1_300.0);
            double pan = (cricket * 0.45) - 0.9;
            double pace = 0.42 + (studio.Random() * 0.4);
            double loud = 0.05 + (0.09 * studio.Random());
            for (double time = studio.Random() * pace; time < 9.8; time += pace * (0.95 + (0.1 * studio.Random())))
            {
                for (int pulse = 0; pulse < 3; pulse++)
                {
                    studio.Strike(Math.Min(9.9, time + (pulse * 0.024)), tone * (1.0 + (studio.Around() * 0.002)), [new(1.0, 1.0, 0.03), new(2.0, 0.16, 0.02), new(1.04, 0.3, 0.025)], loud * (0.6 + (0.2 * pulse)), 1.0, pan, 0.25, 0.006);
                }
            }
        }

        // Ein Käuzchen in der Ferne.
        foreach (double begin in (double[])[1.4, 6.1])
        {
            studio.Tone(time => 415.0 * cents((-45.0 * Math.Pow(Math.Clamp((time - begin) / 1.4, 0.0, 1.0), 2.0)) + (12.0 * Math.Sin(time * 34.0))), (_, harmonic, _) => harmonic == 1 ? 1.0 : 0.06 / (harmonic * harmonic),
                time => time < begin || time > begin + 1.5 ? 0.0 : 0.09 * hold(time - begin, 1.5, 0.12, 0.5) * (time - begin is > 0.42 and < 0.62 ? 0.1 : 1.0), 0.45, 0.9);
        }

        return studio.Finish(2.2, 70.0);
    }

    // ---- Elektronik ----

    private static (float[], float[]) analogSweep()
    {
        NebulaStudio studio = new(9.0, 61);
        for (int oscillator = 0; oscillator < 5; oscillator++)
        {
            double place = studio.Random();
            double detune = (oscillator - 2) * 6.0;
            studio.Tone(time => 110.0 * cents(detune + (NebulaStudio.Drift(time, 0.3, place) * 2.5)), (time, harmonic, tone) =>
            {
                double cutoff = 180.0 * Math.Pow(2.0, 5.6 * (0.5 - (0.5 * Math.Cos(time * Math.Tau / 9.0))));
                double ratio = tone / cutoff;
                double filter = 1.0 / Math.Sqrt(Math.Pow(1.0 - (ratio * ratio), 2.0) + (ratio * ratio * 0.07));
                return 1.0 / harmonic * filter / (1.0 + (ratio * ratio * 0.4));
            }, time => 0.16 * hold(time, 9.0, 0.02, 0.2), (oscillator - 2) * 0.4, 0.12);
        }

        return studio.Finish(1.0, 40.0);
    }

    private static (float[], float[]) frequencyModulation()
    {
        NebulaStudio studio = new(9.0, 62);
        foreach (double side in (double[])[-0.5, 0.5])
        {
            float[] line = new float[(int)(9.0 * SampleRate)];
            double carrier = 0.0;
            double modulator = 0.0;
            double second = 0.0;
            for (int index = 0; index < line.Length; index++)
            {
                double time = (double)index / SampleRate;
                double depth = 0.25 + (2.6 * Math.Pow(0.5 - (0.5 * Math.Cos((time * Math.Tau / 4.5) + (side * 0.6))), 1.5));
                double other = 1.6 * Math.Max(0.0, NebulaStudio.Drift(time, 0.35, side + 0.7));
                line[index] = (float)(0.4 * Math.Sin((Math.Tau * carrier) + (depth * Math.Sin((Math.Tau * modulator) + (other * Math.Sin(Math.Tau * second))))) * hold(time, 9.0, 0.01, 0.2));
                carrier += 110.0 * cents(side * 3.0) / SampleRate;
                modulator += 110.0 / SampleRate;
                second += 330.0 / SampleRate;
            }

            studio.Place(line, 0, side, 0.15);
        }

        return studio.Finish(1.0, 40.0);
    }

    private static (float[], float[]) tape()
    {
        NebulaStudio studio = new(9.6, 63);
        double[] notes = [1.0, 1.5, 2.0, 0.5];
        for (int layer = 0; layer < notes.Length; layer++)
        {
            double ratio = notes[layer];
            double place = studio.Random();
            studio.Tone(time => 220.0 * ratio * cents((9.0 * Math.Sin(time * Math.Tau * 0.62)) + (3.0 * Math.Sin(time * Math.Tau * 6.3)) + (NebulaStudio.Drift(time, 0.8, 0.2) * 6.0)),
                (_, harmonic, tone) => Math.Pow(harmonic, -1.3) * NebulaStudio.Body([new(480, 300, 0.7), new(1_300, 600, 0.5)], tone, 0.35) / (1.0 + Math.Pow(tone / 3_600.0, 3.0)),
                time => 0.2 * hold(time, 9.6, 0.6, 0.9) * (0.7 + (0.35 * NebulaStudio.Drift(time, 0.24, place))) / (1.0 + (0.4 * layer)), (layer * 0.5) - 0.75, 0.4);
        }

        studio.Noise(_ => [new(3_200, 4_000, 0.6), new(9_000, 6_000, 0.35)], _ => 0.004, 0.0, 0.0);
        studio.Process((left, right) =>
        {
            foreach (float[] channel in (float[][])[left, right])
            {
                for (int index = 0; index < channel.Length; index++)
                {
                    channel[index] = MathF.Tanh(channel[index] * 1.8f) * 0.6f;
                }
            }
        });
        return studio.Finish(1.8, 58.0, 0.6);
    }

    private static (float[], float[]) radio()
    {
        NebulaStudio studio = new(10.0, 64);
        foreach (double side in (double[])[-0.4, 0.4])
        {
            double place = studio.Random();
            studio.Noise(time => [new(700 + (400 * NebulaStudio.Drift(time, 0.4, place)), 500, 0.6), new(1_900, 1_400, 0.5)], time => 0.07 * (0.6 + (0.5 * NebulaStudio.Drift(time, 0.7, place + 0.2))), side, 0.05);
        }

        // Träger, der durch die Abstimmung pfeift, und Reste einer Station.
        studio.Tone(time => 260.0 + (1_500.0 * Math.Pow(Math.Abs(NebulaStudio.Drift(time, 0.33, 0.15)), 1.3)), (_, harmonic, _) => harmonic == 1 ? 1.0 : 0.12 / harmonic, time => 0.12 * Math.Max(0.0, 0.4 + (0.6 * NebulaStudio.Drift(time, 0.5, 0.55))), 0.1, 0.1);
        for (double time = 0.3; time < 9.4; time += 0.09 + (studio.Random() * 0.2))
        {
            if (studio.Random() < 0.6)
            {
                studio.Strike(time, 780.0, [new(1.0, 1.0, 0.05 + (0.09 * studio.Random())), new(3.0, 0.2, 0.05)], 0.1 * Math.Max(0.0, 0.5 + NebulaStudio.Drift(time, 0.3, 0.8)), 0.9, -0.2, 0.1, 0.004);
            }
        }

        return studio.Finish(0.6, 25.0);
    }

    private static (float[], float[]) circuit()
    {
        NebulaStudio studio = new(9.0, 65);
        float[] line = new float[(int)(0.3 * SampleRate)];
        double time = 0.0;
        while (time < 8.7)
        {
            double seconds = 0.03 + (0.2 * Math.Pow(studio.Random(), 2.0));
            int length = (int)(seconds * SampleRate);
            double tone = 110.0 * Math.Pow(2.0, Math.Floor(studio.Random() * 5.0)) * (1.0 + (Math.Floor(studio.Random() * 3.0) * 0.5));
            int kind = (int)(studio.Random() * 4.0);
            double level = 0.12 + (0.25 * studio.Random());
            double phase = 0.0;
            double held = 0.0;
            double smooth = 0.0;
            for (int index = 0; index < length; index++)
            {
                double share = (double)index / length;
                double previous = phase;
                phase += tone * (kind == 1 ? Math.Pow(4.0, 1.0 - share) : 1.0) / SampleRate;
                bool isNext = Math.Floor(phase * 8.0) != Math.Floor(previous * 8.0);
                held = kind == 2 && isNext ? studio.Around() : held;
                double value = kind switch { 0 => Math.Sin(Math.Tau * phase) >= 0.0 ? 0.6 : -0.6, 1 => Math.Sin(Math.Tau * phase), 2 => held, _ => Math.Sin(Math.Tau * phase) * Math.Sin(Math.Tau * phase * 7.13) };
                smooth += 0.55 * (value - smooth);
                line[index] = (float)(smooth * level * Math.Min(1.0, index / 30.0) * Math.Min(1.0, (length - index) / 90.0) * (kind == 0 ? 1.0 : 1.0 - (0.6 * share)));
            }

            studio.Place(line.AsSpan(0, length), (int)(time * SampleRate), studio.Around() * 0.8, 0.1);
            time += studio.Random() < 0.35 ? seconds * 0.6 : seconds + (0.12 * studio.Random());
        }

        return studio.Finish(0.7, 30.0);
    }
}
