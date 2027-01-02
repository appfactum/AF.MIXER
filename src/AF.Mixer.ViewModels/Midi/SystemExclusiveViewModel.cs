using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Midi;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Midi;

/// <summary>Eine empfangene oder gesendete Nachricht in der Liste.</summary>
/// <param name="Time">Uhrzeit.</param>
/// <param name="IsOutgoing">Gesendet (sonst empfangen).</param>
/// <param name="DeviceName">Gerät.</param>
/// <param name="Message">Nachricht.</param>
public sealed record SystemExclusiveEntry(DateTime Time, bool IsOutgoing, string DeviceName, SystemExclusiveMessage Message)
{
    private const int MaximumPreviewBytes = 4_096;

    /// <summary>Uhrzeit mit Zehntelsekunden.</summary>
    public string TimeText => Time.ToString("HH:mm:ss.f", CultureInfo.InvariantCulture);

    /// <summary>Pfeil für die Richtung.</summary>
    public string DirectionSymbol => IsOutgoing ? "→" : "←";

    /// <summary>Was die Nachricht ist.</summary>
    public string Description => Message.Describe();

    /// <summary>Größe mit Rahmen.</summary>
    public string SizeText => (Message.Format == SystemExclusiveFormat.SevenBit ? Message.Data.Length + 2 : Message.Data.Length).ToString("N0", CultureInfo.CurrentCulture) + " B";

    /// <summary>Inhalt als Hex-Text.</summary>
    public string HexText => SystemExclusiveMessage.ToHex(Message.Format == SystemExclusiveFormat.SevenBit ? Message.ToFramedBytes() : Message.Data, MaximumPreviewBytes);
}

/// <summary>Ein Profil eines gefundenen Geräts mit Schalter.</summary>
public sealed class InquiredProfileViewModel(DeviceProfile profile, string scopeText, Action<bool> setEnabled) : ObservableObject
{
    /// <summary>Kennung und Geltungsbereich.</summary>
    public string Title => (MpeProfile.Matches(profile.Identifier) ? "MPE" : profile.IdentifierText) + " · " + scopeText;

    /// <summary>Eingeschaltet; das Gerät bestätigt die Änderung, danach wird die Anzeige neu aufgebaut.</summary>
    public bool IsEnabled
    {
        get => profile.IsEnabled;
        set
        {
            if (value != profile.IsEnabled)
            {
                setEnabled(value);
            }
        }
    }
}

/// <summary>Ein über MIDI-CI gefundenes Gerät in der Anzeige.</summary>
/// <param name="Title">Hersteller und Modell.</param>
/// <param name="Detail">Anschluss, Kennung, Fähigkeiten.</param>
/// <param name="Profiles">Profile.</param>
/// <param name="Properties">Eigenschaften: Name und Inhalt.</param>
/// <param name="RequestReportCommand">Holt den Stand der Regler; null, wenn das Gerät das nicht kann.</param>
public sealed record InquiredDeviceEntry(string Title, string Detail, IReadOnlyList<InquiredProfileViewModel> Profiles, IReadOnlyList<KeyValuePair<string, string>> Properties, IRelayCommand? RequestReportCommand)
{
    /// <summary>Es gibt Profile.</summary>
    public bool HasProfiles => Profiles.Count > 0;

    /// <summary>Das Gerät schickt auf Wunsch den Stand seiner Regler.</summary>
    public bool CanReport => RequestReportCommand is not null;
}

/// <summary>
/// Fenster „MIDI-Geräte und SysEx“: zeigt empfangene Nachrichten, sendet Dateien und eigene Nachrichten, sichert Dumps,
/// lädt DX7-Klänge in den FM-Synthesizer und fragt Geräte nach ihren Fähigkeiten (MIDI-CI).
/// </summary>
public sealed class SystemExclusiveViewModel : ObservableObject
{
    private const int MaximumEntries = 500;
    private const int PauseBetweenMessagesMilliseconds = 60;

