using System;

public enum FocusPhase { Idle, Focus, ShortBreak, LongBreak }

/// <summary>
/// The contract between a focus (Pomodoro) timer and the music. The timer raises phase changes;
/// FocusMusicDirector listens. There's no timer in the game yet: a fake one can call Raise.
/// </summary>
public static class FocusEvents
{
    public static FocusPhase Current { get; private set; }
    public static event Action<FocusPhase, FocusPhase> PhaseChanged; // (from, to)

    public static void Raise(FocusPhase from, FocusPhase to)
    {
        Current = to;
        PhaseChanged?.Invoke(from, to);
    }

    /// <summary>Raise a change from the current phase.</summary>
    public static void Set(FocusPhase to)
    {
        if (to == Current) return;
        Raise(Current, to);
    }
}
