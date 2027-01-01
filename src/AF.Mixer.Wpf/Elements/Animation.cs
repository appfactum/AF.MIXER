using Avalonia;
using Avalonia.Data;
using System.Windows.Media;

namespace System.Windows;

/// <summary>Dauer einer Bewegung.</summary>
public readonly record struct Duration(TimeSpan TimeSpan)
{
    /// <summary>In WPF kann eine Dauer auch „automatisch“ sein; hier ist sie immer eine Zeit.</summary>
    public bool HasTimeSpan => true;

    /// <summary>Dauer aus einer Zeit.</summary>
    public static implicit operator Duration(TimeSpan timeSpan) => new(timeSpan);
}

/// <summary>Bewegt eine Zahl von einem Wert zu einem anderen.</summary>
public sealed class DoubleAnimation
{
    /// <summary>Bewegung vom jetzigen Wert zum Ziel.</summary>
    public DoubleAnimation(double to, Duration duration)
    {
        To = to;
        Duration = duration;
    }

    /// <summary>Bewegung zwischen zwei Werten.</summary>
    public DoubleAnimation(double from, double to, Duration duration)
        : this(to, duration) => From = from;

    /// <summary>Anfang; null = jetziger Wert.</summary>
    public double? From { get; }

    /// <summary>Ziel.</summary>
    public double To { get; }

    /// <summary>Dauer.</summary>
    public Duration Duration { get; }

    /// <summary>True: danach rückwärts.</summary>
    public bool AutoReverse { get; set; }

    /// <summary>True: endlos.</summary>
    public bool IsEndless { get; set; }

    /// <summary>True: am Ende sanft auslaufen (kubisch).</summary>
    public bool EasesOut { get; set; }

    /// <summary>True: am Anfang und Ende sanft (Sinus).</summary>
    public bool EasesInOut { get; set; }
}

/// <summary>Führt Bewegungen im Takt des Bildschirms aus.</summary>
public static class AnimationExtensions
{
    private static readonly AttachedProperty<Dictionary<AvaloniaProperty, Running>?> s_runningProperty
        = AvaloniaProperty.RegisterAttached<AvaloniaObject, Dictionary<AvaloniaProperty, Running>?>("RunningAnimations", typeof(AnimationExtensions));

    /// <summary>Beginnt eine Bewegung; null beendet die laufende und lässt wieder den eigentlichen Wert gelten.</summary>
    public static void BeginAnimation(this AvaloniaObject target, StyledProperty<double> property, DoubleAnimation? animation)
    {
        Dictionary<AvaloniaProperty, Running>? runningAnimations = target.GetValue(s_runningProperty);
        double currentValue = target.GetValue(property);
        if (runningAnimations is not null && runningAnimations.Remove(property, out Running? previous))
        {
            previous.Dispose();
        }

        if (animation is null)
        {
            return;
        }

        if (runningAnimations is null)
        {
            runningAnimations = [];
            target.SetValue(s_runningProperty, runningAnimations);
        }

        runningAnimations[property] = new Running(target, property, animation, animation.From ?? currentValue);
    }

    private sealed class Running : IDisposable
    {
        private readonly AvaloniaObject _target;
        private readonly StyledProperty<double> _property;
        private readonly DoubleAnimation _animation;
        private readonly double _from;
        private readonly long _startTicks = Stopwatch.GetTimestamp();
        private IDisposable? _value;
        private bool _isRunning;

        internal Running(AvaloniaObject target, StyledProperty<double> property, DoubleAnimation animation, double from)
        {
            _target = target;
            _property = property;
            _animation = animation;
            _from = from;
            if (animation.Duration.TimeSpan <= TimeSpan.Zero)
            {
                show(1.0);
                return;
            }

            show(0.0);
            _isRunning = true;
            CompositionTarget.Rendering += onRendering;
        }

        public void Dispose()
        {
            stop();
            _value?.Dispose();
        }

        private void stop()
        {
            if (_isRunning)
            {
                _isRunning = false;
                CompositionTarget.Rendering -= onRendering;
            }
        }

        private void onRendering(object? sender, EventArgs eventArguments)
        {
            double progress = Stopwatch.GetElapsedTime(_startTicks) / _animation.Duration.TimeSpan;
            double length = _animation.AutoReverse ? 2.0 : 1.0;
            if (!_animation.IsEndless && progress >= length)
            {
                show(_animation.AutoReverse ? 0.0 : 1.0);
                stop();
                return;
            }

            double phase = progress % length;
            show(phase > 1.0 ? 2.0 - phase : phase);
        }

        private void show(double phase)
        {
            double eased = _animation.EasesOut ? 1.0 - Math.Pow(1.0 - phase, 3.0)
                : _animation.EasesInOut ? 0.5 - (Math.Cos(phase * Math.PI) / 2.0)
                : phase;
            IDisposable? previous = _value;
            _value = _target.SetValue(_property, _from + ((_animation.To - _from) * eased), BindingPriority.Animation);
            previous?.Dispose();
        }
    }
}
