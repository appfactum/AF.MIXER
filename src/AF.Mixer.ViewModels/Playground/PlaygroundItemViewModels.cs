using System.Collections.ObjectModel;
using System.Globalization;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Reiter unter der Bühne.</summary>
public enum PlaygroundTab
{
    /// <summary>Spielfläche.</summary>
    Play,

    /// <summary>Sequenz-Editor mit den Loops des Klangkörpers daneben.</summary>
    Sequence,
}

/// <summary>Ein Platz im Schleifen-Fach eines Klangkörpers (Karte im Reiter Schleifen, Ring auf der Bühne).</summary>
public sealed class PlaygroundSlotViewModel : ObservableObject
{
    private readonly PlaygroundBodyViewModel _body;

    internal PlaygroundSlotViewModel(PlaygroundBodyViewModel body, int index)
    {
        _body = body;
        Index = index;
    }

    /// <summary>Klangkörper.</summary>
    public PlaygroundBodyViewModel Body => _body;

    /// <summary>Platz 0 … 7.</summary>
    public int Index { get; }

    /// <summary>Taste („F3“).</summary>
    public string KeyText => "F" + (Index + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Inhalt im Projekt.</summary>
    public PlaygroundSlotDefinition Definition => _body.Definition.Slots[Index];

    /// <summary>Noten der Schleife (für Mini-Ring und Ring auf der Bühne).</summary>
    public IReadOnlyList<NoteDefinition> Notes => Definition.Notes;

    /// <summary>Länge in Schlägen.</summary>
    public double LengthBeats => Definition.LengthBeats;

    /// <summary>True, wenn der Platz eine Schleife enthält.</summary>
    public bool HasLoop => Definition.HasLoop;

    /// <summary>True, wenn der Platz leer ist.</summary>
    public bool IsEmpty => !Definition.HasLoop;

    /// <summary>Name der Schleife bzw. „Platz 3 leer“.</summary>
    public string Name { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Länge („2 Takte“).</summary>
    public string LengthText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Herkunft („gefangen 12:03“).</summary>
    public string SourceText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Energiestufe („ab 40 %“).</summary>
    public string EnergyText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Zustand („läuft“, „in 2 Takten“, „aus“).</summary>
    public string StateText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Vom Spieler eingeschaltet.</summary>
    public bool IsActive { get; private set => SetProperty(ref field, value); }

    /// <summary>Läuft gerade.</summary>
    public bool IsPlaying { get; private set => SetProperty(ref field, value); }

    /// <summary>Wechselt beim nächsten Einsatzpunkt (startet oder endet).</summary>
    public bool IsQueued { get; private set => SetProperty(ref field, value); }

    /// <summary>Stumm.</summary>
    public bool IsMuted { get; private set => SetProperty(ref field, value); }

    /// <summary>Gerade im Sequenz-Editor offen.</summary>
    public bool IsEditing { get; internal set => SetProperty(ref field, value); }

    /// <summary>Stelle des Lichtpunkts 0 … 1 im Durchlauf (nur wenn er läuft).</summary>
    public double Phase { get; private set; }

    /// <summary>Fortschritt bis zum Einsatz 0 … 1 (Countdown-Bogen).</summary>
    public double Countdown { get; private set; }

    /// <summary>Zählt bei jeder Änderung der Noten hoch (Bild neu zeichnen).</summary>
    public int Revision { get; private set => SetProperty(ref field, value); }

    /// <summary>Texte aus dem Inhalt neu bilden (nach Änderung der Noten oder der Sprache).</summary>
    /// <summary>True, wenn der Platz einen Audio-Loop hält.</summary>
    public bool IsAudio => Definition.IsAudio;

    /// <summary>Hinweis bei geschätztem Tempo oder unsicherer Länge eines Audio-Loops (sonst leer).</summary>
    public string AudioHint { get; private set => SetProperty(ref field, value); } = string.Empty;

    internal void RefreshTexts(ILocalizationService localization)
    {
        PlaygroundSlotDefinition slot = Definition;
        CultureInfo culture = localization.CurrentCulture;
        Name = slot.HasLoop ? slot.Name : string.Format(culture, localization["Play_SlotEmpty"], Index + 1);
        LengthText = slot.HasLoop ? string.Format(culture, localization[slot.Bars == 1 ? "Play_OneBar" : "Play_Bars"], slot.Bars) : string.Empty;
        string time = slot.CreatedAt == default ? string.Empty : " " + slot.CreatedAt.ToString("t", culture);
        SourceText = slot.IsAudio ? localization["Play_SourceAudio"] + time : slot.Source switch
        {
            PlaygroundSlotSource.Captured => localization["Play_SourceCaptured"] + time,
            PlaygroundSlotSource.Library => localization["Play_SourceLibrary"],
            PlaygroundSlotSource.Drawn => localization["Play_SourceDrawn"],
            PlaygroundSlotSource.MyLoops => localization["Play_SourceMyLoops"],
            PlaygroundSlotSource.Copied => localization["Play_SourceCopied"],
            _ => string.Empty,
        };
        EnergyText = string.Format(culture, localization["Play_EnergyFrom"], Math.Round(slot.EnergyThreshold * 100.0));
        AudioHint = slot.IsAudio && (slot.IsLengthUncertain || slot.IsTempoEstimated) ? localization["Play_AudioLengthHint"] : string.Empty;
        OnPropertyChanged(nameof(IsAudio));
        IsActive = slot.IsActive;
        IsMuted = slot.IsMuted;
        OnPropertyChanged(nameof(HasLoop));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(LengthBeats));
        Revision++;
    }

    /// <summary>Zustand aus der Engine übernehmen (Laufen, Warten, Phase, Countdown, Text).</summary>
    internal void RefreshState(bool isPlaying, bool isQueued, double phase, double countdown, double beatsUntil, ILocalizationService localization)
    {
        IsPlaying = isPlaying;
        IsQueued = isQueued;
        Phase = phase;
        Countdown = countdown;
        CultureInfo culture = localization.CurrentCulture;
        int barsUntil = Math.Max(1, (int)Math.Ceiling((beatsUntil - 1e-6) / PlaygroundEngine.BeatsPerBar));
        StateText = !HasLoop ? string.Empty
            : isQueued && isPlaying ? string.Format(culture, localization[barsUntil == 1 ? "Play_StopsInOneBar" : "Play_StopsInBars"], barsUntil)
            : isQueued ? string.Format(culture, localization[barsUntil == 1 ? "Play_StartsInOneBar" : "Play_StartsInBars"], barsUntil)
            : isPlaying ? localization[IsMuted ? "Play_StateMuted" : "Play_StatePlaying"]
            : localization["Play_StateOff"];
    }
}

/// <summary>Ein Klangkörper auf der Bühne: Instrument, Lage, Lautstärke, Pegel und sein Schleifen-Fach.</summary>
public sealed class PlaygroundBodyViewModel : ObservableObject
{
    private readonly PlaygroundViewModel _owner;

