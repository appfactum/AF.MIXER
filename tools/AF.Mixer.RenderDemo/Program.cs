using System.Globalization;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.RenderDemo;

// Rendert das Instrument-Demo in eine WAV-Datei und speichert das Projekt als .afmix.
// Aufruf: AF.Mixer.RenderDemo [Ausgabeordner] [--stems]
// Mit --stems wird zusätzlich jede Spur einzeln gerendert (Pegelkontrolle der Instrumente).

if (args.Contains("--calibrate"))
{
    // Pegel-Abgleich der Werks-Presets: gibt die Tabelle für InstrumentLevelCalibration aus.
    foreach (InstrumentKindInfo kindInfo in InstrumentCatalog.Kinds.Where(info => info.Kind != InstrumentKind.Sampler))
    {
        foreach (InstrumentPresetInfo preset in InstrumentCatalog.PresetsFor(kindInfo.Kind))
        {
            TrackDefinition probe = new() { InstrumentKind = kindInfo.Kind, PresetIdentifier = preset.Identifier };
            double measured = InstrumentLevelCalibration.MeasurePhraseLoudness(kindInfo.Kind, preset.Identifier);
            double raw = measured - InstrumentLevelCalibration.TrimDecibels(probe);
            Console.WriteLine($"        [\"{preset.Identifier}\"] = {Math.Round(InstrumentLevelCalibration.TargetLufs - raw, 1).ToString("0.0", CultureInfo.InvariantCulture)}, // {raw.ToString("0.0", CultureInfo.InvariantCulture)} LUFS, now {measured.ToString("0.0", CultureInfo.InvariantCulture)}");
        }
    }

    return;
}

if (args.Contains("--audit"))
{
    // Klang-Messung aller Werks-Presets (Etappe 9): Pegel, Knacken, Aliasing, Ausklang, Rechenzeit.
    Console.WriteLine($"{"Preset",-34} {"RMS",6} {"Peak",6} {"DC",8} {"OnClk",6} {"RelClk",6} {"Alias",6} {"Tail",6} {"RT x",6}");
    foreach (SoundAuditResult result in SoundAudit.Run())
    {
        Console.WriteLine($"{result.Kind + "/" + result.Preset,-34} {result.RmsDecibels,6:F1} {result.PeakDecibels,6:F1} {result.DcOffset,8:F5} {result.OnsetClickDecibels,6:F1} {result.ReleaseClickDecibels,6:F1} {result.AliasDecibels,6:F1} {result.TailDecibels,6:F0} {result.RealtimeFactor,6:F0}");
    }

    return;
}

string outputDirectory = args.Length > 0 && !args[0].StartsWith("--", StringComparison.Ordinal) ? args[0] : Directory.GetCurrentDirectory();
bool shouldRenderStems = args.Contains("--stems");
Directory.CreateDirectory(outputDirectory);

ProjectDocument demoProject = DemoProjectFactory.CreateInstrumentShowcase();
string projectFilePath = Path.Combine(outputDirectory, "AF.Mixer-Instrument-Showcase" + ProjectSerializer.FileExtension);
string waveFilePath = Path.Combine(outputDirectory, "AF.Mixer-Instrument-Showcase.wav");

await ProjectSerializer.SaveAsync(demoProject, projectFilePath).ConfigureAwait(false);
OfflineRenderResult renderResult = OfflineRenderer.RenderToWaveFile(demoProject, waveFilePath);

Console.WriteLine($"Project / Projekt:   {projectFilePath}");
Console.WriteLine($"Audio:               {waveFilePath}");
Console.WriteLine($"Length / Länge:      {renderResult.AudioDuration.TotalSeconds:F1} s");
Console.WriteLine($"Render time:         {renderResult.RenderDuration.TotalSeconds:F2} s ({renderResult.RealtimeFactor:F1}x realtime, {renderResult.WorkerThreadCount} worker threads)");
Console.WriteLine($"Peak / Spitzenpegel: {ToDecibels(renderResult.PeakLevel):F1} dBFS");

if (shouldRenderStems)
{
    foreach (TrackDefinition soloTrack in demoProject.Tracks)
    {
        foreach (TrackDefinition track in demoProject.Tracks)
        {
            track.IsSoloed = ReferenceEquals(track, soloTrack);
        }

        string stemPath = Path.Combine(outputDirectory, $"Stem-{soloTrack.Name.Replace(' ', '-')}.wav");
        OfflineRenderResult stemResult = OfflineRenderer.RenderToWaveFile(demoProject, stemPath);
        Console.WriteLine($"  {soloTrack.Name,-10} {soloTrack.InstrumentKind,-14} peak {ToDecibels(stemResult.PeakLevel):F1} dBFS, {stemResult.RealtimeFactor:F1}x realtime");
    }
}

static double ToDecibels(float level) => 20.0 * Math.Log10(Math.Max(level, 1e-9f));
