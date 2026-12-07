using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI.Dispatching;
using VibranceStudio.Core;
using VibranceStudio.Core.Displays;
using VibranceStudio.Core.Gamma;
using VibranceStudio.Core.Logging;
using VibranceStudio.Core.Monitoring;
using VibranceStudio.Core.Profiles;
using VibranceStudio.Core.Vibrance;

namespace VibranceStudio.App.Services;

/// <summary>
/// Switches vibrance and gamma between the desktop values and the profile that owns the
/// foreground window. All driver writes happen on the UI thread (WinEvent callbacks and the
/// debounce timer are both delivered there).
/// </summary>
public sealed class AutomationService : IDisposable
{
    private const int DebounceMilliseconds = 150;

    private readonly AppHost _host;
    private readonly VibranceService _vibrance;
    private readonly ProfileStore _profileStore = new();
    private readonly ForegroundWatcher _watcher;
    private readonly FileSystemWatcher? _profilesWatcher;
    private readonly DispatcherQueue? _dispatcher;
    private readonly DispatcherQueueTimer? _debounce;
    private readonly DispatcherQueueTimer? _profilesReloadTimer;
    private readonly DispatcherQueueTimer? _foregroundPollTimer;
    private readonly DispatcherQueueTimer? _processExitTimer;
    private IntPtr _lastEvaluatedWindow;
    private uint _activeGameProcessId;
    private string _activeGameProcessName = string.Empty;
    private bool _loggedKeepWhileBackground;
    private bool _activeProfileInBackground;
    private IntPtr _pendingWindow;
    private DateTimeOffset _ignoreWatcherUntil;
    private bool _skipDesktopVibranceWrite;
    private bool _disposed;

    public AutomationService(AppHost host, VibranceService vibrance)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _vibrance = vibrance ?? throw new ArgumentNullException(nameof(vibrance));
        Profiles = _profileStore.Load();

        AdoptInitialVibrance();

        DispatcherQueue? queue = DispatcherQueue.GetForCurrentThread();
        _dispatcher = queue;
        if (queue is not null)
        {
            _debounce = queue.CreateTimer();
            _debounce.Interval = TimeSpan.FromMilliseconds(DebounceMilliseconds);
            _debounce.IsRepeating = false;
            _debounce.Tick += OnDebounceTick;

            _profilesReloadTimer = queue.CreateTimer();
            _profilesReloadTimer.Interval = TimeSpan.FromMilliseconds(500);
            _profilesReloadTimer.IsRepeating = false;
            _profilesReloadTimer.Tick += OnProfilesReloadTick;

            // Fallback for foreground changes that never raise EVENT_SYSTEM_FOREGROUND
            // (fullscreen games, virtual desktops, secure/UAC transitions, overlays).
            _foregroundPollTimer = queue.CreateTimer();
            _foregroundPollTimer.Interval = TimeSpan.FromMilliseconds(1500);
            _foregroundPollTimer.IsRepeating = true;
            _foregroundPollTimer.Tick += OnForegroundPollTick;
            _foregroundPollTimer.Start();

            // Used by "restore only after the game exits".
            _processExitTimer = queue.CreateTimer();
            _processExitTimer.Interval = TimeSpan.FromSeconds(1);
            _processExitTimer.IsRepeating = true;
            _processExitTimer.Tick += OnProcessExitTick;
        }