    internal PlaygroundBodyViewModel(PlaygroundViewModel owner, PlaygroundBodyDefinition definition)
    {
        _owner = owner;
        Definition = definition;
        definition.EnsureSlots();
        for (int slotIndex = 0; slotIndex < PlaygroundDefinition.SlotCount; slotIndex++)
        {
            Slots.Add(new PlaygroundSlotViewModel(this, slotIndex));
        }
    }

    /// <summary>Inhalt im Projekt.</summary>
    public PlaygroundBodyDefinition Definition { get; }

    /// <summary>Laufzeit in der Engine (null ohne Engine).</summary>
    internal PlaygroundBodyRuntime? Runtime { get; set; }

    /// <summary>Kennung.</summary>
    public Guid Identifier => Definition.Identifier;

    /// <summary>Die acht Plätze.</summary>
    public ObservableCollection<PlaygroundSlotViewModel> Slots { get; } = [];

    /// <summary>Instrument.</summary>
    public InstrumentKind Kind => Definition.InstrumentKind;

    /// <summary>Schlagzeug (Spielfläche und Sequenz-Editor zeigen Klänge statt Töne).</summary>
    public bool IsDrumKit => Definition.InstrumentKind.IsDrumKit();

    /// <summary>True für einen Audio-Körper (Plätze mit Audio-Loops, kein Instrument).</summary>
    public bool IsAudio => Definition.IsAudio;

