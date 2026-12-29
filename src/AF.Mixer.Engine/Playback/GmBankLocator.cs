using AF.Mixer.Dsp.Instruments.General;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Eine Klangbank des Projekts, wie die Oberfläche sie zeigt.</summary>
/// <param name="Entry">Eintrag im Projekt: Dateipfad oder Platzhalter.</param>
/// <param name="Path">Aufgelöster Dateipfad; leer, wenn es die Datei nicht gibt.</param>
/// <param name="Bank">Die geladene Bank; null, wenn sie fehlt oder nicht lesbar ist.</param>
/// <param name="Problem">Leer, „missing“ (Datei fehlt) oder „unreadable“ (kein gültiges Bankformat).</param>
public sealed record GmBankEntry(string Entry, string Path, GmSoundBank? Bank, string Problem)
{
    /// <summary>True für den Klangsatz von Windows.</summary>
    public bool IsWindows => Entry == GeneralMidiSettings.WindowsBank;

    /// <summary>True für die mitgelieferte Bank.</summary>
    public bool IsBuiltIn => Entry == GeneralMidiSettings.BuiltInBank;
}

/// <summary>
/// Findet und lädt die Klangbank eines Projekts für AF GMSynth: den Klangsatz von Windows (gm.dls, nur gelesen, nie
/// kopiert), die mitgelieferte freie Bank oder eigene Dateien (.sf2, .sf3, .dls).
/// </summary>
public static class GmBankLocator
{
    /// <summary>Dateiname der mitgelieferten Bank.</summary>
    public const string BuiltInFileName = "FluidR3Mono_GM.sf3";

    private static bool _isDecoderSet;
    private static string _configuredKey = string.Empty;

    /// <summary>Ordner der mitgelieferten Bank; Vorgabe: „Sounds/GM“ neben dem Programm.</summary>
    public static string BuiltInFolder { get; set; } = Path.Combine(AppContext.BaseDirectory, "Sounds", "GM");

    /// <summary>Ersetzt die Suche nach dem Windows-Klangsatz (für Tests); null = die echten Orte.</summary>
    public static Func<string?>? WindowsBankOverride { get; set; }

    /// <summary>Pfad der mitgelieferten Bank; null, wenn sie fehlt.</summary>
    public static string? BuiltInBankPath()
    {
        string path = Path.Combine(BuiltInFolder, BuiltInFileName);
        return File.Exists(path) ? path : null;
    }

