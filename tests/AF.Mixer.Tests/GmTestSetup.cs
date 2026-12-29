using System.Runtime.CompilerServices;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Tests.Dsp;

namespace AF.Mixer.Tests;

/// <summary>
/// Zeigt dem AF GMSynth in den Tests die mitgelieferte Klangbank im Quellbaum – neben dem Testprogramm liegt sie nicht.
/// </summary>
internal static class GmTestSetup
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        if (GmBundledBankTests.BankPath() is { } path && Path.GetDirectoryName(path) is { } folder)
        {
            GmBankLocator.BuiltInFolder = folder;
            AF.Mixer.Dsp.Instruments.Nebula.BankRecorder.BankProvider = GmBankLocator.OpenBuiltInBank;
        }
    }
}
