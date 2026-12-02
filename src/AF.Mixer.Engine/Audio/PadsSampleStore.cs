using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Export;

namespace AF.Mixer.Engine.Audio;

/// <summary>
/// Legt aufgenommene, gerechnete und aufgeräumte Klänge als WAV-Dateien (32 Bit Gleitkomma) ab und weist sie einem
/// Pad zu – so bleiben Kits zerstörungsfrei und lassen sich mit dem Projekt speichern. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class PadsSampleStore
{
    /// <summary>Speichert einen Klang in einem Ordner unter einem freien Namen; liefert den Pfad.</summary>
    public static string Save(PadSample sample, string folder, string name)
    {
        ArgumentNullException.ThrowIfNull(sample);
        Directory.CreateDirectory(folder);
        string safeName = string.Concat((string.IsNullOrWhiteSpace(name) ? "Pad" : name).Select(character => Path.GetInvalidFileNameChars().Contains(character) ? '_' : character)).Trim();
        string path = Path.Combine(folder, safeName + ".wav");
        for (int number = 2; File.Exists(path); number++)
        {
            path = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{safeName} {number}.wav"));
        }

        int channels = sample.IsStereo ? 2 : 1;
        float[] interleaved = new float[sample.Length * channels];
        for (int index = 0; index < sample.Length; index++)
        {
            interleaved[index * channels] = sample.Left[index];
            if (sample.Right is { } right)
            {
                interleaved[(index * channels) + 1] = right[index];
            }
        }

        using (WaveFileWriter writer = new(path, sample.SampleRate, channels))
        {
            writer.WriteInterleavedSamples(interleaved);
        }

        PadSamples.Store("file:" + path, sample with { Name = Path.GetFileNameWithoutExtension(path) });
        return path;
    }

    /// <summary>Speichert einen Klang und legt ihn als einzige Ebene auf ein Pad; liefert den Pfad.</summary>
    public static string SaveToPad(PadsParameters kit, int padIndex, PadSample sample, string folder, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(kit);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)padIndex, (uint)PadsParameters.PadCount, nameof(padIndex));
        string path = Save(sample, folder, name ?? sample.Name);
        PadSettings pad = kit.Pads[padIndex];
        pad.Name = Path.GetFileNameWithoutExtension(path);
        pad.Layers = [new PadLayerSettings { Source = PadLayerSource.File, FilePath = path }];
        pad.LayerMode = PadLayerMode.Velocity;
        return path;
    }
}
