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
        for (int index = 0; index < 5 && (main.IsAlive || instrument.IsAlive); index++)
        {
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
