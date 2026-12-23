using System.Globalization;
using System.Text;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Audio;

/// <summary>Ein Bereich eines Comps, wie ihn die Analyse braucht.</summary>
/// <param name="FilePath">Datei des Takes, der hier spielt.</param>
/// <param name="StartSeconds">Beginn in der Zeit des aktiven Takes (Sekunden ab Anfang seiner Datei).</param>
/// <param name="EndSeconds">Ende in derselben Zeit.</param>
/// <param name="ShiftSeconds">Stelle in der Datei dieses Takes = Zeit des aktiven Takes + Versatz.</param>
/// <param name="Repairs">Reparaturen dieses Takes.</param>
public sealed record CompPart(string FilePath, double StartSeconds, double EndSeconds, double ShiftSeconds, IReadOnlyList<AudioRepair> Repairs);

/// <summary>
/// Setzt aus den Bereichen eines Comps die Aufnahme zusammen, die wirklich erklingt – in der Zeit des aktiven Takes.
/// Anschläge, Tonhöhe und Spektrum untersuchen so das, was man hört, und nicht nur einen der Takes.
/// </summary>
public static class CompSource
{
    /// <summary>Überblendung zwischen zwei Bereichen, damit die Naht kein Anschlag ist.</summary>
    private const double CrossfadeSeconds = 0.005;

    /// <summary>Schlüssel für Zwischenspeicher: ändert sich, sobald sich ein Bereich ändert.</summary>
    /// <param name="parts">Bereiche.</param>
    public static string Key(IReadOnlyList<CompPart> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        StringBuilder key = new();
        foreach (CompPart part in parts)
        {
            key.Append(CultureInfo.InvariantCulture, $"{part.FilePath}@{part.StartSeconds:0.0000}-{part.EndSeconds:0.0000}+{part.ShiftSeconds:0.0000}");
            key.Append(ClipAudioRenderer.EditKey(part.Repairs, [])).Append('\n');
        }

        return key.ToString();
    }

    /// <summary>Fügt die Bereiche zusammen (rechnet und liest Dateien: nur im Hintergrund aufrufen).</summary>
    /// <param name="activeFilePath">Datei des aktiven Takes; ihre Abtastrate gilt für das Ergebnis.</param>
    /// <param name="parts">Bereiche, nach Beginn sortiert.</param>
    public static AudioSource Compose(string activeFilePath, IReadOnlyList<CompPart> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        AudioSource active = AudioSourceCache.Shared.Load(activeFilePath);
        double sampleRate = active.SampleRate;
        int length = parts.Count == 0 ? 0 : (int)Math.Ceiling(Math.Max(0.0, parts[^1].EndSeconds) * sampleRate);
        float[] left = new float[length];
        float[] right = new float[length];
        int halfFade = Math.Max(1, (int)(CrossfadeSeconds * sampleRate / 2.0));
        Dictionary<string, AudioSource> takes = [];
        for (int partIndex = 0; partIndex < parts.Count; partIndex++)
        {
            CompPart part = parts[partIndex];
            string takeKey = part.FilePath + ClipAudioRenderer.EditKey(part.Repairs, []);
            if (!takes.TryGetValue(takeKey, out AudioSource? take))
            {
                take = AudioRepairProcessor.Apply(AudioSourceCache.Shared.Load(part.FilePath), part.Repairs);
                take = Math.Abs(take.SampleRate - sampleRate) < 0.5 ? take : AudioProcessing.Resample(take, sampleRate);
                takes[takeKey] = take;
            }

            bool fadesIn = partIndex > 0;
            bool fadesOut = partIndex < parts.Count - 1;
            int start = (int)Math.Round(part.StartSeconds * sampleRate);
            int end = (int)Math.Round(part.EndSeconds * sampleRate);
            int first = Math.Max(0, fadesIn ? start - halfFade : start);
            int last = Math.Min(length, fadesOut ? end + halfFade : end);
            long shift = (long)Math.Round(part.ShiftSeconds * sampleRate);
            for (int frame = first; frame < last; frame++)
            {
                long sourceFrame = frame + shift;
                if (sourceFrame < 0 || sourceFrame >= take.FrameCount)
                {
                    continue;
                }

                float weight = 1f;
                if (fadesIn && frame < start + halfFade)
                {
                    weight = (frame - start + halfFade) / (2f * halfFade);
                }

                if (fadesOut && frame > end - halfFade)
                {
                    weight *= (end + halfFade - frame) / (2f * halfFade);
                }

                left[frame] += take.Left[sourceFrame] * weight;
                right[frame] += take.Right[sourceFrame] * weight;
            }
        }

        return new AudioSource(left, right, sampleRate);
    }
}