    /// <summary>Bass (tiefere Spielfläche).</summary>
    public bool IsBass { get; internal set; }

    /// <summary>Name auf der Bühne.</summary>
    public string Name
    {
        get => Definition.Name;
        set
        {
            if (Definition.Name != value && !string.IsNullOrWhiteSpace(value))
            {
                Definition.Name = value.Trim();
                OnPropertyChanged();
                _owner.MarkChanged();
            }
        }
    }

    /// <summary>Instrument und Klang („AF Mono · Fetter Bass“).</summary>
    public string SoundText { get; internal set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Ressourcenschlüssel der Farbe.</summary>
    public string ColorResourceKey => DesignTokenKeys.BrushKeyForToken(Definition.ColorToken);

    /// <summary>Stereo-Position −1 … +1.</summary>
    public double Pan
    {
        get => Definition.Pan;
        set => setPlacement(Math.Clamp(value, -1.0, 1.0), Definition.Depth, Definition.Volume);
    }

    /// <summary>Tiefe 0 (vorne) … 1 (hinten).</summary>
    public double Depth
    {
        get => Definition.Depth;
        set => setPlacement(Definition.Pan, Math.Clamp(value, 0.0, 1.0), Definition.Volume);
    }

    /// <summary>Lautstärke 0 … 1.</summary>
    public double Volume
    {
        get => Definition.Volume;
        set => setPlacement(Definition.Pan, Definition.Depth, Math.Clamp(value, 0.0, 1.0));
    }

    /// <summary>Pegelanzeige 0 … 1 (fällt langsam ab).</summary>
    public double Level { get; private set; }

    /// <summary>Gewählt (Bereich unter der Bühne gilt diesem Körper).</summary>
    public bool IsSelected { get; internal set => SetProperty(ref field, value); }

    /// <summary>Status unter dem Körper („Platz 1 + 2“, „Platz 2 setzt ein in 2 Takten“, „still“).</summary>
    public string StatusText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Wartet auf einen Einsatz (Countdown-Bogen).</summary>
    public bool IsWaiting { get; private set => SetProperty(ref field, value); }

    /// <summary>Klingt gerade (mindestens ein Platz läuft).</summary>
    public bool IsSounding { get; private set => SetProperty(ref field, value); }

    /// <summary>Instrument gestartet (Kern zeigt ■); gestoppt klingt nichts, die Auswahl bleibt.</summary>
    public bool IsRunning => Definition.IsRunning;

    /// <summary>Gestartet und mindestens ein belegter Platz gewählt: klingt oder setzt gleich ein.</summary>
    public bool IsPlayingOrStarting => Definition.IsRunning && Definition.Slots.Any(slot => slot.IsActive && slot.HasLoop);

    /// <summary>Startet oder stoppt (ohne Engine; die Maske schiebt der Spielplatz nach).</summary>
    internal void SetRunning(bool isRunning)
    {
        if (Definition.IsRunning != isRunning)
        {
            Definition.IsRunning = isRunning;
            OnPropertyChanged(nameof(IsRunning));
        }

        OnPropertyChanged(nameof(IsPlayingOrStarting));
    }

    // Lage ändern, Engine nachführen, Projekt geändert.
    private void setPlacement(double pan, double depth, double volume)
    {
        if (pan == Definition.Pan && depth == Definition.Depth && volume == Definition.Volume)
        {
            return;
        }

        Definition.Pan = pan;
        Definition.Depth = depth;
        Definition.Volume = volume;
        OnPropertyChanged(nameof(Pan));
        OnPropertyChanged(nameof(Depth));
        OnPropertyChanged(nameof(Volume));
        PlaygroundViewModel.PushGains(this);
        _owner.MarkChanged();
    }

    /// <summary>Lage ohne „geändert“ setzen (Szenenübergang).</summary>
    internal void SetPlacementSilently(double pan, double depth, double volume)
    {
        Definition.Pan = pan;
        Definition.Depth = depth;
        Definition.Volume = volume;
        OnPropertyChanged(nameof(Pan));
        OnPropertyChanged(nameof(Depth));
        OnPropertyChanged(nameof(Volume));
        PlaygroundViewModel.PushGains(this);
    }

    /// <summary>Pegel und Status aus der Engine übernehmen.</summary>
    internal void RefreshState(float peak, ILocalizationService localization)
    {
        Level = Math.Max(Math.Min(1.0, peak * 1.6), Level * 0.86);
        List<int> playing = [.. Slots.Where(slot => slot.IsPlaying && !slot.IsQueued).Select(slot => slot.Index + 1)];
        PlaygroundSlotViewModel? waiting = Slots.FirstOrDefault(slot => slot.IsQueued && !slot.IsPlaying);
        IsWaiting = Slots.Any(slot => slot.IsQueued);
        IsSounding = Slots.Any(slot => slot.IsPlaying);
        CultureInfo culture = localization.CurrentCulture;
        string playingText = playing.Count == 0 ? string.Empty : string.Format(culture, localization["Play_BodySlots"], string.Join(" + ", playing));
        string waitingText = waiting is null ? string.Empty : string.Format(culture, localization["Play_BodyWaiting"], waiting.Index + 1, waiting.StateText);
        int selected = Definition.Slots.Count(slot => slot.IsActive && slot.HasLoop);
        string stoppedText = selected switch
        {
            0 => localization["Play_BodyStopped"],
            1 => localization["Play_BodyStoppedOne"],
            _ => string.Format(culture, localization["Play_BodyStoppedMany"], selected),
        };
        StatusText = playingText.Length > 0 && waitingText.Length > 0 ? playingText + " · " + waitingText
            : playingText.Length > 0 ? playingText
            : waitingText.Length > 0 ? waitingText
            : !Definition.IsRunning ? stoppedText
            : localization["Play_BodySilent"];
    }
}

/// <summary>Eine Szene auf dem Szenen-Pfad.</summary>
public sealed class PlaygroundSceneViewModel : ObservableObject
{
    internal PlaygroundSceneViewModel(PlaygroundSceneDefinition definition, int index)
    {
        Definition = definition;
        Index = index;
    }

