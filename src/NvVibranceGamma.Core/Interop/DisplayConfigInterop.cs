using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NvVibranceGamma.Core.Displays;

namespace NvVibranceGamma.Core.Interop;

/// <summary>
/// Minimal DisplayConfig interop. Structs are handled as raw buffers with documented
/// offsets instead of mirrored C# structs, which keeps the layout immune to packing mistakes
/// (the API's unions and bitfields are otherwise easy to get wrong).
/// </summary>
[SupportedOSPlatform("windows")]
internal static class DisplayConfigInterop
{
    private const uint QdcOnlyActivePaths = 0x00000002;
    private const int GetSourceDeviceName = 1;
    private const int GetTargetName = 2;
    private const int GetAdvancedColorInfo = 9;

    private const int ErrorSuccess = 0;
    private const int ErrorInsufficientBuffer = 122;

    // Documented sizes on 64-bit Windows.
    private const int PathInfoSize = 72;
    private const int ModeInfoSize = 64;

    // DISPLAYCONFIG_PATH_SOURCE_INFO begins at offset 0, DISPLAYCONFIG_PATH_TARGET_INFO at 20.
    // Each starts with LUID adapterId (low/high), followed by UINT32 id.
    private const int SourceAdapterLow = 0;
    private const int SourceAdapterHigh = 4;
    private const int SourceId = 8;
    private const int TargetBase = 20;
    private const int TargetAdapterLow = TargetBase + 0;
    private const int TargetAdapterHigh = TargetBase + 4;
    private const int TargetId = TargetBase + 8;
    private const int SourceDeviceNameSize = 84;   // header(20) + WCHAR[32]
    private const int TargetDeviceNameSize = 420;   // header(20) + flags/ids(16) + WCHAR[64] + WCHAR[128]
    private const int AdvancedColorInfoSize = 32;   // header(20) + value(4) + encoding(4) + bits(4)

    private const int HeaderTypeOffset = 0;
    private const int HeaderSizeOffset = 4;
    private const int HeaderAdapterLowOffset = 8;
    private const int HeaderAdapterHighOffset = 12;
    private const int HeaderIdOffset = 16;

    private const int SourceNameOffset = 20;
    private const int TargetFriendlyNameOffset = 36;
    private const int TargetMonitorPathOffset = 164;
    private const int AdvancedColorValueOffset = 20;

    internal sealed record ActiveTarget(string GdiDeviceName, string FriendlyName, string MonitorPath, HdrState Hdr);

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        IntPtr pathArray,
        ref uint numModeInfoArrayElements,
        IntPtr modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(IntPtr deviceInfo);

    /// <summary>Enumerates active display targets and their advanced-color state.</summary>
    public static IReadOnlyList<ActiveTarget> QueryActiveTargets()
    {
        var results = new List<ActiveTarget>();

        int status = GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out uint pathCount, out uint modeCount);
        if (status != ErrorSuccess || pathCount == 0)
        {
            return results;
        }