    private readonly MainViewModel _main;
    private readonly IMidiOutputService _output;
    private readonly IFileDialogService _fileDialogs;
    private readonly IDialogService _dialogs;
    private readonly ILocalizationService _localization;
    private readonly Lock _sessionLock = new();
    private readonly Dictionary<string, CapabilityInquirySession> _sessions = new(StringComparer.Ordinal);
    private int _isRefreshQueued;

    /// <summary>Erzeugt das Fenstermodell.</summary>
    public SystemExclusiveViewModel(MainViewModel main, IMidiOutputService output, IFileDialogService fileDialogs, IDialogService dialogs, ILocalizationService localization)
    {
        _main = main;
        _output = output;
        _fileDialogs = fileDialogs;
        _dialogs = dialogs;
        _localization = localization;
        ClearCommand = new RelayCommand(() =>
        {
            Entries.Clear();
            SelectedEntry = null;
        });
        SaveCommand = new RelayCommand(Save, () => HasSavableEntries);
        SendFileCommand = new AsyncRelayCommand(SendFileAsync, () => OutputName.Length > 0);
        SendTextCommand = new RelayCommand(SendText, () => OutputName.Length > 0 && SystemExclusiveMessage.ParseHex(MessageText) is not null);
        SendSelectedCommand = new RelayCommand(SendSelected, () => OutputName.Length > 0 && SelectedEntry?.Message.Format == SystemExclusiveFormat.SevenBit);
        IdentifyCommand = new RelayCommand(() => SendMessage(SystemExclusiveMessage.IdentityRequest), () => OutputName.Length > 0);
        DiscoverCommand = new RelayCommand(Discover);
        LoadVoicesCommand = new RelayCommand(LoadVoices, () => SelectedVoiceCount > 0);
        InsertIntoClipCommand = new RelayCommand(InsertIntoClip, () => SelectedEntry?.Message.Format == SystemExclusiveFormat.SevenBit);
    }

    /// <summary>Softwarestand, wie ihn andere Geräte sehen.</summary>
    internal static string SoftwareVersion => typeof(SystemExclusiveViewModel).Assembly.GetName().Version?.ToString(3) ?? "2.0.0";

    /// <summary>Die letzten Nachrichten, neueste zuerst.</summary>
    public ObservableCollection<SystemExclusiveEntry> Entries { get; } = [];