    /// <summary>Inhalt im Projekt.</summary>
    public PlaygroundSceneDefinition Definition { get; }

    /// <summary>Nummer 0 … (Taste 1 … 9).</summary>
    public int Index { get; }

    /// <summary>Nummer für die Anzeige und die Tasten 1–9 (ab 1).</summary>
    public int Number => Index + 1;

    /// <summary>Name.</summary>
    public string Name => Definition.Name;

    /// <summary>Läuft.</summary>
    public bool IsCurrent { get; internal set => SetProperty(ref field, value); }

    /// <summary>Kommt als Nächstes (Übergang läuft oder ist geplant).</summary>
    public bool IsNext { get; internal set => SetProperty(ref field, value); }

    /// <summary>Hinweis unter dem Namen („läuft“, „Übergang in 4 Takten“).</summary>
    public string HintText { get; internal set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Besetzung: je Klangkörper seine Farbe und ob er in der Szene spielt (in der Reihenfolge der Bühne).</summary>
    public IReadOnlyList<PlaygroundSceneMember> Members { get; internal set => SetProperty(ref field, value); } = [];

    /// <summary>
    /// Fortschritt der laufenden Szene 0 … 1: bis zum automatischen Weiterschalten, sonst innerhalb der Akkordfolge.
    /// Bei nicht laufenden Szenen 0.
    /// </summary>
    public double Progress { get; internal set => SetProperty(ref field, value); }
}

/// <summary>Ein Klangkörper in der Besetzungsleiste einer Szene.</summary>
/// <param name="ColorResourceKey">Ressourcenschlüssel der Farbe des Körpers.</param>
/// <param name="IsPlaying">True, wenn der Körper in der Szene mindestens einen Platz eingeschaltet hat.</param>
public sealed record PlaygroundSceneMember(string ColorResourceKey, bool IsPlaying);

/// <summary>Eine Taste der Spielfläche.</summary>
public sealed class PlaygroundKeyViewModel : ObservableObject
{
    internal PlaygroundKeyViewModel(int index, PlaygroundPitch pitch, string computerKey)
    {
        Index = index;
        Pitch = pitch;
        ComputerKey = computerKey;
    }

