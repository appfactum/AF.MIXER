namespace AF.Mixer.Audio;

// Eigene COM-Deklarationen für die Gerätebenachrichtigungen von Windows (Core Audio, mmdeviceapi.h).
// NAudio 3 führt IMMNotificationClient nur noch intern; die Schnittstellen sind seit Windows Vista stabil.
// Die Schnittstellen sind öffentlich, weil COM nur öffentliche Schnittstellen an Windows weiterreichen kann
// (sonst lehnt Windows die Anmeldung des Rückrufs ab).

/// <summary>Zustand eines Audiogeräts (DEVICE_STATE_*).</summary>
public enum EndpointDeviceState
{
    Active = 0x1,
    Disabled = 0x2,
    NotPresent = 0x4,
    Unplugged = 0x8,
}

/// <summary>Richtung eines Audiogeräts (EDataFlow).</summary>
public enum EndpointDataFlow
{
    Render = 0,
    Capture = 1,
    All = 2,
}

/// <summary>Rolle eines Standardgeräts (ERole).</summary>
public enum EndpointRole
{
    Console = 0,
    Multimedia = 1,
    Communications = 2,
}

/// <summary>PROPERTYKEY: Gruppe und Nummer einer Geräteeigenschaft.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct EndpointPropertyKey
{
    /// <summary>Gruppe der Eigenschaft (fmtid).</summary>
    public Guid FormatIdentifier;

    /// <summary>Nummer der Eigenschaft (pid).</summary>
    public int PropertyIdentifier;
}

/// <summary>IMMNotificationClient – wird von Windows bei Geräteänderungen aufgerufen.</summary>
[ComImport]
[Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEndpointNotificationClient
{
    [PreserveSig]
    int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string deviceIdentifier, EndpointDeviceState newState);

    [PreserveSig]
    int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string deviceIdentifier);

    [PreserveSig]
    int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string deviceIdentifier);

    [PreserveSig]
    int OnDefaultDeviceChanged(EndpointDataFlow dataFlow, EndpointRole role, [MarshalAs(UnmanagedType.LPWStr)] string? defaultDeviceIdentifier);

    [PreserveSig]
    int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string deviceIdentifier, EndpointPropertyKey propertyKey);
}

/// <summary>IMMDeviceEnumerator – nur die hier benötigten Methoden sind typisiert; die Reihenfolge entspricht der VTable.</summary>
[ComImport]
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEndpointDeviceEnumerator
{
    [PreserveSig]
    int EnumAudioEndpoints(EndpointDataFlow dataFlow, int stateMask, out IntPtr deviceCollection);

    [PreserveSig]
    int GetDefaultAudioEndpoint(EndpointDataFlow dataFlow, EndpointRole role, out IntPtr endpoint);

    [PreserveSig]
    int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string deviceIdentifier, out IntPtr device);

    [PreserveSig]
    int RegisterEndpointNotificationCallback(IEndpointNotificationClient notificationClient);

    [PreserveSig]
    int UnregisterEndpointNotificationCallback(IEndpointNotificationClient notificationClient);
}

/// <summary>Die COM-Klasse MMDeviceEnumerator.</summary>
[ComImport]
[Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
internal class EndpointDeviceEnumeratorComObject
{
}

/// <summary>
/// Meldet sich bei Windows für Gerätebenachrichtigungen an und wieder ab.
/// </summary>
internal sealed class EndpointNotificationRegistration : IDisposable
{
    private readonly IEndpointDeviceEnumerator _deviceEnumerator;
    private readonly IEndpointNotificationClient _notificationClient;
    private bool _isDisposed;

    private EndpointNotificationRegistration(IEndpointDeviceEnumerator deviceEnumerator, IEndpointNotificationClient notificationClient)
    {
        _deviceEnumerator = deviceEnumerator;
        _notificationClient = notificationClient;
    }

    /// <summary>Meldet <paramref name="notificationClient"/> an; null, wenn Windows das ablehnt.</summary>
    public static EndpointNotificationRegistration? TryRegister(IEndpointNotificationClient notificationClient)
    {
        IEndpointDeviceEnumerator deviceEnumerator = (IEndpointDeviceEnumerator)new EndpointDeviceEnumeratorComObject();
        int resultCode = deviceEnumerator.RegisterEndpointNotificationCallback(notificationClient);
        if (resultCode < 0)
        {
            Marshal.ReleaseComObject(deviceEnumerator);
            return null;
        }

        return new EndpointNotificationRegistration(deviceEnumerator, notificationClient);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _ = _deviceEnumerator.UnregisterEndpointNotificationCallback(_notificationClient);
        Marshal.ReleaseComObject(_deviceEnumerator);
    }
}