    /// <summary>
    /// Öffnet die mitgelieferte Bank für einen einmaligen Gebrauch, ohne sie dauerhaft zu merken; null, wenn sie fehlt
    /// oder nicht lesbar ist.
    /// </summary>
    public static GmSoundBank? OpenBuiltInBank()
    {
        if (BuiltInBankPath() is not { } path)
        {
            return null;
        }

        EnsureDecoder();
        try
        {
            return GmSoundBank.Load(path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Pfad des Klangsatzes, den Windows mitbringt (gm.dls); null, wenn er fehlt (oder nicht unter Windows).</summary>
    public static string? WindowsBankPath()
    {
        if (WindowsBankOverride is { } replaced)
        {
            return replaced();
        }

        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string[] candidates =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "gm.dls"),
            Path.Combine(windows, "System32", "drivers", "gm.dls"),
            Path.Combine(windows, "SysWOW64", "drivers", "gm.dls"),
            Path.Combine(windows, "Sysnative", "drivers", "gm.dls"),
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// Die Einträge, die tatsächlich gelten: die des Projekts, sonst die Vorgabe (Windows-Klangsatz, falls vorhanden,
    /// sonst die mitgelieferte Bank).
    /// </summary>
    public static IReadOnlyList<string> EffectiveEntries(GeneralMidiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.BankPaths.Count > 0)
        {
            return settings.BankPaths;
        }

        return WindowsBankPath() is not null ? [GeneralMidiSettings.WindowsBank] : [GeneralMidiSettings.BuiltInBank];
    }

    /// <summary>Lädt die Bänke eines Projekts (oberste zuerst); fehlende oder unlesbare Einträge tragen ein Problem.</summary>
    public static IReadOnlyList<GmBankEntry> Load(GeneralMidiSettings settings)
    {
        EnsureDecoder();
        List<GmBankEntry> entries = [];
        foreach (string entry in EffectiveEntries(settings))
        {
            string? path = entry switch
            {
                GeneralMidiSettings.WindowsBank => WindowsBankPath(),
                GeneralMidiSettings.BuiltInBank => BuiltInBankPath(),
                _ => File.Exists(entry) ? entry : null,
            };
            if (path is null)
            {
                entries.Add(new GmBankEntry(entry, string.Empty, null, "missing"));
                continue;
            }

            try
            {
                entries.Add(new GmBankEntry(entry, path, GmBankHost.Load(path), string.Empty));
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                entries.Add(new GmBankEntry(entry, path, null, "unreadable"));
            }
        }

        return entries;
    }

    /// <summary>
    /// Macht die Einstellungen eines Projekts zur Klangbank aller AF-GMSynth-Spuren, ohne schon Dateien zu lesen: die
    /// Bank wird geladen, sobald der erste AF GMSynth sie braucht. Gleiche Einstellungen noch einmal: nichts geschieht.
    /// </summary>
    /// <param name="settings">Einstellungen des Projekts.</param>
    /// <param name="force">True: auch bei gleichen Einstellungen neu ankündigen (Datei wurde ersetzt).</param>
    /// <returns>True, wenn sich etwas geändert hat.</returns>
    public static bool Configure(GeneralMidiSettings settings, bool force = false)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string key = string.Join('|', EffectiveEntries(settings)) + "|" + settings.Mode + "|" + settings.VoiceLimit.ToString(CultureInfo.InvariantCulture) + "|" + settings.BankSelect + "|" + BuiltInFolder;
        if (!force && key == _configuredKey && GmBankHost.Version > 0)
        {
            return false;
        }

        _configuredKey = key;
        GeneralMidiSettings snapshot = settings.Clone();
        GmBankHost.SetProvider(() => BuildSet(Load(snapshot)), ModeOf(snapshot), snapshot.VoiceLimit, BankSelectOf(snapshot));
        return true;
    }

    /// <summary>Betriebsart aus den Einstellungen.</summary>
    public static GmSynthMode ModeOf(GeneralMidiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return string.Equals(settings.Mode, nameof(GmSynthMode.Compatible), StringComparison.OrdinalIgnoreCase) ? GmSynthMode.Compatible : GmSynthMode.Modern;
    }

    /// <summary>Lesart der Bankwahl aus den Einstellungen.</summary>
    public static GmBankSelectMode BankSelectOf(GeneralMidiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Enum.TryParse(settings.BankSelect, ignoreCase: true, out GmBankSelectMode parsed) ? parsed : GmBankSelectMode.FollowSender;
    }

    /// <summary>
    /// Lädt die Bänke des Projekts sofort und macht sie zur Klangbank aller AF-GMSynth-Spuren. Liefert gar kein Eintrag
    /// eine Bank, springt die Vorgabe ein (Windows-Klangsatz, dann die mitgelieferte Bank), damit die Spuren nicht
    /// verstummen.
    /// </summary>
    public static IReadOnlyList<GmBankEntry> Apply(GeneralMidiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        IReadOnlyList<GmBankEntry> entries = Load(settings);
        _configuredKey = string.Empty;
        GmBankHost.Set(BuildSet(entries), ModeOf(settings), settings.VoiceLimit, BankSelectOf(settings));
        return entries;
    }

    private static GmBankSet BuildSet(IReadOnlyList<GmBankEntry> entries)
    {
        List<GmSoundBank> banks = [.. entries.Where(entry => entry.Bank is not null).Select(entry => entry.Bank!)];
        if (banks.Count == 0)
        {
            foreach (string? fallback in (string?[])[WindowsBankPath(), BuiltInBankPath()])
            {
                if (fallback is null)
                {
                    continue;
                }

                try
                {
                    banks.Add(GmBankHost.Load(fallback));
                    break;
                }
                catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
                {
                    // Auch die Ersatzbank ist nicht lesbar: die nächste versuchen.
                }
            }
        }

        return new GmBankSet(banks);
    }

    /// <summary>Meldet den Ogg-Vorbis-Dekoder für komprimierte Bänke (.sf3) an (einmal).</summary>
    public static void EnsureDecoder()
    {
        if (_isDecoderSet)
        {
            return;
        }

        _isDecoderSet = true;
        SoundFont2Bank.CompressedDecoder ??= DecodeVorbis;
    }

    // Ein Sample einer .sf3-Bank: ein vollständiger Ogg-Vorbis-Strom. Mehrkanalige Ströme werden zu Mono gemischt.
    private static (float[] Samples, int SampleRate)? DecodeVorbis(byte[] bytes, int offset, int count)
    {
        using MemoryStream stream = new(bytes, offset, count, writable: false);
        using NVorbis.VorbisReader reader = new(stream, closeOnDispose: false);
        int channels = Math.Max(1, reader.Channels);
        int total = (int)Math.Clamp(reader.TotalSamples, 0, 50_000_000);
        float[] samples = new float[total];
        float[] buffer = new float[4_096 * channels];
        int written = 0;

        // Nie mehr anfordern, als der Strom hat: NVorbis läuft sonst hinter dem Ende mancher Ströme in eine Endlosschleife
        // (in der mitgelieferten Bank etwa bei zwei Cello-Samples) – das Programm bliebe beim Öffnen stehen.
        while (written < total)
        {
            int read = reader.ReadSamples(buffer, 0, Math.Min(4_096, total - written) * channels);
            int frames = read / channels;
            if (frames <= 0)
            {
                break;
            }

            for (int frame = 0; frame < frames; frame++)
            {
                float sum = 0f;
                for (int channel = 0; channel < channels; channel++)
                {
                    sum += buffer[(frame * channels) + channel];
                }

                samples[written + frame] = sum / channels;
            }

            written += frames;
        }

        return written == 0 ? null : (written == total ? samples : samples[..written], reader.SampleRate);
    }
}