    /// <summary>Nummer von links.</summary>
    public int Index { get; }

    /// <summary>Ton oder Schlagzeugklang.</summary>
    public PlaygroundPitch Pitch { get; }

    /// <summary>Name („A“, „Snare“).</summary>
    public string Name => Pitch.Name;

    /// <summary>Taste der Computertastatur.</summary>
    public string ComputerKey { get; }

    /// <summary>Grundton der Tonart.</summary>
    public bool IsRoot => Pitch.IsRoot;

    /// <summary>Gehört zum laufenden Akkord (hell).</summary>
    public bool IsChordTone { get; internal set => SetProperty(ref field, value); }

    /// <summary>Gerade gedrückt.</summary>
    public bool IsPressed { get; internal set => SetProperty(ref field, value); }
}

/// <summary>Ein Akkord der Akkordfolge.</summary>
public sealed class PlaygroundChordViewModel : ObservableObject
{
    internal PlaygroundChordViewModel(string name, int degree)
    {
        Name = name;
        Degree = degree;
    }

    /// <summary>Name („Am“).</summary>
    public string Name { get; }

    /// <summary>Stufe der Tonart.</summary>
    public int Degree { get; }

    /// <summary>Läuft gerade.</summary>
    public bool IsCurrent { get; internal set => SetProperty(ref field, value); }
}

/// <summary>Ein Instrument in der Leiste „Auf die Bühne ziehen“.</summary>
/// <param name="Kind">Instrument.</param>
/// <param name="Name">Kurzname.</param>
public sealed record PlaygroundDockItem(InstrumentKind Kind, string Name);

/// <summary>Ein Klang (Preset) zur Auswahl für den gewählten Klangkörper.</summary>
/// <param name="Identifier">Preset-Kennung.</param>
/// <param name="Name">Anzeigename.</param>
public sealed record PlaygroundPresetItem(string Identifier, string Name);

/// <summary>Hilfen für Instrumentnamen und Presets.</summary>
internal static class PlaygroundSounds
{
    /// <summary>Instrumente, die auf den Spielplatz dürfen (eingebaut, ohne Dateien und ohne Plugins).</summary>
    public static IReadOnlyList<InstrumentKind> Kinds { get; } =
    [
        InstrumentKind.Pads, InstrumentKind.DrumMachine, InstrumentKind.MonoSynth, InstrumentKind.Keys, InstrumentKind.Organ,
        InstrumentKind.Poly, InstrumentKind.Wavetable, InstrumentKind.FmSynth, InstrumentKind.Supersaw, InstrumentKind.Rack,
        InstrumentKind.Swarm, InstrumentKind.Materia, InstrumentKind.Vector, InstrumentKind.Nebula, InstrumentKind.Prisma,
    ];

    /// <summary>Name des Presets oder des Instruments.</summary>
    public static string PresetName(InstrumentKind kind, string presetIdentifier, CultureInfo culture)
        => InstrumentCatalog.PresetsFor(kind).FirstOrDefault(preset => preset.Identifier == presetIdentifier) is { } preset
            ? preset.Name.ForCulture(culture)
            : InstrumentCatalog.Info(kind).Name.ForCulture(culture);
}

/// <summary>Ein Schlagpunkt der Taktanzeige.</summary>
public sealed class PlaygroundBeatDot : ObservableObject
{
    /// <summary>True für den laufenden Schlag.</summary>
    public bool IsCurrent { get; internal set => SetProperty(ref field, value); }
}