        // Pick up profile edits made outside the app (manual profiles.json edits, deletes).
        try
        {
            if (Directory.Exists(AppPaths.DataDirectory))
            {
                _profilesWatcher = new FileSystemWatcher(AppPaths.DataDirectory, "profiles.json")
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                    EnableRaisingEvents = true,
                };
                _profilesWatcher.Changed += OnProfilesFileChanged;
                _profilesWatcher.Created += OnProfilesFileChanged;
                _profilesWatcher.Deleted += OnProfilesFileChanged;
                _profilesWatcher.Renamed += OnProfilesFileChanged;
            }
        }
        catch (Exception exception)
        {
            Log.Warn("Could not watch profiles.json for external changes.", exception);
        }

        _watcher = new ForegroundWatcher();
        _watcher.ForegroundChanged += OnForegroundChanged;
        _watcher.DesktopSwitched += OnDesktopSwitched;

        if (IsPaused)
        {
            ApplyDefaultState();
        }
        else
        {
            ApplyDesktopState();
        }
    }

    public IReadOnlyList<GameProfile> Profiles { get; private set; }

    public GameProfile? ActiveProfile { get; private set; }

    public bool IsPaused => !_host.Settings.Automation.Enabled;

    public event EventHandler? StateChanged;

    /// <summary>Raised after profiles.json was changed outside the app and reloaded.</summary>
    public event EventHandler? ProfilesReloadedExternally;

    public void SetPaused(bool paused)
    {
        _host.Settings.Automation.Enabled = !paused;
        _host.Save();
        Log.Info($"Automation paused={paused}.");

        if (paused)
        {
            ClearActiveGameTracking();
            ActiveProfile = null;
            ApplyDefaultState();
        }
        else
        {
            Evaluate(ProcessQuery.GetForegroundWindow());
            if (ActiveProfile is null)
            {
                ApplyDesktopState();
            }
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetDesktopVibrance(double percent)
    {
        _host.Settings.DesktopVibrance = Math.Clamp(percent, 50, 100);
        _host.Save();

        if (ActiveProfile is null)
        {
            ApplyVibrance(_host.Settings.DesktopVibrance);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool SaveProfile(GameProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        bool wasActive = ActiveProfile?.Id == profile.Id;
        profile.VibrancePercent = Math.Clamp(profile.VibrancePercent, 50, 100);
        if (profile.Gamma is not null)
        {
            profile.Gamma = profile.Gamma.Normalized();
        }

        var profiles = Profiles.ToList();
        int index = profiles.FindIndex(existing => existing.Id == profile.Id);
        if (index >= 0)
        {
            profiles[index] = profile;
        }
        else
        {
            profiles.Add(profile);
        }

        Profiles = ProfileStore.Sanitize(profiles);
        bool saved = SaveProfilesToDisk();
        ReloadProfiles();

        if (Profiles.FirstOrDefault(existing => existing.Id == profile.Id) is { } updated)
        {
            if (wasActive && !updated.Enabled)
            {
                // Disabling the profile that is currently applied must restore the desktop.
                ActiveProfile = null;
                ApplyDesktopState(restoreNeutralGamma: true);
                Log.Info($"Profile '{updated.Name}' disabled while active; restored desktop.");
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
            else if (wasActive)
            {
                // Editing the active profile takes effect immediately.
                ActiveProfile = updated;
                ApplyProfileValues(updated, ProcessQuery.GetForegroundWindow());
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
            else if (updated.Enabled)
            {
                // Newly enabled profile may own the current foreground window.
                Evaluate(ProcessQuery.GetForegroundWindow());
            }
        }

        return saved;
    }

    public bool DeleteProfile(Guid profileId)
    {
        GameProfile? removed = Profiles.FirstOrDefault(profile => profile.Id == profileId);
        bool wasActive = ActiveProfile?.Id == profileId;

        Profiles = Profiles.Where(profile => profile.Id != profileId).ToList();
        bool saved = SaveProfilesToDisk();

        if (wasActive)
        {
            ActiveProfile = null;
            ApplyDesktopState(restoreNeutralGamma: true);
        }

        ReloadProfiles();
        Log.Info($"Deleted profile '{removed?.Name ?? profileId.ToString()}' (saved={saved}, wasActive={wasActive}).");
        return saved;
    }

    public void ReloadProfiles()
    {
        Profiles = _profileStore.Load();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Persists profiles and suppresses the watcher echo for this write.</summary>
    private bool SaveProfilesToDisk()
    {
        _ignoreWatcherUntil = DateTimeOffset.UtcNow.AddSeconds(2);
        return _profileStore.Save(Profiles);
    }

    /// <summary>Re-evaluates the current foreground window (used after display changes).</summary>
    public void Reevaluate()
    {
        if (_host.Settings.Automation.Enabled)
        {
            Evaluate(ProcessQuery.GetForegroundWindow());
        }

        UpdateProcessExitTimer();
    }

    /// <summary>
    /// Re-applies the currently intended colours after a display mode/topology change.
    /// Both the NVIDIA display handles and the ramp are rewritten; re-evaluating alone is
    /// not enough because the active profile is unchanged and would short-circuit.
    /// </summary>
    public void ReapplyCurrentState()
    {
        try
        {
            _vibrance.RefreshDisplays();

            if (!_host.Settings.Automation.Enabled)
            {
                ApplyDefaultState();
                StateChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            if (ActiveProfile is not null)
            {
                IntPtr foreground = ProcessQuery.GetForegroundWindow();
                ProcessInfo info = ProcessQuery.FromWindow(foreground);
                if (info.ProcessId != 0)
                {
                    _activeGameProcessId = info.ProcessId;
                    _activeGameProcessName = info.ProcessName;
                }

                ApplyProfileValues(ActiveProfile, foreground);
                UpdateProcessExitTimer();
                Log.Info($"Re-applied profile '{ActiveProfile.Name}' after display change.");
            }
            else
            {
                ApplyDesktopState();
                Log.Info("Re-applied desktop colour settings after display change.");
            }

            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            Log.Error("Re-applying colours after a display change failed.", exception);
        }
    }

    private void AdoptInitialVibrance()
    {
        if (_host.Settings.VibranceInitialized || !_vibrance.IsAvailable || _vibrance.Displays.Count == 0)
        {
            return;
        }

        VibranceDisplay primary = _vibrance.Displays[0];
        int level = _vibrance.CurrentLevel(primary);
        if (level < 0)
        {
            // Do not guess: leaving the value uninitialized keeps the driver untouched and
            // retries on the next start.
            Log.Warn("Could not read the current digital vibrance level; skipping adoption.");
            return;
        }

        double current = Math.Round(primary.LevelToPercent(level));
        _host.Settings.DesktopVibrance = Math.Clamp(current, 50, 100);
        _host.Settings.VibranceInitialized = true;
        _host.Save();
        _skipDesktopVibranceWrite = true;
        Log.Info($"Adopted current digital vibrance as desktop value ({current:0}%, level {level}).");
    }

    private void OnProfilesFileChanged(object sender, FileSystemEventArgs args)
    {
        // Ignore the change notifications caused by our own saves; reacting to them rebuilds
        // the games list and can make recycled ToggleSwitch containers write to other rows.
        if (DateTimeOffset.UtcNow < _ignoreWatcherUntil)
        {
            return;
        }

        // Editors may write the file in several steps; wait briefly before reading it.
        if (_profilesReloadTimer is not null)
        {
            _profilesReloadTimer.Stop();
            _profilesReloadTimer.Start();
        }
        else
        {
            _dispatcher?.TryEnqueue(ReloadProfilesFromDisk);
        }
    }

    private void OnProfilesReloadTick(DispatcherQueueTimer sender, object args)
    {
        sender.Stop();
        ReloadProfilesFromDisk();
    }

    private void ReloadProfilesFromDisk()
    {
        ReloadProfiles();
        Log.Info($"Profiles reloaded from disk ({Profiles.Count}).");

        if (ActiveProfile is { } active)
        {
            GameProfile? current = Profiles.FirstOrDefault(profile => profile.Id == active.Id);
            if (current is null || !current.Enabled)
            {
                ActiveProfile = null;
                ApplyDesktopState(restoreNeutralGamma: true);
                Log.Info($"Active profile '{active.Name}' no longer exists or is disabled; restored desktop.");
            }
        }

        ProfilesReloadedExternally?.Invoke(this, EventArgs.Empty);
    }

    private void OnDesktopSwitched(object? sender, EventArgs e)
    {
        Evaluate(ProcessQuery.GetForegroundWindow());
    }

    private void OnForegroundPollTick(DispatcherQueueTimer sender, object args)
    {
        if (!_host.Settings.Automation.Enabled)
        {
            return;
        }

        IntPtr foreground = ProcessQuery.GetForegroundWindow();
        if (foreground != IntPtr.Zero && foreground != _lastEvaluatedWindow)
        {
            Evaluate(foreground);
        }
    }

    private void OnForegroundChanged(object? sender, ForegroundChangedEventArgs args)
    {
        if (!_host.Settings.Automation.Enabled)
        {
            return;
        }

        _pendingWindow = args.WindowHandle;
        if (_debounce is null)
        {
            Evaluate(_pendingWindow);
            return;
        }

        _debounce.Stop();
        _debounce.Start();
    }

    private void OnDebounceTick(DispatcherQueueTimer sender, object args)
    {
        sender.Stop();
        Evaluate(_pendingWindow);
    }

    private void Evaluate(IntPtr window)
    {
        if (!_host.Settings.Automation.Enabled)
        {
            return;
        }

        _lastEvaluatedWindow = window;

        try
        {
            EvaluateCore(window);
        }
        catch (Exception exception)
        {
            Log.Error("Automatic profile evaluation failed.", exception);
        }
    }

    private void EvaluateCore(IntPtr window)
    {

        ProcessInfo info = ProcessQuery.FromWindow(window);
        GameProfile? match = ProfileMatcher.Find(Profiles, info.ExecutablePath, info.ProcessName, info.WindowTitle);

        if (match is null)
        {
            if (RestorePolicy.ShouldRestoreOnForegroundLoss(
                    _host.Settings.Automation.RestoreOnGameExit,
                    ActiveProfile is not null,
                    IsActiveGameProcessAlive()))
            {
                Deactivate();
            }
            else if (ActiveProfile is not null)
            {
                _activeProfileInBackground = true;
                if (!_loggedKeepWhileBackground)
                {
                    _loggedKeepWhileBackground = true;
                    Log.Info("Keeping game colours until the game process exits.");
                }
            }

            return;
        }

        if (ActiveProfile?.Id == match.Id)
        {
            if (RestorePolicy.ShouldReapplyForNewProcess(_activeGameProcessId, info.ProcessId))
            {
                _activeGameProcessId = info.ProcessId;
                _activeGameProcessName = info.ProcessName;
                _loggedKeepWhileBackground = false;
                _activeProfileInBackground = false;
                ApplyProfileValues(match, window);
                UpdateProcessExitTimer();
                Log.Info($"Game restarted (pid {info.ProcessId}); re-applied profile '{match.Name}'.");
            }
            else if (_activeProfileInBackground)
            {
                // The game may have reset the ramp while it was in the background.
                _activeProfileInBackground = false;
                ApplyProfileValues(match, window);
                Log.Info($"Returned to profile '{match.Name}'; re-applied colour settings.");
            }

            return;
        }

        Activate(match, window);
    }

    private void Activate(GameProfile profile, IntPtr window)
    {
        ActiveProfile = profile;

        ProcessInfo info = ProcessQuery.FromWindow(window);
        _activeGameProcessId = info.ProcessId;
        _activeGameProcessName = info.ProcessName;
        _loggedKeepWhileBackground = false;
        _activeProfileInBackground = false;

        ApplyProfileValues(profile, window);
        UpdateProcessExitTimer();

        profile.LastUsedUtc = DateTimeOffset.UtcNow;
        SaveProfilesToDisk();

        Log.Info($"Activated profile '{profile.Name}' ({profile.VibrancePercent:0}%, pid {info.ProcessId}).");
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyProfileValues(GameProfile profile, IntPtr window)
    {
        DisplayInfo? display = _host.DisplayForWindow(window);
        string? only = _host.Settings.Automation.PrimaryDisplayOnly ? display?.DeviceName : null;

        ApplyVibrance(profile.VibrancePercent, only);

        GammaSettings gamma = profile.Gamma ?? _host.Settings.DesktopGamma;
        string? gammaDevice = profile.Gamma is not null && _host.Settings.Automation.PrimaryDisplayOnly
            ? display?.DeviceName
            : null;
        _host.ApplyGammaTo(gamma, gammaDevice);
    }

    private void Deactivate()
    {
        if (ActiveProfile is null)
        {
            return;
        }

        ActiveProfile = null;
        ClearActiveGameTracking();
        ApplyDesktopState(restoreNeutralGamma: true);
        Log.Info("Restored desktop colour settings (vibrance + gamma).");
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private bool IsActiveGameProcessAlive()
    {
        if (_activeGameProcessId == 0)
        {
            return false;
        }

        try
        {
            using Process process = Process.GetProcessById((int)_activeGameProcessId);
            if (process.HasExited)
            {
                return false;
            }

            // Guard against PID reuse when the process name is readable.
            if (_activeGameProcessName.Length > 0)
            {
                try
                {
                    return string.Equals(process.ProcessName, _activeGameProcessName, StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
                {
                    return true;
                }
            }

            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (Win32Exception)
        {
            // Access denied: assume the game is still running rather than restoring too early.
            return true;
        }
    }

    private void ClearActiveGameTracking()
    {
        _activeGameProcessId = 0;
        _activeGameProcessName = string.Empty;
        _loggedKeepWhileBackground = false;
        _activeProfileInBackground = false;
        _processExitTimer?.Stop();
    }

    private void UpdateProcessExitTimer()
    {
        if (_processExitTimer is null)
        {
            return;
        }

        if (_host.Settings.Automation.Enabled &&
            _host.Settings.Automation.RestoreOnGameExit &&
            ActiveProfile is not null &&
            _activeGameProcessId != 0)
        {
            if (!_processExitTimer.IsRunning)
            {
                _processExitTimer.Start();
            }
        }
        else
        {
            _processExitTimer.Stop();
        }
    }

    private void OnProcessExitTick(DispatcherQueueTimer sender, object args)
    {
        if (!_host.Settings.Automation.Enabled || ActiveProfile is null)
        {
            sender.Stop();
            return;
        }

        if (IsActiveGameProcessAlive())
        {
            return;
        }

        Log.Info($"Game process {_activeGameProcessId} exited; re-evaluating.");
        IntPtr foreground = ProcessQuery.GetForegroundWindow();
        ProcessInfo info = ProcessQuery.FromWindow(foreground);
        GameProfile? match = ProfileMatcher.Find(Profiles, info.ExecutablePath, info.ProcessName, info.WindowTitle);

        if (match is not null && ActiveProfile.Id != match.Id)
        {
            ActiveProfile = null;
            ClearActiveGameTracking();
            Activate(match, foreground);
            return;
        }

        Deactivate();
    }

    /// <summary>Effects off: driver-default vibrance (50%) and Windows gamma baseline.</summary>
    private void ApplyDefaultState()
    {
        _vibrance.ResetToDefault();
        _host.RestoreAllGamma();
        Log.Info("Colour effects disabled; driver-default vibrance and Windows gamma baseline restored.");
    }

    private void ApplyDesktopState(bool restoreNeutralGamma = false)
    {
        // On the very first run we only record the existing driver level; rewriting it here
        // would silently reset the user's desktop vibrance.
        if (!_skipDesktopVibranceWrite)
        {
            ApplyVibrance(_host.Settings.DesktopVibrance);
        }

        _skipDesktopVibranceWrite = false;
        _host.ApplyDesktopGammaToAll(restoreNeutralGamma);
    }

    private void ApplyVibrance(double percent, string? onlyDeviceName = null)
    {
        if (!_vibrance.IsAvailable)
        {
            return;
        }

        if (!_vibrance.SetPercent(percent, onlyDeviceName))
        {
            Log.Warn($"Could not set digital vibrance to {percent:0}%.");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _watcher.ForegroundChanged -= OnForegroundChanged;
        _watcher.DesktopSwitched -= OnDesktopSwitched;
        _watcher.Dispose();

        if (_foregroundPollTimer is not null)
        {
            _foregroundPollTimer.Stop();
            _foregroundPollTimer.Tick -= OnForegroundPollTick;
        }

        if (_processExitTimer is not null)
        {
            _processExitTimer.Stop();
            _processExitTimer.Tick -= OnProcessExitTick;
        }

        if (_profilesWatcher is not null)
        {
            _profilesWatcher.EnableRaisingEvents = false;
            _profilesWatcher.Changed -= OnProfilesFileChanged;
            _profilesWatcher.Created -= OnProfilesFileChanged;
            _profilesWatcher.Deleted -= OnProfilesFileChanged;
            _profilesWatcher.Renamed -= OnProfilesFileChanged;
            _profilesWatcher.Dispose();
        }

        if (_debounce is not null)
        {
            _debounce.Stop();
            _debounce.Tick -= OnDebounceTick;
        }

        if (_profilesReloadTimer is not null)
        {
            _profilesReloadTimer.Stop();
            _profilesReloadTimer.Tick -= OnProfilesReloadTick;
        }

        ApplyDesktopState(restoreNeutralGamma: true);
    }
}
