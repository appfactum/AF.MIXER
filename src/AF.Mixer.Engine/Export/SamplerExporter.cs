using System.Globalization;
using System.Text;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Engine.Export;

/// <summary>
/// Schreibt einen Klang des AF Sampler als offenes SFZ-Instrument: eine .sfz-Datei und daneben einen Ordner mit den
/// WAV-Dateien (je Zone der gespielte Ausschnitt, gleiche Ausschnitte nur einmal). Chops werden mit ihren Stems,
/// rückwärts usw. so geschrieben, wie sie klingen. Außerhalb des Audio-Threads aufrufen.
/// </summary>
public static class SamplerExporter
{
    /// <summary>Exportiert; liefert den Pfad der .sfz-Datei.</summary>
    /// <param name="parameters">Klang.</param>
    /// <param name="folder">Zielordner.</param>
    /// <param name="name">Name des Instruments (Dateiname).</param>
    public static string ExportSfz(SamplerParameters parameters, string folder, string name)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        SamplerPrepared prepared = SamplerZoneBuilder.Build(parameters);
        string safeName = SafeName(string.IsNullOrWhiteSpace(name) ? "AF Sampler" : name);
        string samplesFolderName = safeName + " samples";
        string samplesFolder = Path.Combine(folder, samplesFolderName);
        Directory.CreateDirectory(samplesFolder);

        Dictionary<(SampleData Data, long Start, long End), string> written = [];
        StringBuilder text = new();
        text.Append(CultureInfo.InvariantCulture, $"// {name} – exportiert von AF.MIXER (AF Sampler)\n");
        text.Append("<control>\n");
        text.Append(CultureInfo.InvariantCulture, $"default_path={samplesFolderName}/\n\n");
        text.Append("<group>\n\n");
        foreach (SampleZone zone in prepared.Zones)
        {
            (SampleData Data, long Start, long End) key = (zone.Sample, zone.StartIndex, zone.EndIndex);
            if (!written.TryGetValue(key, out string? fileName))
            {
                fileName = UniqueFileName(samplesFolder, SafeName(zone.Sample.Name), written.Count + 1);
                WriteWave(Path.Combine(samplesFolder, fileName), zone.Sample, zone.StartIndex, zone.EndIndex);
                written[key] = fileName;
            }

            AppendRegion(text, zone, fileName);
        }

        string sfzPath = Path.Combine(folder, safeName + ".sfz");
        File.WriteAllText(sfzPath, text.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return sfzPath;
    }

