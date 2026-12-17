namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>Baut Patches im Code (Werks-Patches, Tests): Module setzen, Regler stellen, Kabel stecken.</summary>
public sealed class RackPatchBuilder
{
    private readonly RackPatch _patch;
    private int _nextColor;
    private int _cursorRow;
    private int _cursorPosition;

    /// <summary>Beginnt einen leeren Patch.</summary>
    /// <param name="rows">Zahl der Reihen.</param>
    public RackPatchBuilder(int rows = RackPatch.MinimumRows) => _patch = new RackPatch { Rows = rows };

    /// <summary>Setzt ein Modul an eine Stelle und stellt Regler; liefert seine Kennung.</summary>
    public int Add(string type, int row, int position, params (string Name, double Value)[] values)
    {
        RackModuleDescriptor descriptor = RackModuleCatalog.Find(type) ?? throw new ArgumentException("Unknown rack module: " + type, nameof(type));
        RackModuleState state = descriptor.CreateState(_patch.NextModuleId(), row, position);
        foreach ((string name, double value) in values)
        {
            if (descriptor.FindParameter(name) < 0)
            {
                throw new ArgumentException("Unknown parameter " + name + " of " + type, nameof(values));
            }

            state.Parameters[name] = descriptor.Parameters[descriptor.FindParameter(name)].Clamp(value);
        }

        _patch.Modules.Add(state);
        _patch.Rows = Math.Max(_patch.Rows, row + 1);
        return state.Id;
    }

    /// <summary>Setzt ein Modul rechts neben das vorige (am Reihenende in die nächste Reihe); liefert seine Kennung.</summary>
    public int Next(string type, params (string Name, double Value)[] values)
    {
        int width = RackModuleCatalog.Find(type)?.WidthHp ?? throw new ArgumentException("Unknown rack module: " + type, nameof(type));
        if (_cursorPosition + width > RackPatch.RowWidthHp)
        {
            NextRow();
        }

        int moduleId = Add(type, _cursorRow, _cursorPosition, values);
        _cursorPosition += width;
        return moduleId;
    }

    /// <summary>Die folgenden Module beginnen in der nächsten Reihe.</summary>
    public RackPatchBuilder NextRow()
    {
        if (_cursorPosition > 0)
        {
            _cursorRow++;
            _cursorPosition = 0;
        }

        return this;
    }

    /// <summary>Steckt ein Kabel (Farbe reihum aus der Palette).</summary>
    public RackPatchBuilder Cable(int fromModule, string fromPort, int toModule, string toPort)
    {
        _patch.Cables.Add(new RackCable(fromModule, fromPort, toModule, toPort, _nextColor));
        _nextColor = (_nextColor + 1) % RackCable.PaletteSize;
        return this;
    }

    /// <summary>Setzt Name und Notizen.</summary>
    public RackPatchBuilder Describe(string name, string notes)
    {
        _patch.Name = name;
        _patch.Notes = notes;
        return this;
    }

    /// <summary>Fertiger, geprüfter Patch.</summary>
    public RackPatch Build() => _patch.Normalize();
}
