namespace VibranceStudio.Core.Monitoring;

/// <summary>Pure decisions used by the game-session restore logic (unit tested).</summary>
public static class RestorePolicy
{
    /// <summary>
    /// True when losing the foreground should restore the desktop colours.
    /// "Keep until exit" only suppresses the restore while the game process is alive.
    /// </summary>
    public static bool ShouldRestoreOnForegroundLoss(
        bool restoreOnGameExit,
        bool hasActiveProfile,
        bool activeProcessAlive)
    {
        return hasActiveProfile && (!restoreOnGameExit || !activeProcessAlive);
    }

    /// <summary>True when the active profile matched a new process (game restarted).</summary>
    public static bool ShouldReapplyForNewProcess(uint trackedProcessId, uint currentProcessId)
    {
        return trackedProcessId != 0 && currentProcessId != 0 && trackedProcessId != currentProcessId;
    }
}
