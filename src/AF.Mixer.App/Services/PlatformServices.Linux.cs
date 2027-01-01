using AF.Mixer.Audio.Linux;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.App.Services;

/// <summary>Dienste, die vom System abhängen; diese Fassung ist die für Linux (PipeWire/PulseAudio, ALSA, JACK, libsndfile, eSpeak NG).</summary>
/// <param name="AudioOutput">Tonausgabe und Interface-Eingang.</param>
/// <param name="MidiInput">MIDI-Eingänge.</param>
/// <param name="MidiOutput">MIDI-Ausgang für Controller.</param>
/// <param name="AudioEncoder">MP3-Encoder des Systems.</param>
/// <param name="RecordingSources">Weitere Aufnahmequellen.</param>
/// <param name="Speech">Sprachausgabe.</param>
internal sealed record PlatformServices(
    IAudioOutputService AudioOutput,
    IMidiInputService MidiInput,
    IMidiOutputService MidiOutput,
    IAudioEncoder AudioEncoder,
    IRecordingSourceService RecordingSources,
    ISpeechService Speech)
{
    /// <summary>Erzeugt alle Dienste und lässt die Engine weitere Dateiformate lesen.</summary>
    public static PlatformServices Create()
    {
        AudioSourceCache.ExternalDecoder = SoundFile.Decode;
        AudioOutputService audioOutput = new();

        // Weitere Aufnahmequellen (Fenster „Aufnahme“): ohne das Gerät, das schon als Interface-Eingang läuft.
        return new PlatformServices(
            audioOutput,
            new MidiInputService(),
            new MidiOutputService(),
            new SoundFile(),
            new RecordingSourceService(() => audioOutput.InputCaptureDeviceIdentifier),
            new SpeechService());
    }
}
