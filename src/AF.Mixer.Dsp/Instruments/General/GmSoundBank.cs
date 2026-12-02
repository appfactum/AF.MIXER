using System.Collections.Concurrent;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.General;

/// <summary>Ein Klang einer Klangbank: Banknummer, Programm und ob es ein Schlagzeug-Set ist.</summary>
/// <param name="Bank">Banknummer (0 = Grundklänge nach General MIDI, höher = Variationen).</param>
/// <param name="Program">Programm 0 … 127.</param>
/// <param name="IsDrums">True für Schlagzeug-Sets (Noten sind Schlaginstrumente).</param>
/// <param name="Name">Name aus der Bank.</param>
public sealed record GmPresetInfo(int Bank, int Program, bool IsDrums, string Name);

/// <summary>Betriebsart des AF GMSynth.</summary>
public enum GmSynthMode
{
    /// <summary>Volle Qualität: viele Stimmen, saubere Interpolation, Hall und Chorus.</summary>
    Modern,

    /// <summary>Wie der Synthesizer in Windows: 32 Stimmen, gedeckter Klang wie bei 22 kHz, keine Effekte.</summary>
    Compatible,
}

/// <summary>Wie Bankwahl-Befehle (Controller 0 und 32) gelesen werden.</summary>
public enum GmBankSelectMode
{
    /// <summary>Wie die Datei es ansagt (GM-, GS- oder XG-Reset); ohne Ansage wie GS.</summary>
    FollowSender,

    /// <summary>Roland GS: Controller 0 wählt die Variation.</summary>
    Gs,

    /// <summary>Yamaha XG: Controller 32 wählt die Variation, Controller 0 = 127 oder 126 macht Schlagzeug.</summary>
    Xg,

    /// <summary>General MIDI 2: Controller 0 = 121 Klänge, 120 Schlagzeug; Controller 32 wählt die Variation.</summary>
    Gm2,
}

/// <summary>
/// Eine geladene Klangbank für AF GMSynth – SoundFont (.sf2), komprimierter SoundFont (.sf3) oder DLS (.dls). Die
/// Formate liefern dieselben Zonen; die Stimmen kennen das Dateiformat nicht. Zonen eines Klangs werden beim ersten
/// Gebrauch gebaut und gemerkt.
/// </summary>
public sealed class GmSoundBank
{
    private readonly SoundFont2Bank? _soundFont;
    private readonly DlsBank? _dls;
    private readonly IReadOnlyList<SamplePresetInfo> _sourcePresets;
    private readonly ConcurrentDictionary<int, IReadOnlyList<SampleZone>> _zones = new();

    private GmSoundBank(string filePath, SoundFont2Bank? soundFont, DlsBank? dls)
    {
        FilePath = filePath;
        _soundFont = soundFont;
        _dls = dls;
        _sourcePresets = soundFont?.Presets ?? dls?.Presets ?? [];
        Name = soundFont?.BankName ?? dls?.BankName ?? Path.GetFileNameWithoutExtension(filePath);
        Format = dls is not null ? "DLS" : soundFont is { IsCompressed: true } ? "SF3" : "SF2";
        Presets = [.. _sourcePresets.Select(preset => new GmPresetInfo(preset.Bank >= 128 ? 0 : preset.Bank, Math.Clamp(preset.Program, 0, 127), preset.Bank >= 128, preset.Name))];
    }

    /// <summary>Pfad der Datei.</summary>
    public string FilePath { get; }

    /// <summary>Name der Bank.</summary>
    public string Name { get; }

    /// <summary>Format in Kurzform: „SF2“, „SF3“ oder „DLS“.</summary>
    public string Format { get; }

    /// <summary>Alle Klänge der Bank, sortiert nach Bank und Programm.</summary>
    public IReadOnlyList<GmPresetInfo> Presets { get; }

