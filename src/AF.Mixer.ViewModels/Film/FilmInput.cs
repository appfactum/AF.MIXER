using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Das eingespielte Signal am ersten Eingang des Interfaces: läuft im Takt der Aufnahme mit.</summary>
public static class FilmInput
{
    private static float[] s_signal = [];
    private static long s_position = long.MaxValue / 2;
    private static float[] s_block = [];

    /// <summary>Datei mit der Einspielung.</summary>
    public static string FilePath => Environment.GetEnvironmentVariable("AFMIXER_FILM_INPUT") ?? Path.Combine(AppContext.BaseDirectory, "performance.wav");

    /// <summary>Ab jetzt (plus Verzögerung in Proben) spielt der Eingang das Signal ab einer Stelle.</summary>
    public static void Start(double fromSeconds, long delayFrames)
    {
        if (s_signal.Length == 0)
        {
            s_signal = AudioSourceCache.Shared.Load(FilePath).Left;
        }

        s_position = (long)(fromSeconds * 48_000.0) - delayFrames;
    }

    /// <summary>Eingang still.</summary>
    public static void Stop() => s_position = long.MaxValue / 2;

    /// <summary>Schreibt den nächsten Block in den Eingang der Engine.</summary>
    public static void Feed(PlaybackEngine engine, int frameCount)
    {
        if (engine.LiveInput.ChannelCount != 2)
        {
            engine.LiveInput.Configure(2);
        }

        if (s_block.Length != frameCount * 2)
        {
            s_block = new float[frameCount * 2];
        }

        for (int frame = 0; frame < frameCount; frame++)
        {
            long index = s_position + frame;
            s_block[2 * frame] = index >= 0 && index < s_signal.Length ? s_signal[index] : 0f;
        }

        s_position += frameCount;
        engine.LiveInput.Write(s_block, 2);
    }
}

/// <summary>Aufnahmequellen im Film: Beispielgeräte statt der (fehlenden) Geräte des Aufnahmerechners.</summary>
public sealed class FilmRecordingSources : IRecordingSourceService
{
    /// <inheritdoc />
    public event EventHandler? SourcesChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public bool IsApplicationCaptureSupported => true;

    /// <inheritdoc />
    public string SystemPlaybackDeviceName => "Speakers";

    /// <inheritdoc />
    public IReadOnlyList<CaptureDeviceInfo> GetCaptureDevices() =>
    [
        new("mic", "USB Microphone", CaptureDeviceForm.Microphone, CaptureDeviceState.Active, 1, 48_000, 24, false, true),
        new("line", "Line In", CaptureDeviceForm.Line, CaptureDeviceState.Active, 2, 48_000, 24, false, false),
        new("webcam", "Webcam", CaptureDeviceForm.Webcam, CaptureDeviceState.Active, 1, 48_000, 16, false, false),
    ];

    /// <inheritdoc />
    public IReadOnlyList<AudioApplicationInfo> GetApplications() =>
    [
        new(101, @"C:\Apps\msedge.exe", "Web Browser", "Internet radio", 1, 0.3f, true, 1.0f, false),
        new(102, @"C:\Apps\player.exe", "Media Player", "Practice playlist", 1, 0.2f, true, 1.0f, false),
    ];

    /// <inheritdoc />
    public IReadOnlyDictionary<int, float> GetSessionPeaks() => new Dictionary<int, float> { [101] = 0.3f, [102] = 0.2f };

    /// <inheritdoc />
    public IReadOnlyList<OpticalDriveInfo> GetOpticalDrives() => [];

    /// <inheritdoc />
    public AudioCdInfo? ReadAudioCd(string drive) => null;

    /// <inheritdoc />
    public Task<AudioCdReadResult> ReadAudioCdTrackAsync(AudioCdReadRequest request, IProgress<AudioCdReadProgress>? progress, CancellationToken cancellationToken)
        => throw new NotSupportedException();

    /// <inheritdoc />
    public IRecordingSourceFeed? Open(RecordingSourceDefinition source, double engineSampleRate, out RecordingSourceProblem problem)
    {
        problem = RecordingSourceProblem.Missing;
        return null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}

/// <summary>Was nur die Oberfläche zeigen kann: kleine Fenster über dem Hauptfenster.</summary>
public interface IFilmStage
{
    /// <summary>Namenseingabe zeigen (Texte als Schlüssel), wahlweise mit Auswahlfeldern.</summary>
    void ShowPrompt(string titleKey, string labelKey, string text, IReadOnlyList<PromptChoice> choices);

    /// <summary>Text in der Eingabe setzen.</summary>
    void SetPromptText(string text);

    /// <summary>Auswahlfeld der Eingabe setzen.</summary>
    void SelectPromptChoice(int box, int index);

    /// <summary>Eingabe schließen.</summary>
    void ClosePrompt();
}
