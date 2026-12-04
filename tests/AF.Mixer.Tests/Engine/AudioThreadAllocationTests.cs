using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Examples;

namespace AF.Mixer.Tests.Engine;

/// <summary>
/// Der Audio-Thread darf beim Abspielen keinen Speicher anfordern: Jede Anforderung führt früher oder später zu einer
/// Speicherbereinigung, die alle Threads anhält – bei kleinen Puffern hörbar als Knackser.
/// </summary>
/// <remarks>
/// Läuft allein (wie die Rechenzeit-Tests): Parallel zu anderen Tests braucht die Laufzeit länger, um den Code im
/// Hintergrund fertig zu optimieren, und die Messung trifft dann noch vorübergehende Anforderungen.
/// </remarks>
[Collection(CpuBudgetGroup.Name)]
public class AudioThreadAllocationTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void Playback_DoesNotAllocateOnTheAudioThread()
    {
        float[] block = new float[BlockSize * 2];
        foreach (ExampleProjectInfo info in ExampleProjects.All)
        {
            ProjectDocument project = ExampleProjects.Create(info.Kind, key => key);
            using PlaybackEngine engine = new(project, workerThreadCount: 0);
            engine.Prepare(SampleRate, BlockSize);
            engine.Play();

            // Einschwingen: Stimmen, Puffer und Tabellen werden beim ersten Gebrauch angelegt.
            for (int index = 0; index < SampleRate * 3 / BlockSize; index++)
            {
                engine.RenderInterleaved(block);
            }

            // Gemessen wird der eingeschwungene Zustand. Läuft der Test mitten in einem großen Testlauf, ist der Code der
            // Wiedergabe manchmal noch nicht fertig optimiert (die Laufzeit übersetzt im Hintergrund nach) und legt dann
            // vorübergehend kleine Objekte an, die optimiert auf dem Stack liegen. Deshalb: mehrere Messungen mit
            // einer kurzen Pause davor; eine echte Zuweisung je Block fiele in jeder Messung auf. Auf langsamen Build-Rechnern
            // (Windows-Build auf GitHub) dauert das Nachübersetzen länger: deshalb bis zu fünf Messungen.
            long allocated = long.MaxValue;
            for (int attempt = 0; attempt < 5 && allocated >= 2_048; attempt++)
            {
                if (attempt > 0)
                {
                    Thread.Sleep(500);
                }

                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int index = 0; index < SampleRate * 6 / BlockSize; index++)
                {
                    engine.RenderInterleaved(block);
                }

                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Assert.True(allocated < 2_048, $"{info.Kind}: {allocated} bytes allocated on the audio thread in 6 s of playback");
        }
    }
}
