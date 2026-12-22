using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Film;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.App.Film;

/// <summary>Ausgabe ohne Gerät: Der Film holt den Ton Bild für Bild aus der Engine.</summary>
public sealed class FilmAudioOutput : IAudioOutputService, IFilmAudio
{
    /// <inheritdoc />
    public event EventHandler<AudioDeviceChangeKind>? DevicesChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public PlaybackEngine? Engine { get; private set; }

    /// <inheritdoc />
    public bool IsUsingFallbackDevice => false;

    /// <inheritdoc />
    public AudioOutputSettings CurrentSettings { get; private set; } = AudioOutputSettings.Default;

    /// <inheritdoc />
    public string DeviceDescription => "Offline render";

    /// <inheritdoc />
    public double OutputLatencySeconds => 0.005;

    /// <inheritdoc />
    public int ActiveBufferSize => 256;

    /// <inheritdoc />
    public IReadOnlyList<string> InputChannelNames => ["Input 1", "Input 2"];

    /// <inheritdoc />
    public double InputLatencySeconds => 0.005;

    /// <inheritdoc />
    public string InputDescription => "Input 1/2";

    /// <inheritdoc />
    public bool? IsHeadphoneOutput => null;

    /// <inheritdoc />
    public int OutputChannelCount => 2;

    /// <inheritdoc />
    public AudioDeviceCapabilities QueryCapabilities(AudioDriverKind driverKind, string deviceIdentifier, bool isExclusive)
        => new(48_000, [44_100, 48_000, 96_000], [64, 128, 256, 512, 1024], 256);

    /// <inheritdoc />
    public IReadOnlyList<AudioDeviceInfo> GetAvailableDevices(AudioDriverKind driverKind) => [new AudioDeviceInfo(driverKind, "film", "Offline render")];

    /// <inheritdoc />
    public IReadOnlyList<AudioDeviceInfo> GetAvailableInputDevices() => [];

    /// <inheritdoc />
    public void Configure(AudioOutputSettings settings) => CurrentSettings = settings;

    /// <inheritdoc />
    public int QueryDeviceSampleRate() => 48_000;

    /// <inheritdoc />
    public void Start(PlaybackEngine playbackEngine) => Engine = playbackEngine;

    /// <inheritdoc />
    public void StopOutput()
    {
    }

    /// <inheritdoc />
    public void ShowDriverControlPanel(string asioDriverName)
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