    /// <summary>Lädt eine Bank; das Format wird am Inhalt erkannt, nicht an der Endung.</summary>
    public static GmSoundBank Load(string filePath)
    {
        using FileStream stream = File.OpenRead(filePath);
        return Load(stream, filePath);
    }

    /// <summary>Lädt eine Bank aus einem Datenstrom; <paramref name="filePath"/> dient nur als Name.</summary>
    public static GmSoundBank Load(Stream stream, string filePath)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Span<byte> header = stackalloc byte[12];
        long start = stream.Position;
        int read = stream.ReadAtLeast(header, 12, throwOnEndOfStream: false);
        stream.Position = start;
        string form = read >= 12 ? System.Text.Encoding.ASCII.GetString(header[8..12]) : string.Empty;
        string fallbackName = Path.GetFileNameWithoutExtension(filePath);
        return form switch
        {
            "sfbk" => new GmSoundBank(filePath, SoundFont2Bank.Read(stream, fallbackName), null),
            "DLS " => new GmSoundBank(filePath, null, DlsBank.Read(stream, fallbackName)),
            _ => throw new InvalidDataException("Not a sound bank (SF2, SF3 or DLS)."),
        };
    }

    /// <summary>Der Klang mit genau dieser Bank und diesem Programm; null, wenn die Bank ihn nicht hat.</summary>
    public GmPresetInfo? Find(int bank, int program, bool isDrums)
    {
        foreach (GmPresetInfo preset in Presets)
        {
            if (preset.IsDrums == isDrums && preset.Program == program && (isDrums || preset.Bank == bank))
            {
                return preset;
            }
        }

        return null;
    }

    /// <summary>Zonen eines Klangs dieser Bank (einmal gebaut, dann gemerkt); leer, wenn er nicht dazugehört.</summary>
    public IReadOnlyList<SampleZone> Zones(GmPresetInfo preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        int position = -1;
        for (int index = 0; index < Presets.Count; index++)
        {
            if (ReferenceEquals(Presets[index], preset) || Presets[index] == preset)
            {
                position = index;
                break;
            }
        }

        if (position < 0)
        {
            return [];
        }

        int sourceIndex = _sourcePresets[position].Index;
        return _zones.GetOrAdd(sourceIndex, index => _soundFont?.CreateZones(index) ?? _dls?.CreateZones(index) ?? []);
    }
}

/// <summary>Ein gefundener Klang: die Bank, aus der er kommt, und seine Zonen.</summary>
/// <param name="Bank">Bank, die den Klang liefert.</param>
/// <param name="Preset">Der Klang.</param>
/// <param name="IsFallback">True, wenn nicht genau der verlangte Klang gefunden wurde (Grundklang statt Variation, anderes Set).</param>
public sealed record GmResolvedPreset(GmSoundBank Bank, GmPresetInfo Preset, bool IsFallback)
{
    /// <summary>Zonen des Klangs.</summary>
    public IReadOnlyList<SampleZone> Zones => Bank.Zones(Preset);
}

/// <summary>
/// Ein Stapel von Klangbänken: Die erste Bank hat Vorrang; fehlt ihr ein Klang, liefert ihn die nächste. So ersetzt
/// eine kleine Bank mit einem besseren Flügel nur Programm 1, der Rest kommt aus der Bank darunter.
/// </summary>
public sealed class GmBankSet
{
    /// <summary>Leerer Stapel (spielt nichts).</summary>
    public static GmBankSet Empty { get; } = new([]);

    /// <summary>Erzeugt einen Stapel; die erste Bank hat Vorrang.</summary>
    public GmBankSet(IReadOnlyList<GmSoundBank> banks)
    {
        ArgumentNullException.ThrowIfNull(banks);
        Banks = banks;
    }

    /// <summary>Die Bänke, oberste zuerst.</summary>
    public IReadOnlyList<GmSoundBank> Banks { get; }

