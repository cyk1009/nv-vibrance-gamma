using System.Runtime.Versioning;
using NvVibranceGamma.Core.Interop;
using NvVibranceGamma.Core.Logging;

namespace NvVibranceGamma.Core.Platform;

/// <summary>System-wide hotkey registered on the hidden message window.</summary>
[SupportedOSPlatform("windows")]
public sealed class GlobalHotKey : IDisposable
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModNoRepeat = 0x4000;

    private readonly IntPtr _window;
    private readonly int _id;
    private bool _registered;

    public GlobalHotKey(IntPtr window, int id, uint modifiers, uint virtualKey)
    {
        _window = window;
        _id = id;
        _registered = NativeMethods.RegisterHotKey(window, id, modifiers | ModNoRepeat, virtualKey);

        if (!_registered)
        {
            Log.Warn($"RegisterHotKey failed for id {id} (virtual key 0x{virtualKey:X2}).");
        }
    }

    public bool IsRegistered => _registered;

    public void Dispose()
    {
        if (!_registered)
        {
            return;
        }

        _registered = false;
        if (!NativeMethods.UnregisterHotKey(_window, _id))
        {
            Log.Warn($"UnregisterHotKey failed for id {_id}.");
        }
    }
}
