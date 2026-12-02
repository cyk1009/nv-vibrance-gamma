using System.Runtime.Versioning;
using VibranceStudio.Core.Interop.NvApi;
using VibranceStudio.Core.Logging;

namespace VibranceStudio.Core.Gamma;

/// <summary>
/// Writes gamma through NVIDIA's driver interface
/// (<c>NvAPI_DISP_SetTargetGammaCorrection</c>, the same path the NVIDIA Control Panel uses)
/// instead of the Windows GDI ramp. Undocumented by NVIDIA; falls back to GDI when unavailable.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class NvApiGammaAccess : IDisposable
{
    private readonly NvApiNative _api = new();
    private bool _disposed;

    public NvApiGammaAccess()
    {
        try
        {
            if (!_api.TryInitialize(out string error))
            {
                ErrorMessage = error;
                return;
            }

            if (!_api.SupportsGammaCorrection)
            {
                ErrorMessage = "当前 NVIDIA 驱动不提供 NvAPI_DISP_SetTargetGammaCorrection。";
                return;
            }

            IsAvailable = _api.Displays.Count > 0;
            Log.Info($"NVIDIA gamma: displays={_api.Displays.Count}, displayIds={_api.DisplayIdCount}.");
            if (!IsAvailable)
            {
                ErrorMessage = "NVIDIA 伽马接口没有可用显示器。";
            }
        }
        catch (Exception exception)
        {
            ErrorMessage = exception.Message;
            Log.Warn("NVIDIA gamma backend initialization failed.", exception);
        }
    }

    public bool IsAvailable { get; }

    public string ErrorMessage { get; } = string.Empty;

    public bool TryWrite(string deviceName, GammaSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return TryWriteRamp(deviceName, GammaCurve.Build(settings));
    }

    public bool TryWriteRamp(string deviceName, GammaRamp ramp)
    {
        ArgumentNullException.ThrowIfNull(ramp);
        if (!IsAvailable || !_api.TryGetDisplayId(deviceName, out uint displayId))
        {
            Log.Warn($"No NVIDIA display id for '{deviceName}'; gamma falls back to GDI.");
            return false;
        }

        return _api.SetGammaCorrection(displayId, ramp.ToNvidia());
    }

    public void RefreshDisplays()
    {
        if (IsAvailable)
        {
            _api.RefreshDisplays();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _api.Dispose();
    }
}
