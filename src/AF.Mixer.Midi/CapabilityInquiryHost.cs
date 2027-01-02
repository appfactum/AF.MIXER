namespace AF.Mixer.Midi;

/// <summary>
/// Was AF.MIXER an einem Anschluss über sich berichten und umstellen kann: die MPE-Zone (als MIDI-CI-Profil) und der Stand
/// der Regler. Aufgerufen nur aus dem Thread des Anschlusses.
/// </summary>
public interface ICapabilityInquiryHost
{
    /// <summary>Zahl der Notenkanäle der unteren MPE-Zone (Hauptkanal 1); 0 = MPE ist aus.</summary>
    int MpeMemberChannels { get; }

    /// <summary>Schaltet die untere MPE-Zone ein oder mit 0 aus; klingende Noten enden, Regler gehen in die Ruhelage.</summary>
    void SetMpeZone(int memberChannels);

    /// <summary>Bericht über den Stand der Regler und Noten, wie sie an diesem Anschluss zuletzt ankamen.</summary>
    uint[] Report(in MessageReportRequest request);
}

/// <summary>Das MIDI-CI-Profil „MIDI Polyphonic Expression“ (M2-120-UM), das AF.MIXER selbst anbietet.</summary>
public static class MpeProfile
{
    /// <summary>Größte Zahl an Kanälen: Hauptkanal und 15 Notenkanäle.</summary>
    public const int MaximumChannels = 16;

    /// <summary>Hauptkanal, auf dem AF.MIXER das Profil anbietet (Kanal 1).</summary>
    public const int ManagerChannel = 0;

    /// <summary>Kennung des Profils: Standardprofil, MPE, Fassung 1, Mindestumfang erfüllt.</summary>
    public static ReadOnlySpan<byte> Identifier => [0x7E, 0x31, 0x00, 0x01, 0x01];

    /// <summary>Gehört eine Kennung zu MPE? Fassung und Umfang dürfen abweichen.</summary>
    public static bool Matches(ReadOnlySpan<byte> identifier) => identifier.Length >= CapabilityInquiry.ProfileIdentifierBytes && identifier[..3].SequenceEqual(Identifier[..3]);

    /// <summary>
    /// Umfang der Unterstützung: keine Rückmeldung zur Art der Kanalantwort; Tonhöhe, Druck und dritte Dimension (CC 74)
    /// werden verstanden.
    /// </summary>
    public static ReadOnlySpan<byte> SupportedFeatures => [0x00, 0x01, 0x01, 0x01];
}
