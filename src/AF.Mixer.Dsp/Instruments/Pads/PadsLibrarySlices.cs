using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Ein Sample aus einer SF2- oder SFZ-Bibliothek, als Stück zum Zerlegen.</summary>
/// <param name="Name">Name des Samples (bzw. Bibliothek und Note).</param>
/// <param name="Sample">Klang (der gespielte Ausschnitt, Stereo-Paare zusammengelegt).</param>
/// <param name="RootKey">Grundton.</param>
public sealed record PadsLibraryPiece(string Name, PadSample Sample, int RootKey);

/// <summary>
/// Holt die Samples einer SF2- oder SFZ-Bibliothek als Stücke für AF Pads: je Tasten- und Anschlagsbereich ein Sample
/// (Stereo-Paare der SF2 werden zu einem Stereo-Klang, Loslass-Zonen fallen weg), nach Grundton und Anschlag geordnet,
/// höchstens 64. Für die Wellenform der Seite „Zerlegen“ lassen sie sich hintereinanderhängen.
/// </summary>
public static class PadsLibrarySlices
{
    /// <summary>Höchstens so viele Stücke (alle Pads).</summary>
    public const int MaximumPieces = PadsParameters.PadCount;

    /// <summary>Längstes Stück in Sekunden (längere werden gekürzt).</summary>
    public const double MaximumSeconds = 12.0;

    /// <summary>Die Bibliothek ist eine SF2- oder SFZ-Datei.</summary>
    public static bool IsLibraryFile(string? path) => Path.GetExtension(path ?? string.Empty).ToUpperInvariant() is ".SF2" or ".SFZ";

    /// <summary>Die Stücke eines Presets der Bibliothek (Stelle in <see cref="SampleLibrary.Presets"/>).</summary>
    public static IReadOnlyList<PadsLibraryPiece> FromLibrary(SampleLibrary library, int presetIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(library);
        int header = library.Presets.Count > 0 ? library.Presets[Math.Clamp(presetIndex, 0, library.Presets.Count - 1)].Index : 0;
        IReadOnlyList<SampleZone> zones = library.CreateZones(header);
        List<PadsLibraryPiece> pieces = [];
        foreach (IGrouping<(int, int, int, int), SampleZone> group in zones
            .Where(zone => zone.Trigger != SampleTrigger.Release && zone.Sample.Samples.Length > 0)
            .GroupBy(zone => (zone.LowKey, zone.HighKey, zone.LowVelocity, zone.HighVelocity)))
        {
            List<SampleZone> members = [.. group];
            SampleZone first = members[0];
            SampleZone? left = members.FirstOrDefault(zone => zone.Pan < -0.5);
            SampleZone? right = members.FirstOrDefault(zone => zone.Pan > 0.5);
            bool isPair = left is not null && right is not null && left.Sample.SampleRate == right.Sample.SampleRate && !ReferenceEquals(left.Sample, right.Sample);
            PadSample sample = isPair ? Combine(left!, right!) : Cut(first);
            int root = (int)Math.Round(first.RootKey);
            string name = isPair ? Clean(left!.Sample.Name) : (first.Sample.Name ?? string.Empty).Trim();
            pieces.Add(new PadsLibraryPiece(name.Length > 0 ? name : library.Name + " " + root.ToString(CultureInfo.InvariantCulture), sample with { Name = name.Length > 0 ? name : library.Name }, root));
        }

        return [.. pieces
            .OrderBy(piece => piece.RootKey)
            .ThenBy(piece => piece.Name, StringComparer.OrdinalIgnoreCase)
            .Take(MaximumPieces)];
    }

    /// <summary>
    /// Hängt die Stücke hintereinander (alle in der Abtastrate des ersten, Stereo, wenn eins stereo ist); liefert den Klang
    /// und den Beginn jedes Stücks.
    /// </summary>
    public static (PadSample Combined, IReadOnlyList<int> Starts) Concatenate(IReadOnlyList<PadsLibraryPiece> pieces, string name)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        if (pieces.Count == 0)
        {
            return (new PadSample(name, [], null, 44_100), []);
        }

        int rate = pieces[0].Sample.SampleRate;
        bool isStereo = pieces.Any(piece => piece.Sample.IsStereo);
        List<(float[] Left, float[] Right)> parts = [.. pieces.Select(piece => Resample(piece.Sample, rate))];
        int total = parts.Sum(part => part.Left.Length);
        float[] left = new float[total];
        float[] right = new float[total];
        List<int> starts = [];
        int position = 0;
        foreach ((float[] partLeft, float[] partRight) in parts)
        {
            starts.Add(position);
            Array.Copy(partLeft, 0, left, position, partLeft.Length);
            Array.Copy(partRight, 0, right, position, partRight.Length);
            position += partLeft.Length;
        }

        return (new PadSample(name, left, isStereo ? right : null, rate), starts);
    }

    private static PadSample Cut(SampleZone zone)
    {
        (long start, long end) = Range(zone);
        int length = (int)(end - start);
        float[] left = new float[length];
        Array.Copy(zone.Sample.Samples, start, left, 0, length);
        float[]? right = null;
        if (zone.Sample.RightSamples is { } source && source.Length >= end)
        {
            right = new float[length];
            Array.Copy(source, start, right, 0, length);
        }

        return new PadSample(zone.Sample.Name, left, right, zone.Sample.SampleRate);
    }

    private static PadSample Combine(SampleZone leftZone, SampleZone rightZone)
    {
        PadSample left = Cut(leftZone);
        PadSample right = Cut(rightZone);
        int length = Math.Min(left.Length, right.Length);
        return new PadSample(leftZone.Sample.Name, left.Left[..length], right.Left[..length], left.SampleRate);
    }

    private static (long Start, long End) Range(SampleZone zone)
    {
        long length = zone.Sample.Samples.Length;
        long start = Math.Clamp(zone.StartIndex, 0, Math.Max(0, length - 1));
        long end = Math.Clamp(zone.EndIndex <= start ? length : zone.EndIndex, start + 1, length);
        long maximum = (long)(MaximumSeconds * zone.Sample.SampleRate);
        return (start, Math.Min(end, start + maximum));
    }

    private static (float[] Left, float[] Right) Resample(PadSample sample, int rate)
    {
        float[] right = sample.Right ?? sample.Left;
        if (sample.SampleRate == rate || sample.SampleRate <= 0)
        {
            return (sample.Left, right);
        }

        double step = sample.SampleRate / (double)rate;
        int length = Math.Max(1, (int)(sample.Length / step));
        float[] newLeft = new float[length];
        float[] newRight = new float[length];
        for (int index = 0; index < length; index++)
        {
            double source = index * step;
            int position = Math.Min((int)source, sample.Length - 1);
            int next = Math.Min(position + 1, sample.Length - 1);
            float fraction = (float)(source - position);
            newLeft[index] = sample.Left[position] + ((sample.Left[next] - sample.Left[position]) * fraction);
            newRight[index] = right[position] + ((right[next] - right[position]) * fraction);
        }

        return (newLeft, newRight);
    }

    // SF2-Namen enden oft auf „L“/„R“ bzw. „(L)“; für das Stereo-Paar weg damit.
    private static string Clean(string name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        foreach (string suffix in new[] { "(L)", "(R)", "-L", "-R", "_L", "_R", " L", " R" })
        {
            if (trimmed.Length > suffix.Length + 1 && trimmed.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return trimmed[..^suffix.Length].Trim();
            }
        }

        return trimmed;
    }
}