    private static void AppendRegion(StringBuilder text, SampleZone zone, string fileName)
    {
        CultureInfo invariant = CultureInfo.InvariantCulture;
        long length = zone.EndIndex - zone.StartIndex;
        text.Append(invariant, $"<region> sample={fileName}");
        text.Append(invariant, $" lokey={zone.LowKey} hikey={zone.HighKey} pitch_keycenter={zone.RootKey.ToString("0.##", invariant)}");
        text.Append(invariant, $" lovel={zone.LowVelocity} hivel={zone.HighVelocity}");
        if (Math.Abs(zone.TuneCents) > 0.001)
        {
            text.Append(invariant, $" tune={zone.TuneCents.ToString("0.##", invariant)}");
        }

        if (Math.Abs(zone.VolumeDecibels) > 0.001)
        {
            text.Append(invariant, $" volume={zone.VolumeDecibels.ToString("0.##", invariant)}");
        }

        if (Math.Abs(zone.Pan) > 0.001)
        {
            text.Append(invariant, $" pan={(zone.Pan * 100.0).ToString("0.#", invariant)}");
        }

        text.Append(invariant, $" amp_veltrack={(zone.VelocityTracking * 100.0).ToString("0.#", invariant)}");
        text.Append(" loop_mode=").Append(zone.LoopMode switch
        {
            SampleLoopMode.OneShot => "one_shot",
            SampleLoopMode.Continuous => "loop_continuous",
            SampleLoopMode.Sustain => "loop_sustain",
            _ => "no_loop",
        });
        if (zone.LoopMode is SampleLoopMode.Continuous or SampleLoopMode.Sustain)
        {
            text.Append(invariant, $" loop_start={zone.LoopStartIndex - zone.StartIndex} loop_end={zone.LoopEndIndex - zone.StartIndex - 1}");
            if (zone.LoopCrossfadeLength > 0)
            {
                text.Append(invariant, $" loop_crossfade={((double)zone.LoopCrossfadeLength / zone.Sample.SampleRate).ToString("0.####", invariant)}");
            }
        }

        text.Append(invariant, $" ampeg_attack={zone.AttackSeconds.ToString("0.####", invariant)} ampeg_decay={zone.DecaySeconds.ToString("0.####", invariant)}");
        text.Append(invariant, $" ampeg_sustain={(zone.SustainLevel * 100.0).ToString("0.#", invariant)} ampeg_release={zone.ReleaseSeconds.ToString("0.####", invariant)}");
        if (zone.FilterCutoffHz > 0.0)
        {
            string type = zone.FilterType switch
            {
                SampleFilterType.HighPass => "hpf_2p",
                SampleFilterType.BandPass => "bpf_2p",
                _ => "lpf_2p",
            };
            double resonance = 20.0 * Math.Log10(Math.Max(0.5, zone.FilterQuality) / 0.707);
            text.Append(invariant, $" fil_type={type} cutoff={zone.FilterCutoffHz.ToString("0.#", invariant)} resonance={Math.Max(0.0, resonance).ToString("0.#", invariant)}");
        }

        if (zone.GroupNumber > 0)
        {
            text.Append(invariant, $" group={zone.GroupNumber}");
        }

        if (zone.OffByGroupNumber > 0)
        {
            text.Append(invariant, $" off_by={zone.OffByGroupNumber}");
        }

        if (zone.SequenceLength > 1)
        {
            text.Append(invariant, $" seq_length={zone.SequenceLength} seq_position={zone.SequencePosition}");
        }

        if (zone.Trigger == SampleTrigger.Release)
        {
            text.Append(" trigger=release");
        }

        if (zone.CrossfadeInHighVelocity > zone.CrossfadeInLowVelocity)
        {
            text.Append(invariant, $" xfin_lovel={zone.CrossfadeInLowVelocity} xfin_hivel={zone.CrossfadeInHighVelocity}");
        }

        if (zone.CrossfadeOutHighVelocity > zone.CrossfadeOutLowVelocity && zone.CrossfadeOutLowVelocity < 127)
        {
            text.Append(invariant, $" xfout_lovel={zone.CrossfadeOutLowVelocity} xfout_hivel={zone.CrossfadeOutHighVelocity}");
        }

        if (zone.VelocityCurve is { Length: 128 } curve)
        {
            for (int velocity = 0; velocity < 128; velocity += 16)
            {
                text.Append(invariant, $" amp_velcurve_{velocity}={curve[velocity].ToString("0.###", invariant)}");
            }

            text.Append(invariant, $" amp_velcurve_127={curve[127].ToString("0.###", invariant)}");
        }

        // Ein- und Ausblenden (kein SFZ-Opcode) sind in die WAV-Datei eingerechnet.
        text.Append(invariant, $" // {length} Samples\n");
    }

    private static void WriteWave(string path, SampleData data, long start, long end)
    {
        int from = (int)Math.Clamp(start, 0, data.Samples.Length);
        int to = (int)Math.Clamp(end <= 0 ? data.Samples.Length : end, from, data.Samples.Length);
        int channels = data.RightSamples is null ? 1 : 2;
        float[] interleaved = new float[(to - from) * channels];
        for (int index = from; index < to; index++)
        {
            int target = (index - from) * channels;
            interleaved[target] = data.Samples[index];
            if (data.RightSamples is { } right)
            {
                interleaved[target + 1] = right[index];
            }
        }

        using WaveFileWriter writer = new(path, data.SampleRate, channels, WaveSampleFormat.Pcm24);
        writer.WriteInterleavedSamples(interleaved);
    }

    private static string UniqueFileName(string folder, string baseName, int number)
    {
        string name = (string.IsNullOrEmpty(baseName) ? "Zone" : baseName) + ".wav";
        if (!File.Exists(Path.Combine(folder, name)))
        {
            return name;
        }

        for (int suffix = number; ; suffix++)
        {
            string candidate = string.Create(CultureInfo.InvariantCulture, $"{baseName} {suffix}.wav");
            if (!File.Exists(Path.Combine(folder, candidate)))
            {
                return candidate;
            }
        }
    }

    private static string SafeName(string name)
        => string.Concat(name.Select(character => Path.GetInvalidFileNameChars().Contains(character) || character is '/' or '\\' ? '_' : character)).Trim();
}
