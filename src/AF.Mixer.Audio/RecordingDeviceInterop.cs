using Microsoft.Win32;

namespace AF.Mixer.Audio;

/// <summary>
/// Kameras im System (Geräteklassen „Camera“ und „Image“) mit ihrer Gerätegruppe (Container-ID). Ein Mikrofon in
/// derselben Gruppe gehört zu einer Webcam.
/// </summary>
internal static unsafe partial class CameraDevices
{
    private const uint DigcfPresent = 0x2;
    private const uint DevpropTypeGuid = 0x0000000D;
    private static readonly Guid CameraClass = new("ca3e7ab9-b4c3-4ae6-8251-579ef933890f");
    private static readonly Guid ImageClass = new("6bdd1fc6-810f-11d0-bec7-08002be2092f");

    /// <summary>Gruppe der Eigenschaft DEVPKEY_Device_ContainerId (Nummer 2).</summary>
    public static readonly Guid ContainerIdFormat = new("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c");

    /// <summary>Gerätegruppen aller angeschlossenen Kameras; leer, wenn Windows sie nicht liefert.</summary>
    public static HashSet<Guid> ContainerIdentifiers()
    {
        HashSet<Guid> identifiers = [];
        foreach (Guid classIdentifier in new[] { CameraClass, ImageClass })
        {
            Guid deviceClass = classIdentifier;
            IntPtr deviceInfoSet = SetupDiGetClassDevsW(&deviceClass, null, IntPtr.Zero, DigcfPresent);
            if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
            {
                continue;
            }

            try
            {
                SpDevinfoData deviceInfo = new() { Size = (uint)sizeof(SpDevinfoData) };
                for (uint index = 0; SetupDiEnumDeviceInfo(deviceInfoSet, index, &deviceInfo) != 0; index++)
                {
                    DevPropKey key = new() { FormatIdentifier = ContainerIdFormat, PropertyIdentifier = 2 };
                    Guid container;
                    uint propertyType;
                    uint requiredSize;
                    if (SetupDiGetDevicePropertyW(deviceInfoSet, &deviceInfo, &key, &propertyType, (byte*)&container, (uint)sizeof(Guid), &requiredSize, 0) != 0
                        && propertyType == DevpropTypeGuid && container != Guid.Empty)
                    {
                        identifiers.Add(container);
                    }

                    deviceInfo.Size = (uint)sizeof(SpDevinfoData);
                }
            }
            finally
            {
                _ = SetupDiDestroyDeviceInfoList(deviceInfoSet);
            }
        }

        return identifiers;
    }

    /// <summary>Namen, an denen man eine Webcam erkennt, falls Windows keine Gerätegruppe liefert.</summary>
    public static bool LooksLikeCamera(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        string[] markers = ["webcam", "camera", "kamera", "c920", "c922", "c930", "brio", "lifecam", "facetime", "kiyo", "streamcam", "eos webcam"];
        string lower = " " + name.ToLowerInvariant() + " ";
        return markers.Any(marker => lower.Contains(marker, StringComparison.Ordinal));
    }

    [LibraryImport("setupapi.dll", SetLastError = true)]
    private static partial IntPtr SetupDiGetClassDevsW(Guid* classGuid, char* enumerator, IntPtr parentWindow, uint flags);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    private static partial int SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, SpDevinfoData* deviceInfoData);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    private static partial int SetupDiGetDevicePropertyW(IntPtr deviceInfoSet, SpDevinfoData* deviceInfoData, DevPropKey* propertyKey, uint* propertyType,
        byte* propertyBuffer, uint propertyBufferSize, uint* requiredSize, uint flags);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    private static partial int SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevinfoData
    {
        public uint Size;
        public Guid ClassGuid;
        public uint DeviceInstance;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DevPropKey
    {
        public Guid FormatIdentifier;
        public uint PropertyIdentifier;
    }
}

/// <summary>
/// Windows-Datenschutz für das Mikrofon: Ist „Zugriff auf das Mikrofon“ oder „Desktop-Apps Zugriff auf das Mikrofon
/// erlauben“ aus, liefern Aufnahmegeräte nichts.
/// </summary>
internal static class MicrophonePrivacy
{
    private const string ConsentStore = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";

    /// <summary>True, wenn Desktop-Programme das Mikrofon nicht nutzen dürfen.</summary>
    public static bool IsDesktopAccessBlocked()
    {
        try
        {
            return IsDenied(Registry.LocalMachine, ConsentStore) || IsDenied(Registry.CurrentUser, ConsentStore)
                || IsDenied(Registry.CurrentUser, ConsentStore + @"\NonPackaged");
        }
        catch (Exception exception) when (exception is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private static bool IsDenied(RegistryKey root, string path)
    {
        using RegistryKey? key = root.OpenSubKey(path);
        return key?.GetValue("Value") is string value && value.Equals("Deny", StringComparison.OrdinalIgnoreCase);
    }
}