    /// <summary>
    /// Sucht einen Klang. Reihenfolge: genau dieser Klang in irgendeiner Bank, dann der Grundklang (Bank 0) desselben
    /// Programms – so sieht es GS für fehlende Variationen vor –, bei Schlagzeug das Standard-Set, zuletzt irgendein
    /// Klang der passenden Art.
    /// </summary>
    public GmResolvedPreset? Resolve(int bank, int program, bool isDrums)
    {
        program = Math.Clamp(program, 0, 127);
        foreach (GmSoundBank soundBank in Banks)
        {
            if (soundBank.Find(bank, program, isDrums) is { } exact)
            {
                return new GmResolvedPreset(soundBank, exact, false);
            }
        }

        foreach (GmSoundBank soundBank in Banks)
        {
            if (soundBank.Find(0, isDrums ? 0 : program, isDrums) is { } basic)
            {
                return new GmResolvedPreset(soundBank, basic, true);
            }
        }

        foreach (GmSoundBank soundBank in Banks)
        {
            foreach (GmPresetInfo preset in soundBank.Presets)
            {
                if (preset.IsDrums == isDrums)
                {
                    return new GmResolvedPreset(soundBank, preset, true);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Alle Klänge des Stapels ohne Doppelte (die oberste Bank gewinnt), sortiert: erst Klänge nach Programm und Bank,
    /// dann Schlagzeug-Sets.
    /// </summary>
    public IReadOnlyList<GmResolvedPreset> AllPresets()
    {
        Dictionary<(bool IsDrums, int Bank, int Program), GmResolvedPreset> found = [];
        foreach (GmSoundBank soundBank in Banks)
        {
            foreach (GmPresetInfo preset in soundBank.Presets)
            {
                found.TryAdd((preset.IsDrums, preset.IsDrums ? 0 : preset.Bank, preset.Program), new GmResolvedPreset(soundBank, preset, false));
            }
        }

        return [.. found.Values.OrderBy(entry => entry.Preset.IsDrums).ThenBy(entry => entry.Preset.Program).ThenBy(entry => entry.Preset.Bank)];
    }
}

/// <summary>Liest Bankwahl-Befehle nach GS, XG oder General MIDI 2.</summary>
public static class GmBankSelect
{
    /// <summary>
    /// Macht aus den beiden Bankwahl-Werten die Banknummer der Klangbank und sagt, ob Schlagzeug gemeint ist.
    /// </summary>
    /// <param name="mode">Lesart; <see cref="GmBankSelectMode.FollowSender"/> liest hier wie GS.</param>
    /// <param name="bankMsb">Controller 0 (0 … 127).</param>
    /// <param name="bankLsb">Controller 32 (0 … 127).</param>
    /// <param name="isDrumChannel">True, wenn der Kanal ohnehin Schlagzeug spielt (Kanal 10).</param>
    public static (int Bank, bool IsDrums) Resolve(GmBankSelectMode mode, int bankMsb, int bankLsb, bool isDrumChannel)
    {
        bankMsb = Math.Clamp(bankMsb, 0, 127);
        bankLsb = Math.Clamp(bankLsb, 0, 127);
        return mode switch
        {
            GmBankSelectMode.Xg => bankMsb is 127 or 126 ? (0, true) : (bankLsb, isDrumChannel),
            GmBankSelectMode.Gm2 => bankMsb == 120 ? (0, true) : bankMsb == 121 ? (bankLsb, false) : (bankLsb, isDrumChannel),
            _ => (bankMsb, isDrumChannel),
        };
    }
}

/// <summary>
/// Die Klangbank des Projekts für alle AF-GMSynth-Spuren, dazu Betriebsart und Stimmenzahl. Es gibt eine Bank je
/// Projekt; die Oberfläche setzt sie beim Öffnen eines Projekts und nach „Bank laden“. Instrumente lesen sie, wenn sie
/// gebaut oder ihre Klänge vorbereitet werden – nie im Audio-Thread.
/// </summary>
public static class GmBankHost
{
    private static readonly ConcurrentDictionary<string, Lazy<GmSoundBank>> Loaded = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Lock Gate = new();
    private static GmBankSet _current = GmBankSet.Empty;
    private static Func<GmBankSet>? _provider;
    private static int _version;

    /// <summary>
    /// Der Stapel des Projekts. Wurde er nur angekündigt (<see cref="SetProvider"/>), wird er beim ersten Zugriff
    /// geladen – das liest Dateien, also nie im Audio-Thread zugreifen.
    /// </summary>
    public static GmBankSet Current
    {
        get
        {
            if (Volatile.Read(ref _provider) is null)
            {
                return Volatile.Read(ref _current);
            }

            lock (Gate)
            {
                if (_provider is { } provider)
                {
                    GmBankSet loaded;
                    try
                    {
                        loaded = provider();
                    }
                    catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                    {
                        loaded = GmBankSet.Empty;
                    }

                    Volatile.Write(ref _current, loaded);
                    Volatile.Write(ref _provider, null);
                }

                return _current;
            }
        }
    }

    /// <summary>Betriebsart.</summary>
    public static GmSynthMode Mode { get; private set; }

    /// <summary>Stimmen je Spur in der Betriebsart „Modern“ (32 … 512).</summary>
    public static int VoiceLimit { get; private set; } = 256;

    /// <summary>Lesart der Bankwahl.</summary>
    public static GmBankSelectMode BankSelect { get; private set; }

    /// <summary>Zählt bei jeder Änderung hoch (Bank, Betriebsart, Stimmen).</summary>
    public static int Version => Volatile.Read(ref _version);

    /// <summary>Setzt Bank, Betriebsart, Stimmenzahl und die Lesart der Bankwahl.</summary>
    public static void Set(GmBankSet stack, GmSynthMode mode, int voiceLimit, GmBankSelectMode bankSelect = GmBankSelectMode.FollowSender)
    {
        ArgumentNullException.ThrowIfNull(stack);
        lock (Gate)
        {
            Volatile.Write(ref _provider, null);
            Volatile.Write(ref _current, stack);
        }

        Mode = mode;
        BankSelect = bankSelect;
        VoiceLimit = Math.Clamp(voiceLimit, 32, 512);
        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Kündigt die Bank an, ohne sie zu laden: <paramref name="provider"/> läuft erst, wenn ein AF GMSynth sie braucht.
    /// So kostet ein Projekt ohne AF GMSynth weder Ladezeit noch Speicher.
    /// </summary>
    public static void SetProvider(Func<GmBankSet> provider, GmSynthMode mode, int voiceLimit, GmBankSelectMode bankSelect)
    {
        ArgumentNullException.ThrowIfNull(provider);
        lock (Gate)
        {
            Volatile.Write(ref _provider, provider);
        }

        Mode = mode;
        BankSelect = bankSelect;
        VoiceLimit = Math.Clamp(voiceLimit, 32, 512);
        Interlocked.Increment(ref _version);
    }

    /// <summary>Lädt eine Bank (je Datei nur einmal, solange sie sich nicht ändert).</summary>
    public static GmSoundBank Load(string filePath)
    {
        string fullPath = Path.GetFullPath(filePath);
        FileInfo info = new(fullPath);
        string key = fullPath + "|" + (info.Exists ? info.Length.ToString(CultureInfo.InvariantCulture) + "|" + info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture) : "0");
        Lazy<GmSoundBank> lazy = Loaded.GetOrAdd(key, _ => new Lazy<GmSoundBank>(() => GmSoundBank.Load(fullPath)));
        try
        {
            return lazy.Value;
        }
        catch
        {
            Loaded.TryRemove(key, out _);
            throw;
        }
    }

    /// <summary>Vergisst alle geladenen Bänke (für Tests und zum Freigeben von Speicher).</summary>
    public static void Clear()
    {
        Loaded.Clear();
        Set(GmBankSet.Empty, GmSynthMode.Modern, 256);
    }
}
