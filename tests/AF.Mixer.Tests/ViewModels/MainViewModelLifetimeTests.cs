using System.Runtime.CompilerServices;
using AF.Mixer.ViewModels;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Ein beendetes Hauptfenster-Modell gibt seinen Speicher frei (Engine, Spuren, Instrumente).</summary>
public sealed class MainViewModelLifetimeTests
{
    [Fact]
    public void DisposedMainViewModel_IsNotKeptAlive()
    {
        Create();
        (WeakReference main, WeakReference instrument) = Create();
        // Hintergrundaufgaben des Modells (z. B. Plugin-Suche, Wellenformen) können es noch einen Moment halten; auf einem
        // langsamen Build-Rechner länger. Deshalb bis zu dreißig Sekunden lang aufräumen lassen. Eine echte Festhaltung (etwa
        // durch ein statisches Ereignis) bleibt für immer und fällt trotzdem auf.
        for (int index = 0; index < 300 && (main.IsAlive || instrument.IsAlive); index++)
        {
            if (index >= 5)
            {
                Thread.Sleep(100);
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        // Früher hielt die Anmeldung am statischen Plugin-Ereignis jedes Modell samt Engine für immer fest.
        Assert.False(main.IsAlive);
        Assert.False(instrument.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Main, WeakReference Instrument) Create()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        return (new WeakReference(main), new WeakReference(main.Tracks[0].Runtime.InstrumentNode.Instrument));
    }
}
