namespace AF.Mixer.Audio.Linux;

/// <summary>Programme des Systems.</summary>
internal static class SystemTools
{
    /// <summary>Sucht ein Programm in den Ordnern aus PATH; null, wenn es nicht installiert ist.</summary>
    public static string? Find(string programName)
    {
        foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/usr/local/bin").Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            string path = Path.Combine(folder, programName);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }
}
