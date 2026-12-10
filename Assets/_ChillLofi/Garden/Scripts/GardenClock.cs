using System;

/// <summary>
/// The garden's time: real UTC seconds plus a saved offset. Timers are stored as end times on this clock, so
/// plants keep growing while the game is closed, and the cheat skips ahead by moving the offset.
/// </summary>
public static class GardenClock
{
    static readonly DateTime Epoch = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Seconds added by fast-forward; kept in GardenSaveData.ClockOffset.</summary>
    public static double Offset;

    public static double Now => (DateTime.UtcNow - Epoch).TotalSeconds + Offset;

    /// <summary>"12s", "1:05", "1h 03m".</summary>
    public static string Format(double seconds)
    {
        if (seconds < 0) seconds = 0;
        int s = (int)Math.Ceiling(seconds);
        if (s < 60) return $"{s}s";
        if (s < 3600) return $"{s / 60}:{s % 60:00}";
        return $"{s / 3600}h {(s % 3600) / 60:00}m";
    }
}
