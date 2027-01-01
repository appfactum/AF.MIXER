using static AF.Mixer.Audio.Mac.CoreAudio;

namespace AF.Mixer.Audio.Mac;

/// <summary>Ein Prozess, der Ton verwendet. Hilfsprozesse (Browser-Reiter) gehören zum umgebenden Programm.</summary>
/// <param name="Number">Nummer bei Core Audio.</param>
/// <param name="ProcessId">Prozess.</param>
/// <param name="ProgramPath">Programm (Ordner „….app“) oder Programmdatei; zugleich die Kennung im Projekt.</param>
/// <param name="IsPlaying">True, solange er etwas ausgibt.</param>
internal sealed unsafe partial record AudioProcess(uint Number, int ProcessId, string ProgramPath, bool IsPlaying)
{
    private const string BundleExtension = ".app";

    /// <summary>Name des Programms.</summary>
    public string ProgramName => Path.GetFileNameWithoutExtension(ProgramPath);

    /// <summary>Alle Prozesse, die sich bei Core Audio gemeldet haben, außer AF.MIXER (ab macOS 14.2).</summary>
    public static IReadOnlyList<AudioProcess> Others()
    {
        List<AudioProcess> processes = [];
        foreach (uint number in ReadList<uint>(SystemObject, "prs#", Global))
        {
            int processId = Read(number, "ppid", Global, -1);
            if (processId > 0 && processId != Environment.ProcessId && ProgramOf(pathOf(processId)) is { Length: > 0 } path)
            {
                processes.Add(new AudioProcess(number, processId, path, Read<uint>(number, "piro", Global) != 0));
            }
        }

        return processes;
    }

    /// <summary>Nummer des eigenen Prozesses; 0, solange er keinen Ton verwendet.</summary>
    public static uint Own()
        => ReadList<uint>(SystemObject, "prs#", Global).FirstOrDefault(number => Read(number, "ppid", Global, -1) == Environment.ProcessId);

    /// <summary>Äußerstes Programmpaket zu einer Programmdatei, sonst die Datei selbst.</summary>
    internal static string ProgramOf(string executablePath)
    {
        int end = executablePath.IndexOf(BundleExtension + "/", StringComparison.OrdinalIgnoreCase);
        return end < 0 ? executablePath : executablePath[..(end + BundleExtension.Length)];
    }

    private static string pathOf(int processId)
    {
        const int Capacity = 4_096;
        byte* path = stackalloc byte[Capacity];
        int length = proc_pidpath(processId, path, Capacity);
        return length > 0 ? System.Text.Encoding.UTF8.GetString(path, length) : string.Empty;
    }

    [LibraryImport("/usr/lib/libproc.dylib")]
    private static partial int proc_pidpath(int processId, byte* path, uint capacity);
}
