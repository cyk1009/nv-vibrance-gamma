namespace NvVibranceGamma.Core.Gamma;

/// <summary>
/// Abstraction over per-display gamma ramp IO so <see cref="GammaService"/> can be tested
/// without touching real hardware.
/// </summary>
public interface IRampAccess : IDisposable
{
    /// <summary>Reads the current ramp, or null when the display refuses / is gone.</summary>
    GammaRamp? Read(string deviceName);

    /// <summary>Writes a ramp. False when the OS/driver rejected the call.</summary>
    bool TryWrite(string deviceName, GammaRamp ramp);

    /// <summary>Drops any cached device context (display removed or mode changed).</summary>
    void Release(string deviceName);
}
