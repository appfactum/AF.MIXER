using System.Globalization;
using AF.Mixer.Dsp;
using AF.Mixer.Engine.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Spitzenpegel eines Kanalzugs: die höchste Spitze seit dem Zurücksetzen als Zahl (bleibt stehen, Klick setzt zurück)
/// und eine kurz gehaltene Marke für die Pegelanzeige. Über 0 dBFS gilt der Kanal als übersteuert.
/// </summary>
public sealed class ChannelPeakHold : ObservableObject
{
    /// <summary>So lange bleibt die Marke in der Pegelanzeige stehen, bevor sie dem Pegel folgt.</summary>
    public const long MarkerHoldMilliseconds = 1500;

    private readonly PeakMeter _meter;
    private readonly Func<CultureInfo> _culture;
    private double _maximumDecibels = double.NegativeInfinity;
    private double _markerPosition;
    private long _markerSetAt;
    private bool _hasClipped;
    private string _text = "−∞";

    /// <summary>Erzeugt die Anzeige für einen Pegelmesser.</summary>
    public ChannelPeakHold(PeakMeter meter, Func<CultureInfo> culture)
    {
        ArgumentNullException.ThrowIfNull(meter);
        ArgumentNullException.ThrowIfNull(culture);
        _meter = meter;
        _culture = culture;
        ResetCommand = new RelayCommand(Reset);
    }

    /// <summary>Höchste Spitze seit dem Zurücksetzen in dBFS (−∞ ohne Signal).</summary>
    public double MaximumDecibels => _maximumDecibels;

    /// <summary>Höchste Spitze als Text, z. B. „−4,2“ oder „−∞“.</summary>
    public string Text
    {
        get => _text;
        private set => SetProperty(ref _text, value);
    }

    /// <summary>True, sobald eine Spitze über 0 dBFS lag (bis zum Zurücksetzen).</summary>
    public bool HasClipped
    {
        get => _hasClipped;
        private set => SetProperty(ref _hasClipped, value);
    }

    /// <summary>Kurz gehaltene Spitze für die Pegelanzeige, 0 bis 1 auf der gleichmäßigen Skala von <see cref="MeterScale"/>.</summary>
    public double MarkerPosition
    {
        get => _markerPosition;
        private set => SetProperty(ref _markerPosition, value);
    }

    /// <summary>Setzt Zahl und Übersteuerungs-Anzeige zurück.</summary>
    public IRelayCommand ResetCommand { get; }

    /// <summary>Übernimmt den Stand des Pegelmessers (einmal pro Bildschirmbild).</summary>
    public void Refresh(long nowMilliseconds)
    {
        float maximum = _meter.MaximumPeakSinceReset;
        double decibels = maximum <= 0f ? double.NegativeInfinity : AudioMath.GainToDecibels(maximum);
        if (decibels < MeterScale.MinimumDecibels)
        {
            decibels = double.NegativeInfinity;
        }

        // Zehntel genügen: sonst änderte sich der Text bei jedem Bild.
        if (double.IsNegativeInfinity(decibels) != double.IsNegativeInfinity(_maximumDecibels) || Math.Abs(decibels - _maximumDecibels) >= 0.05)
        {
            _maximumDecibels = decibels;
            Text = Format(decibels, _culture());
        }

        HasClipped = maximum > 1f;

        double current = MeterScale.ToDisplayPosition(Math.Max(_meter.LeftPeak, _meter.RightPeak));
        if (current >= _markerPosition)
        {
            _markerSetAt = nowMilliseconds;
            if (current - _markerPosition > 0.002)
            {
                MarkerPosition = current;
            }
        }
        else if (nowMilliseconds - _markerSetAt > MarkerHoldMilliseconds)
        {
            // Nach der Haltezeit fällt die Marke auf den Pegel zurück.
            _markerSetAt = nowMilliseconds;
            MarkerPosition = current;
        }
    }

    /// <summary>Spitzenpegel als Text ohne Einheit (Platz im Kanalzug ist knapp).</summary>
    public static string Format(double decibels, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (double.IsNegativeInfinity(decibels) || double.IsNaN(decibels))
        {
            return "−∞";
        }

        string digits = Math.Abs(decibels).ToString("0.0", culture);
        return decibels < -0.049 ? "−" + digits : decibels > 0.049 ? "+" + digits : digits;
    }

    private void Reset()
    {
        _meter.ResetClipIndicator();
        _maximumDecibels = double.NegativeInfinity;
        Text = "−∞";
        HasClipped = false;
    }
}
