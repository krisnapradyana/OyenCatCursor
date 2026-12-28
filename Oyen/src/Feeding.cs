using System;

namespace Oyen;

/// The rules for kibble. Five scoops make a meal; then the jar stays shut for two to three hours.
/// Everything is kept in the settings, so a restart changes nothing.
public sealed class Feeding
{
    public const int Meal = 5;
    public static readonly TimeSpan Shortest = TimeSpan.FromHours(2), Longest = TimeSpan.FromHours(3);

    readonly Settings _settings; readonly Action _save; readonly Random _random;
    public Func<DateTime> Now = () => DateTime.UtcNow;

    public Feeding(Settings settings, Action save, Random random = null) { _settings = settings; _save = save; _random = random ?? new Random(); }

    /// Scoops lying in the bowl.
    public float Bowl => _settings.Bowl;

    /// How long the jar stays shut; zero when it can be opened.
    public TimeSpan Shut
    {
        get
        {
            if (_settings.Scoops < Meal) return TimeSpan.Zero;
            var left = _settings.FullUntil - Now();
            if (left > Longest) { _settings.FullUntil = Now() + Longest; left = Longest; } // the PC's clock was set back
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    public int Left => _settings.Scoops < Meal ? Meal - _settings.Scoops : Shut > TimeSpan.Zero ? 0 : Meal;

    /// Puts one scoop into the bowl. False when the jar is shut.
    public bool Drop()
    {
        if (Left == 0) return false;
        if (_settings.Scoops >= Meal) _settings.Scoops = 0; // the wait is over: a new meal
        _settings.Scoops++; _settings.Bowl++;
        if (_settings.Scoops == Meal) _settings.FullUntil = Now() + Shortest + (Longest - Shortest) * _random.NextDouble();
        _save?.Invoke();
        return true;
    }

    public void Eat(float amount)
    {
        if (_settings.Bowl <= 0) return;
        _settings.Bowl = MathF.Max(0, _settings.Bowl - amount);
        if (_settings.Bowl == 0) _save?.Invoke();
    }

    /// What the jar's label says.
    public string Label
    {
        get
        {
            int left = Left;
            if (left > 0) return left == 1 ? "1 scoop left" : $"{left} scoops left";
            int minutes = (int)Math.Ceiling(Shut.TotalMinutes);
            return minutes >= 60 ? $"Full. Back in {minutes / 60} h {minutes % 60} min" : $"Full. Back in {minutes} min";
        }
    }
}