        for (int attempt = 0; attempt < 2; attempt++)
        {
            IntPtr paths = IntPtr.Zero;
            IntPtr modes = IntPtr.Zero;
            try
            {
                paths = Marshal.AllocHGlobal(checked((int)pathCount * PathInfoSize));
                modes = Marshal.AllocHGlobal(checked((int)modeCount * ModeInfoSize));

                uint pathsIn = pathCount;
                uint modesIn = modeCount;
                status = QueryDisplayConfig(QdcOnlyActivePaths, ref pathsIn, paths, ref modesIn, modes, IntPtr.Zero);

                if (status == ErrorInsufficientBuffer && attempt == 0)
                {
                    GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out pathCount, out modeCount);
                    continue;
                }

                if (status != ErrorSuccess)
                {
                    return results;
                }

                for (int index = 0; index < pathsIn; index++)
                {
                    int pathOffset = index * PathInfoSize;
                    uint sourceAdapterLow = (uint)Marshal.ReadInt32(paths, pathOffset + SourceAdapterLow);
                    int sourceAdapterHigh = Marshal.ReadInt32(paths, pathOffset + SourceAdapterHigh);
                    uint sourceId = (uint)Marshal.ReadInt32(paths, pathOffset + SourceId);

                    uint targetAdapterLow = (uint)Marshal.ReadInt32(paths, pathOffset + TargetAdapterLow);
                    int targetAdapterHigh = Marshal.ReadInt32(paths, pathOffset + TargetAdapterHigh);
                    uint targetId = (uint)Marshal.ReadInt32(paths, pathOffset + TargetId);

                    string? gdiName = ReadDeviceInfoString(
                        GetSourceDeviceName,
                        SourceDeviceNameSize,
                        sourceAdapterLow,
                        sourceAdapterHigh,
                        sourceId,
                        SourceNameOffset,
                        32);

                    if (string.IsNullOrEmpty(gdiName))
                    {
                        continue;
                    }

                    string? friendlyName = ReadDeviceInfoString(
                        GetTargetName,
                        TargetDeviceNameSize,
                        targetAdapterLow,
                        targetAdapterHigh,
                        targetId,
                        TargetFriendlyNameOffset,
                        64);

                    string? monitorPath = ReadDeviceInfoString(
                        GetTargetName,
                        TargetDeviceNameSize,
                        targetAdapterLow,
                        targetAdapterHigh,
                        targetId,
                        TargetMonitorPathOffset,
                        128);

                    HdrState hdr = ReadAdvancedColor(targetAdapterLow, targetAdapterHigh, targetId);

                    results.Add(new ActiveTarget(
                        gdiName,
                        friendlyName ?? string.Empty,
                        monitorPath ?? string.Empty,
                        hdr));
                }

                return results;
            }
            finally
            {
                if (paths != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(paths);
                }

                if (modes != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(modes);
                }
            }
        }

        return results;
    }

    private static string? ReadDeviceInfoString(
        int infoType,
        int structSize,
        uint adapterLow,
        int adapterHigh,
        uint id,
        int stringOffset,
        int maxChars)
    {
        IntPtr buffer = IntPtr.Zero;
        try
        {
            buffer = AllocateHeader(infoType, structSize, adapterLow, adapterHigh, id);
            if (DisplayConfigGetDeviceInfo(buffer) != ErrorSuccess)
            {
                return null;
            }

            return Marshal.PtrToStringUni(buffer + stringOffset, maxChars)?.TrimEnd('\0');
        }
        finally
        {
            if (buffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    private static HdrState ReadAdvancedColor(uint adapterLow, int adapterHigh, uint id)
    {
        IntPtr buffer = IntPtr.Zero;
        try
        {
            buffer = AllocateHeader(GetAdvancedColorInfo, AdvancedColorInfoSize, adapterLow, adapterHigh, id);
            if (DisplayConfigGetDeviceInfo(buffer) != ErrorSuccess)
            {
                return HdrState.Unsupported;
            }

            return new HdrState((AdvancedColorFlags)Marshal.ReadInt32(buffer, AdvancedColorValueOffset));
        }
        finally
        {
            if (buffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    private static IntPtr AllocateHeader(int infoType, int structSize, uint adapterLow, int adapterHigh, uint id)
    {
        IntPtr buffer = Marshal.AllocHGlobal(structSize);
        Marshal.WriteInt32(buffer, HeaderTypeOffset, infoType);
        Marshal.WriteInt32(buffer, HeaderSizeOffset, structSize);
        Marshal.WriteInt32(buffer, HeaderAdapterLowOffset, (int)adapterLow);
        Marshal.WriteInt32(buffer, HeaderAdapterHighOffset, adapterHigh);
        Marshal.WriteInt32(buffer, HeaderIdOffset, (int)id);
        return buffer;
    }
}
