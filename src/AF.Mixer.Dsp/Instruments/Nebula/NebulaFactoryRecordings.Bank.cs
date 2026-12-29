namespace AF.Mixer.Dsp.Instruments.Nebula;

// Echte Instrumente, gespielt von AF GMSynth aus der mitgelieferten Klangbank.
public static partial class NebulaFactoryRecordings
{
    // Spielt mit der Bank; ohne Bank entsteht die Aufnahme wie früher durch Rechnen.
    private static (float[], float[]) sampled(double seconds, uint seed, double roomSeconds, double roomSize, Func<NebulaStudio, bool> perform, Func<(float[], float[])> calculated, double fadeOut = 0.25)
    {
        NebulaStudio studio = new(seconds, seed);
        return perform(studio) ? studio.Finish(roomSeconds, roomSize, fadeOut) : calculated();
    }

    // Drei Bogenstriche oder Atemzüge, die ineinander übergehen: weich, kräftig, mittel.
    private static BankNote[] strokes(double pan = 0.0, double cents = 0.0, double delay = 0.0)
        => [new(0.0, 0.74, 3.1, pan, cents), new(2.92 + delay, 0.88, 3.1, pan, cents), new(5.84 + delay, 0.8, 3.16 - delay, pan, cents)];

    private static BankNote[] repeated(NebulaStudio studio, int count, double gap, double softest, double loudest, double held)
        => [.. Enumerable.Range(0, count).Select(note => new BankNote(note * gap, softest + ((loudest - softest) * (note * 0.618_034 % 1.0)), held, studio.Around() * 0.15))];

    private static (float[], float[]) sampledCello() => sampled(9.0, 21, 1.5, 50.0, studio => BankRecorder.Play(studio, 0, 42, 45, strokes(), 0.25, 6.0, blends: true), () => bowed(110.0, 1, 21), 0.4);

    private static (float[], float[]) sampledViolin() => sampled(9.0, 22, 1.5, 50.0, studio => BankRecorder.Play(studio, 0, 40, 69, strokes(), 0.25, -4.0, blends: true), () => bowed(440.0, 1, 22), 0.4);

    private static (float[], float[]) sampledEnsemble() => sampled(9.0, 23, 2.3, 68.0,
        studio => BankRecorder.Play(studio, 0, 48, 57, [.. strokes(-0.45, -4.0), .. strokes(0.45, 4.0, 0.13)], 0.4, 8.0, blends: true), () => bowed(220.0, 9, 23), 0.4);

    private static (float[], float[]) sampledGuitar() => sampled(9.0, 24, 1.4, 45.0, studio => BankRecorder.Play(studio, 0, 24, 52, repeated(studio, 6, 1.3, 0.68, 0.92, 2.4), 0.12), guitar);

    private static (float[], float[]) sampledHarp() => sampled(9.0, 25, 2.4, 70.0, studio => BankRecorder.Play(studio, 0, 46, 60, repeated(studio, 9, 0.95, 0.68, 0.92, 2.4), 0.25, 1.0), harp);

    private static (float[], float[]) sampledPiano() => sampled(9.0, 26, 2.2, 62.0,
        studio => BankRecorder.Play(studio, 0, 0, 57, [new(0.0, 0.5, 3.4), new(2.2, 0.56, 3.4), new(4.4, 0.6, 3.4), new(6.6, 0.64, 3.4)], 0.28, 3.0, 0.38), piano);

    private static (float[], float[]) sampledFlute() => sampled(9.0, 31, 1.9, 58.0, studio => BankRecorder.Play(studio, 0, 73, 69, strokes(), 0.32, -4.0, blends: true), flute);

    private static (float[], float[]) sampledBamboo() => sampled(9.0, 32, 3.0, 80.0, studio => BankRecorder.Play(studio, 0, 77, 62, strokes(), 0.5, 1.0, blends: true), bamboo);

    private static (float[], float[]) sampledClarinet() => sampled(9.0, 33, 1.9, 58.0, studio => BankRecorder.Play(studio, 0, 71, 57, strokes(), 0.32, 1.0, blends: true), clarinet);

    private static (float[], float[]) sampledHorn() => sampled(9.0, 34, 1.9, 58.0, studio => BankRecorder.Play(studio, 0, 60, 53, strokes(), 0.45, -3.0, blends: true), horn);

    private static (float[], float[]) sampledOrgan() => sampled(9.0, 35, 4.2, 92.0, studio => BankRecorder.Play(studio, 0, 19, 57, [new(0.0, 0.8, 8.9)], 0.6, -6.0), organ, 0.8);

    // „Aah“, dazwischen „Ooh“: links und rechts leicht verschoben, wie zwei Gruppen.
    private static (float[], float[]) sampledChoir() => sampled(10.0, 5, 2.8, 78.0, studio =>
        BankRecorder.Play(studio, 0, 52, 57, [new(0.0, 0.7, 4.0, -0.4, -4.0), new(0.09, 0.7, 4.0, 0.4, 4.0), new(6.3, 0.75, 3.7, -0.4, -4.0), new(6.42, 0.75, 3.58, 0.4, 4.0)], 0.45, 36.0, blends: true)
        && BankRecorder.Play(studio, 0, 53, 57, [new(3.7, 0.82, 2.9, -0.4, -4.0), new(3.8, 0.82, 2.9, 0.4, 4.0)], 0.45, 0.0, blends: true), choir, 0.6);

    private static (float[], float[]) sampledMusicBox() => sampled(9.0, 43, 1.6, 48.0, studio => BankRecorder.Play(studio, 0, 10, 72, repeated(studio, 20, 0.45, 0.7, 0.92, 1.5), 0.3), musicBox);

    private static (float[], float[]) sampledBell() => sampled(10.0, 44, 3.4, 85.0, studio => BankRecorder.Play(studio, 8, 14, 57, [new(0.0, 0.9, 4.9), new(4.9, 0.7, 4.9)], 0.4), churchBell, 1.0);

    private static (float[], float[]) sampledKalimba() => sampled(9.0, 47, 1.2, 40.0, studio => BankRecorder.Play(studio, 0, 108, 62, repeated(studio, 24, 0.375, 0.7, 0.92, 1.0), 0.25), kalimba);

    private static (float[], float[]) sampledMarimba() => sampled(9.0, 48, 1.5, 50.0, studio => BankRecorder.Play(studio, 0, 12, 57, repeated(studio, 16, 0.55, 0.68, 0.92, 1.2), 0.3), marimba);
}