    /// <summary>Über MIDI-CI gefundene Geräte.</summary>
    public IReadOnlyList<InquiredDeviceEntry> Devices
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasDevices));
            }
        }
    } = [];

    /// <summary>Mindestens ein Gerät hat geantwortet.</summary>
    public bool HasDevices => Devices.Count > 0;

    /// <summary>Gewählte Nachricht.</summary>
    public SystemExclusiveEntry? SelectedEntry
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                SelectedVoiceCount = value is null ? 0 : CountVoices(value.Message);
                OnPropertyChanged(nameof(SelectedVoiceCount));
                OnPropertyChanged(nameof(SelectedHexText));
                RefreshCommands();
            }
        }
    }

    /// <summary>Inhalt der gewählten Nachricht.</summary>
    public string SelectedHexText => SelectedEntry?.HexText ?? string.Empty;

    /// <summary>Zahl der DX7-Klänge in der gewählten Nachricht.</summary>
    public int SelectedVoiceCount { get; private set; }

    /// <summary>Ausgang, an den gesendet wird (leer = keiner gewählt).</summary>
    public string OutputName
    {
        get;
        set
        {
            if (SetProperty(ref field, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(OutputText));
                RefreshCommands();
            }
        }
    } = string.Empty;

    /// <summary>Ausgang als Text.</summary>
    public string OutputText => OutputName.Length > 0 ? OutputName : _localization["Mackie_None"];

    /// <summary>Auswahl des Ausgangs.</summary>
    public IReadOnlyList<MenuEntryViewModel> OutputMenu => [.. _output.DeviceNames.Select(name => MenuEntryViewModel.Item(name, new RelayCommand(() => OutputName = name), name == OutputName))];

    /// <summary>Eigene Nachricht als Hex-Text.</summary>
    public string MessageText
    {
        get;
        set
        {
            if (SetProperty(ref field, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(IsMessageTextInvalid));
                SendTextCommand.NotifyCanExecuteChanged();
            }
        }
    } = string.Empty;

    /// <summary>Der eingegebene Text ist keine gültige Nachricht.</summary>
    public bool IsMessageTextInvalid => MessageText.Length > 0 && SystemExclusiveMessage.ParseHex(MessageText) is null;

    /// <summary>Rückmeldung zur letzten Aktion.</summary>
    public string StatusText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Leert die Liste.</summary>
    public IRelayCommand ClearCommand { get; }

    /// <summary>Sichert die gewählte Nachricht, sonst alle empfangenen, als .syx-Datei.</summary>
    public IRelayCommand SaveCommand { get; }

    /// <summary>Sendet eine .syx-Datei.</summary>
    public IAsyncRelayCommand SendFileCommand { get; }

    /// <summary>Sendet die eingegebene Nachricht.</summary>
    public IRelayCommand SendTextCommand { get; }

    /// <summary>Sendet die gewählte Nachricht.</summary>
    public IRelayCommand SendSelectedCommand { get; }

    /// <summary>Fragt Hersteller und Modell ab („Identity Request“).</summary>
    public IRelayCommand IdentifyCommand { get; }

    /// <summary>Fragt alle Geräte über MIDI-CI nach ihren Fähigkeiten.</summary>
    public IRelayCommand DiscoverCommand { get; }

    /// <summary>Lädt die DX7-Klänge der gewählten Nachricht in eine Spur mit dem FM-Synthesizer.</summary>
    public IRelayCommand LoadVoicesCommand { get; }

    /// <summary>Fügt die gewählte Nachricht an der Abspielposition in die gewählte Spur ein.</summary>
    public IRelayCommand InsertIntoClipCommand { get; }

    private bool HasSavableEntries => SelectedEntry is { } selected
        ? selected.Message.Format == SystemExclusiveFormat.SevenBit
        : Entries.Any(entry => !entry.IsOutgoing && entry.Message.Format == SystemExclusiveFormat.SevenBit);

    /// <summary>Wählt einen Ausgang vor und liest die Anschlüsse neu (beim Öffnen des Fensters).</summary>
    public void Refresh()
    {
        IReadOnlyList<string> names = _output.DeviceNames;
        if (!names.Contains(OutputName))
        {
            OutputName = names.Count > 0 ? names[0] : string.Empty;
        }

        OnPropertyChanged(nameof(OutputMenu));
    }

    /// <summary>Nimmt eine empfangene Nachricht entgegen (Thread des MIDI-Eingangs).</summary>
    public void Receive(MidiSystemExclusiveInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Message.IsCapabilityInquiry)
        {
            SessionFor(input.DeviceName).Handle(input.Message, input.InquiryHost);
        }

        _dialogs.RunOnUiThread(() => Add(new SystemExclusiveEntry(DateTime.Now, IsOutgoing: false, input.DeviceName, input.Message)));
    }

    /// <summary>Meldet sich bei allen Geräten ab (Programmende).</summary>
    public void Leave()
    {
        foreach (CapabilityInquirySession session in Sessions())
        {
            session.Leave();
        }
    }

    private static int CountVoices(SystemExclusiveMessage message)
    {
        if (message.Format != SystemExclusiveFormat.SevenBit || message.Data.Length == 0 || message.Data[0] != 0x43)
        {
            return 0;
        }

        try
        {
            return Dx7Sysex.Read(message.ToFramedBytes()).Voices.Count;
        }
        catch (InvalidDataException)
        {
            return 0;
        }
    }

    private CapabilityInquirySession[] Sessions()
    {
        lock (_sessionLock)
        {
            return [.. _sessions.Values];
        }
    }

    private CapabilityInquirySession SessionFor(string inputName)
    {
        lock (_sessionLock)
        {
            if (!_sessions.TryGetValue(inputName, out CapabilityInquirySession? session))
            {
                session = new CapabilityInquirySession(message => SendToPartner(inputName, message), SoftwareVersion, packets => _output.SendPackets(MidiDeviceNames.Resolve(inputName, _output.DeviceNames), packets));
                session.DevicesChanged += (_, _) => QueueDeviceRefresh();
                _sessions[inputName] = session;
            }

            return session;
        }
    }

    // Antworten gehen an den Ausgang desselben Geräts.
    private void SendToPartner(string inputName, byte[] message)
        => _output.SendSystemExclusiveTo(MidiDeviceNames.Resolve(inputName, _output.DeviceNames), message);

    private void Discover()
    {
        foreach (string inputName in _main.MidiDeviceNames)
        {
            SessionFor(inputName).Discover();
        }

        RefreshDevices();
        StatusText = _localization["Sysex_Searching"];
    }

    private void QueueDeviceRefresh()
    {
        // Ein Gerät schickt viele Antworten kurz nacheinander: einmal auffrischen genügt.
        if (Interlocked.Exchange(ref _isRefreshQueued, 1) == 0)
        {
            _dialogs.RunOnUiThread(() =>
            {
                Volatile.Write(ref _isRefreshQueued, 0);
                RefreshDevices();
            });
        }
    }

    private void RefreshDevices()
    {
        List<InquiredDeviceEntry> devices = [];
        KeyValuePair<string, CapabilityInquirySession>[] sessions;
        lock (_sessionLock)
        {
            sessions = [.. _sessions];
        }

        foreach ((string portName, CapabilityInquirySession session) in sessions)
        {
            foreach (InquiredDevice device in session.Devices)
            {
                string[] parts =
                [
                    portName,
                    device.ProductInstance,
                    device.Categories.HasFlag(CapabilityCategories.Profiles) ? _localization["Sysex_Profiles"] : string.Empty,
                    device.Categories.HasFlag(CapabilityCategories.Properties) ? _localization["Sysex_Properties"] : string.Empty,
                    device.Categories.HasFlag(CapabilityCategories.ProcessInquiry) ? "Process Inquiry" : string.Empty,
                ];
                devices.Add(new InquiredDeviceEntry(
                    device.DisplayName,
                    string.Join(" · ", parts.Where(part => part.Length > 0)),
                    [.. device.Profiles.Select(profile => new InquiredProfileViewModel(profile, ScopeText(profile.DeviceIdentifier), isEnabled => session.SetProfile(device, profile, isEnabled)))],
                    [.. device.Properties.Where(property => property.Key != "ResourceList").OrderBy(property => property.Key, StringComparer.Ordinal)],
                    device.SupportsMessageReport ? new RelayCommand(() => session.RequestReport(device)) : null));
            }
        }

        Devices = devices;
    }

    private string ScopeText(int deviceIdentifier) => deviceIdentifier < 16
        ? string.Format(_localization.CurrentCulture, _localization["MidiLearn_Channel"], deviceIdentifier + 1)
        : _localization["Sysex_WholeDevice"];

    private void Add(SystemExclusiveEntry entry)
    {
        Entries.Insert(0, entry);
        while (Entries.Count > MaximumEntries)
        {
            Entries.RemoveAt(Entries.Count - 1);
        }

        SaveCommand.NotifyCanExecuteChanged();
    }

    private void RefreshCommands()
    {
        SaveCommand.NotifyCanExecuteChanged();
        SendFileCommand.NotifyCanExecuteChanged();
        SendTextCommand.NotifyCanExecuteChanged();
        SendSelectedCommand.NotifyCanExecuteChanged();
        IdentifyCommand.NotifyCanExecuteChanged();
        LoadVoicesCommand.NotifyCanExecuteChanged();
        InsertIntoClipCommand.NotifyCanExecuteChanged();
    }

    private bool SendMessage(byte[] message)
    {
        bool isSent = _output.SendSystemExclusiveTo(OutputName, message);
        if (isSent)
        {
            Add(new SystemExclusiveEntry(DateTime.Now, IsOutgoing: true, OutputName, new SystemExclusiveMessage(SystemExclusiveFormat.SevenBit, SystemExclusiveMessage.Unframe(message).ToArray())));
        }

        StatusText = isSent ? string.Empty : string.Format(_localization.CurrentCulture, _localization["Sysex_SendFailed"], OutputName);
        return isSent;
    }

    private void SendText()
    {
        foreach (byte[] message in SystemExclusiveMessage.ParseHex(MessageText) ?? [])
        {
            if (!SendMessage(message))
            {
                return;
            }
        }
    }

    private void SendSelected()
    {
        if (SelectedEntry is { } entry)
        {
            SendMessage(entry.Message.ToFramedBytes());
        }
    }

    private async Task SendFileAsync()
    {
        if (_fileDialogs.ShowOpenSystemExclusiveDialog() is not string filePath)
        {
            return;
        }

        IReadOnlyList<byte[]> messages;
        try
        {
            messages = SystemExclusiveMessage.SplitFramed(await File.ReadAllBytesAsync(filePath).ConfigureAwait(true));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = exception.Message;
            return;
        }

        if (messages.Count == 0)
        {
            StatusText = _localization["Sysex_FileEmpty"];
            return;
        }

        for (int messageIndex = 0; messageIndex < messages.Count; messageIndex++)
        {
            if (!SendMessage(messages[messageIndex]))
            {
                return;
            }

            // Ältere Geräte brauchen zwischen zwei Nachrichten Zeit zum Speichern.
            await Task.Delay(PauseBetweenMessagesMilliseconds).ConfigureAwait(true);
        }

        StatusText = string.Format(_localization.CurrentCulture, _localization["Sysex_FileSent"], Path.GetFileName(filePath), messages.Count);
    }

    private void Save()
    {
        List<byte[]> messages = SelectedEntry is { } selected
            ? [selected.Message.ToFramedBytes()]
            : [.. Entries.Where(entry => !entry.IsOutgoing && entry.Message.Format == SystemExclusiveFormat.SevenBit && !entry.Message.IsCapabilityInquiry).Reverse().Select(entry => entry.Message.ToFramedBytes())];
        string suggestedName = SelectedEntry is { } entry ? entry.DeviceName + " " + entry.Description : "SysEx";
        if (messages.Count == 0 || _fileDialogs.ShowSaveSystemExclusiveDialog(suggestedName.Replace('·', '-').Trim()) is not string filePath)
        {
            return;
        }

        try
        {
            File.WriteAllBytes(filePath, [.. messages.SelectMany(message => message)]);
            StatusText = string.Format(_localization.CurrentCulture, _localization["Sysex_Saved"], Path.GetFileName(filePath));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = exception.Message;
        }
    }

    private void LoadVoices()
    {
        if (SelectedEntry is not { } entry)
        {
            return;
        }

        string folder = Path.Combine(_main.ProjectsFolder, "SysEx");
        try
        {
            Directory.CreateDirectory(folder);
            string filePath = Path.Combine(folder, "DX7 " + entry.Time.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture) + ".syx");
            File.WriteAllBytes(filePath, entry.Message.ToFramedBytes());
            if (_main.SelectedTrack is { } track && track.Runtime.Definition.InstrumentKind == InstrumentKind.FmSynth)
            {
                _ = _main.LoadSoundFileFromPathAsync(track, filePath);
            }
            else
            {
                _main.AddTrack(InstrumentKind.FmSynth, presetIdentifier: null, filePath);
            }

            StatusText = string.Format(_localization.CurrentCulture, _localization["Sysex_VoicesLoaded"], SelectedVoiceCount);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = exception.Message;
        }
    }

    private void InsertIntoClip()
    {
        if (SelectedEntry is { } entry)
        {
            StatusText = _main.InsertSystemExclusive(entry.Message.ToFramedBytes())
                ? _localization["Sysex_Inserted"]
                : _localization["Sysex_InsertNeedsClip"];
        }
    }
}
