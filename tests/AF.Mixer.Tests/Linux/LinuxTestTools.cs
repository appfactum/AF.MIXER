using System.Runtime.InteropServices;

namespace AF.Mixer.Tests.Linux;

/// <summary>Was die Linux-Tests vom System brauchen; fehlt es, werden sie übersprungen statt zu scheitern.</summary>
internal static class LinuxTestTools
{
    /// <summary>Tonserver mit dem virtuellen Gerät „karte“ (siehe .github/workflows/linux.yml).</summary>
    public static bool HasSoundServer { get; } = run("pactl", "list short sinks").Contains("karte", StringComparison.Ordinal);

    /// <summary>Laufendes JACK.</summary>
    public static bool HasJack { get; } = run("jack_lsp", string.Empty).Contains("system:playback_1", StringComparison.Ordinal);

    /// <summary>Fenstersystem.</summary>
    public static bool HasDisplay { get; } = run("xdpyinfo", string.Empty).Length > 0;

    /// <summary>Virtuelle Soundkarte des Kerns (Modul snd-aloop): Was hineingeht, kommt am anderen Ende heraus.</summary>
    public static bool HasLoopback { get; } = Directory.Exists("/proc/asound/Loopback");

    /// <summary>MIDI-Sequencer des Kerns.</summary>
    public static bool HasSequencer { get; } = File.Exists("/dev/snd/seq");

    /// <summary>Sinus, verschachtelt stereo; die Phase läuft über die Aufrufe weiter.</summary>
    public static Action<Span<float>> Sine(double frequency, double sampleRate, float level)
    {
        double phase = 0.0;
        return samples =>
        {
            for (int index = 0; index + 1 < samples.Length; index += 2)
            {
                samples[index] = samples[index + 1] = (float)Math.Sin(phase * 2.0 * Math.PI) * level;
                phase += frequency / sampleRate;
                phase -= Math.Floor(phase);
            }
        };
    }

    /// <summary>Anteil einer Frequenz an einem verschachtelten Stereo-Signal (Pegel der linken Spur).</summary>
    public static double LevelAt(double frequency, double sampleRate, ReadOnlySpan<float> samples)
    {
        double real = 0.0;
        double imaginary = 0.0;
        int frameCount = samples.Length / 2;
        for (int frame = 0; frame < frameCount; frame++)
        {
            double angle = 2.0 * Math.PI * frequency * frame / sampleRate;
            real += samples[frame * 2] * Math.Cos(angle);
            imaginary += samples[frame * 2] * Math.Sin(angle);
        }

        return 2.0 * Math.Sqrt((real * real) + (imaginary * imaginary)) / Math.Max(1, frameCount);
    }

    /// <summary>Wartet, bis eine Bedingung gilt.</summary>
    public static bool WaitFor(Func<bool> isTrue, double seconds = 8.0)
    {
        long start = Stopwatch.GetTimestamp();
        while (!isTrue())
        {
            if (Stopwatch.GetElapsedTime(start).TotalSeconds > seconds)
            {
                return false;
            }

            Thread.Sleep(20);
        }

        return true;
    }

    /// <summary>Ausgabe eines Programms; leer, wenn es fehlt oder scheitert.</summary>
    public static string Output(string program, string arguments) => run(program, arguments);

    private static string run(string program, string arguments)
    {
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
            string output = process?.StandardOutput.ReadToEnd() ?? string.Empty;
            return process?.WaitForExit(5_000) == true && process.ExitCode == 0 ? output : string.Empty;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return string.Empty;
        }
    }
}

/// <summary>Test, der einen Tonserver braucht.</summary>
public sealed class SoundServerFactAttribute : FactAttribute
{
    /// <summary>Überspringt ohne Tonserver.</summary>
    public SoundServerFactAttribute() => Skip = LinuxTestTools.HasSoundServer ? null : "no PipeWire/PulseAudio with sink „karte“";
}

/// <summary>Test, der die virtuelle Soundkarte des Kerns braucht.</summary>
public sealed class LoopbackFactAttribute : FactAttribute
{
    /// <summary>Überspringt ohne Modul snd-aloop.</summary>
    public LoopbackFactAttribute() => Skip = LinuxTestTools.HasLoopback ? null : "no snd-aloop";
}

/// <summary>Test, der JACK braucht.</summary>
public sealed class JackFactAttribute : FactAttribute
{
    /// <summary>Überspringt ohne JACK.</summary>
    public JackFactAttribute() => Skip = LinuxTestTools.HasJack ? null : "no JACK server";
}

/// <summary>Test, der ein Fenstersystem braucht.</summary>
public sealed class DisplayFactAttribute : FactAttribute
{
    /// <summary>Überspringt ohne X-Server.</summary>
    public DisplayFactAttribute() => Skip = LinuxTestTools.HasDisplay ? null : "no X server";
}

/// <summary>Test, der den MIDI-Sequencer braucht.</summary>
public sealed class SequencerFactAttribute : FactAttribute
{
    /// <summary>Überspringt ohne Sequencer.</summary>
    public SequencerFactAttribute() => Skip = LinuxTestTools.HasSequencer ? null : "no ALSA sequencer";
}

/// <summary>Tests mit echten Geräten laufen nacheinander.</summary>
[CollectionDefinition(nameof(LinuxDevices), DisableParallelization = true)]
public sealed class LinuxDevices;
