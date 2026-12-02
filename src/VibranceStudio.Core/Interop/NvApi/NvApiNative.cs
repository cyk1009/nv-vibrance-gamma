using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using VibranceStudio.Core.Logging;

namespace VibranceStudio.Core.Interop.NvApi;

/// <summary>
/// Dynamic NVAPI binding: <c>nvapi_QueryInterface</c> is resolved at runtime and every
/// function is addressed by its stable interface id. x64 only, no bundled native bridge.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class NvApiNative : IDisposable
{
    private const string LibraryName = "nvapi64.dll";
    private const string FallbackLibraryName = "nvapi.dll";

    private const uint IdInitialize = 0x0150E828;
    private const uint IdUnload = 0xD22BDD7E;
    private const uint IdEnumPhysicalGpus = 0xE5AC921F;
    private const uint IdGpuGetFullName = 0xCEEE8E9F;
    private const uint IdGetDisplayDriverVersion = 0xF951A4D1;
    private const uint IdSysGetDriverAndBranchVersion = 0x2926AAAD;
    private const uint IdEnumNvidiaDisplayHandle = 0x9ABDD40D;
    private const uint IdGetAssociatedNvidiaDisplayName = 0x22A78B05;
    private const uint IdGetDvcInfo = 0x4085DE45;
    private const uint IdGetDvcInfoEx = 0x0E45002D;
    private const uint IdSetDvcLevel = 0x172409B4;
    private const uint IdGpuGetConnectedDisplayIds = 0x0078DBA2;
    private const uint IdDispGetDisplayHandleFromDisplayId = 0x96437923;
    private const uint IdDispSetTargetGammaCorrection = 0x7082A053;

    private const int MaxPhysicalGpus = 64;

    private IntPtr _library;
    private QueryInterfaceDelegate? _queryInterface;

    private InitializeDelegate? _initialize;
    private UnloadDelegate? _unload;
    private EnumPhysicalGpusDelegate? _enumPhysicalGpus;
    private GpuGetFullNameDelegate? _gpuGetFullName;
    private GetDisplayDriverVersionDelegate? _getDisplayDriverVersion;
    private GetDriverAndBranchVersionDelegate? _getDriverAndBranchVersion;
    private EnumNvidiaDisplayHandleDelegate? _enumNvidiaDisplayHandle;
    private GetAssociatedNvidiaDisplayNameDelegate? _getAssociatedDisplayName;
    private GetDvcInfoDelegate? _getDvcInfo;
    private GetDvcInfoExDelegate? _getDvcInfoEx;
    private SetDvcLevelDelegate? _setDvcLevel;
    private GetConnectedDisplayIdsDelegate? _getConnectedDisplayIds;
    private GetDisplayHandleFromDisplayIdDelegate? _getDisplayHandleFromDisplayId;
    private SetTargetGammaCorrectionDelegate? _setTargetGammaCorrection;
    private IntPtr _gpuHandle;
    private readonly Dictionary<string, uint> _displayIds = new(StringComparer.OrdinalIgnoreCase);

    public bool IsInitialized { get; private set; }

    public string GpuName { get; private set; } = string.Empty;

    public string DriverVersion { get; private set; } = string.Empty;

    public List<NativeDisplay> Displays { get; } = new();

    public bool SupportsGammaCorrection => _setTargetGammaCorrection is not null && _getConnectedDisplayIds is not null;

    public int DisplayIdCount => _displayIds.Count;

    public bool TryGetDisplayId(string deviceName, out uint displayId)
    {
        displayId = 0;
        return !string.IsNullOrWhiteSpace(deviceName) && _displayIds.TryGetValue(deviceName, out displayId);
    }

    /// <summary>Writes a 3x1024 float gamma ramp through NvAPI_DISP_SetTargetGammaCorrection.</summary>
    public bool SetGammaCorrection(uint displayId, float[] ramp)
    {
        if (_setTargetGammaCorrection is null)
        {
            return false;
        }

        if (ramp is not { Length: 3072 })
        {
            throw new ArgumentException("Gamma ramp must contain 3x1024 floats.", nameof(ramp));
        }

        var correction = new NvGammaCorrectionEx
        {
            Version = (uint)Marshal.SizeOf<NvGammaCorrectionEx>() | (1u << 16),
            Ramp = ramp,
            Unknown = 1,
        };

        int status = _setTargetGammaCorrection(displayId, ref correction);
        if (status != 0)
        {
            Log.Warn($"NvAPI_DISP_SetTargetGammaCorrection failed for display 0x{displayId:X8}: {status}.");
            return false;
        }

        return true;
    }

    /// <summary>Re-enumerates displays without reloading nvapi64.dll.</summary>
    public void RefreshDisplays()
    {
        if (!IsInitialized)
        {
            return;
        }

        try
        {
            Displays.Clear();
            _displayIds.Clear();
            EnumerateDisplays();
            EnumerateDisplayIds();
            if (Displays.Count == 0)
            {
                Log.Warn("NVAPI display refresh returned no controllable displays.");
            }
        }
        catch (Exception exception)
        {
            Log.Warn("NVAPI display refresh failed.", exception);
        }
    }

    internal sealed record NativeDisplay(string DeviceName, IntPtr Handle, int MinLevel, int MaxLevel, int DefaultLevel);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr QueryInterfaceDelegate(uint interfaceId);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int InitializeDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int UnloadDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int EnumPhysicalGpusDelegate([Out] IntPtr[] handles, out uint count);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GpuGetFullNameDelegate(IntPtr gpu, [Out] byte[] name);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetDisplayDriverVersionDelegate(IntPtr display, ref NvDisplayDriverVersion version);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetDriverAndBranchVersionDelegate(out uint driverVersion, [Out] byte[] buildBranch);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int EnumNvidiaDisplayHandleDelegate(uint index, out IntPtr display);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetAssociatedNvidiaDisplayNameDelegate(IntPtr display, [Out] byte[] name);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetDvcInfoDelegate(IntPtr display, uint outputId, ref NvDvcInfo info);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetDvcInfoExDelegate(IntPtr display, uint outputId, ref NvDvcInfoEx info);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int SetDvcLevelDelegate(IntPtr display, uint outputId, int level);

    [StructLayout(LayoutKind.Sequential)]
    private struct NvDvcInfo
    {
        public uint Version;
        public int CurrentLevel;
        public int MinimumLevel;
        public int MaximumLevel;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NvDvcInfoEx
    {
        public uint Version;
        public int CurrentLevel;
        public int MinimumLevel;
        public int MaximumLevel;
        public int DefaultLevel;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct NvDisplayDriverVersion
    {
        public uint Version;
        public uint DriverVersion;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 40)]
        public string BuildBranch;
    }

    private static uint StructureVersion<T>()
        where T : struct => (uint)Marshal.SizeOf<T>() | (1u << 16);

    public bool TryInitialize(out string error)
    {
        error = string.Empty;

        if (!Environment.Is64BitProcess)
        {
            error = "NVAPI 后端要求 64 位进程。";
            return false;
        }

        try
        {
            _library = LoadLibrary(LibraryName);
            if (_library == IntPtr.Zero)
            {
                _library = LoadLibrary(FallbackLibraryName);
            }

            if (_library == IntPtr.Zero)
            {
                error = "找不到 nvapi64.dll，请确认已安装 NVIDIA 驱动。";
                return false;
            }

            IntPtr queryPtr = GetProcAddress(_library, "nvapi_QueryInterface");
            if (queryPtr == IntPtr.Zero)
            {
                error = "nvapi64.dll 缺少 nvapi_QueryInterface。";
                return false;
            }

            _queryInterface = Marshal.GetDelegateForFunctionPointer<QueryInterfaceDelegate>(queryPtr);
            if (!ResolveDelegates(out error))
            {
                return false;
            }

            int status = _initialize!();
            if (status != 0)
            {
                error = $"NvAPI_Initialize 返回 {status}。";
                return false;
            }

            if (!EnumerateGpu(out error))
            {
                return false;
            }

            EnumerateDisplays();
            EnumerateDisplayIds();
            if (Displays.Count == 0)
            {
                error = "没有可控制的 NVIDIA 显示器（笔记本或由核显驱动的屏幕可能不支持数字振动）。";
                return false;
            }

            ReadDriverVersion();
            IsInitialized = true;
            return true;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            error = exception.Message;
            Log.Error("NVAPI initialization failed.", exception);
            return false;
        }
    }

    public int GetCurrentLevel(IntPtr display)
    {
        var info = new NvDvcInfo { Version = StructureVersion<NvDvcInfo>() };
        int status = _getDvcInfo!(display, 0, ref info);
        return status == 0 ? info.CurrentLevel : -1;
    }

    /// <summary>Diagnostics for the vibrance probe command.</summary>
    public string DumpDvcInfo(IntPtr display)
    {
        var legacy = new NvDvcInfo { Version = StructureVersion<NvDvcInfo>() };
        int legacyStatus = _getDvcInfo!(display, 0, ref legacy);
        var extended = new NvDvcInfoEx { Version = StructureVersion<NvDvcInfoEx>() };
        int extendedStatus = _getDvcInfoEx!(display, 0, ref extended);
        return $"legacy(status {legacyStatus}): cur={legacy.CurrentLevel} min={legacy.MinimumLevel} max={legacy.MaximumLevel}; " +
               $"ex(status {extendedStatus}): cur={extended.CurrentLevel} min={extended.MinimumLevel} max={extended.MaximumLevel} def={extended.DefaultLevel}";
    }

    public bool SetLevel(IntPtr display, int level)
    {
        return _setDvcLevel!(display, 0, level) == 0;
    }

    private bool ResolveDelegates(out string error)
    {
        error = string.Empty;
        try
        {
            _initialize = GetDelegate<InitializeDelegate>(IdInitialize) ?? throw new EntryPointNotFoundException("NvAPI_Initialize");
            _unload = GetDelegate<UnloadDelegate>(IdUnload);
            _enumPhysicalGpus = GetDelegate<EnumPhysicalGpusDelegate>(IdEnumPhysicalGpus) ?? throw new EntryPointNotFoundException("NvAPI_EnumPhysicalGPUs");
            _gpuGetFullName = GetDelegate<GpuGetFullNameDelegate>(IdGpuGetFullName);
            _getDisplayDriverVersion = GetDelegate<GetDisplayDriverVersionDelegate>(IdGetDisplayDriverVersion);
            _getDriverAndBranchVersion = GetDelegate<GetDriverAndBranchVersionDelegate>(IdSysGetDriverAndBranchVersion);
            _enumNvidiaDisplayHandle = GetDelegate<EnumNvidiaDisplayHandleDelegate>(IdEnumNvidiaDisplayHandle) ?? throw new EntryPointNotFoundException("NvAPI_EnumNvidiaDisplayHandle");
            _getAssociatedDisplayName = GetDelegate<GetAssociatedNvidiaDisplayNameDelegate>(IdGetAssociatedNvidiaDisplayName);
            _getDvcInfo = GetDelegate<GetDvcInfoDelegate>(IdGetDvcInfo) ?? throw new EntryPointNotFoundException("NvAPI_DVC_GetDVCInfo");
            _getDvcInfoEx = GetDelegate<GetDvcInfoExDelegate>(IdGetDvcInfoEx) ?? throw new EntryPointNotFoundException("NvAPI_DVC_GetDVCInfoEx");
            _setDvcLevel = GetDelegate<SetDvcLevelDelegate>(IdSetDvcLevel) ?? throw new EntryPointNotFoundException("NvAPI_SetDVCLevel");
            _getConnectedDisplayIds = GetDelegate<GetConnectedDisplayIdsDelegate>(IdGpuGetConnectedDisplayIds);
            _getDisplayHandleFromDisplayId = GetDelegate<GetDisplayHandleFromDisplayIdDelegate>(IdDispGetDisplayHandleFromDisplayId);
            _setTargetGammaCorrection = GetDelegate<SetTargetGammaCorrectionDelegate>(IdDispSetTargetGammaCorrection);
            return true;
        }
        catch (EntryPointNotFoundException exception)
        {
            error = $"当前 NVIDIA 驱动不提供 {exception.Message}。";
            return false;
        }
    }

    private T? GetDelegate<T>(uint interfaceId)
        where T : Delegate
    {
        IntPtr pointer = _queryInterface!(interfaceId);
        return pointer == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(pointer);
    }

    private bool EnumerateGpu(out string error)
    {
        error = string.Empty;
        var handles = new IntPtr[MaxPhysicalGpus];
        int status = _enumPhysicalGpus!(handles, out uint count);
        if (status != 0 || count == 0)
        {
            error = $"枚举 NVIDIA GPU 失败（{status}）。";
            return false;
        }

        _gpuHandle = handles[0];

        if (_gpuGetFullName is not null)
        {
            var buffer = new byte[64];
            if (_gpuGetFullName(handles[0], buffer) == 0)
            {
                GpuName = ReadAnsi(buffer);
            }
        }

        return true;
    }

    private void EnumerateDisplays()
    {
        for (uint index = 0; index < MaxPhysicalGpus; index++)
        {
            if (_enumNvidiaDisplayHandle!(index, out IntPtr display) != 0)
            {
                break;
            }

            // The legacy DVC info call reports the real 0..63 level; the Ex variant reports
            // a percentage-style value on current drivers (observed 50..129), so ranges and
            // equality checks must use the legacy structure.
            var info = new NvDvcInfo { Version = StructureVersion<NvDvcInfo>() };
            if (_getDvcInfo!(display, 0, ref info) != 0)
            {
                continue;
            }

            var nameBuffer = new byte[64];
            string deviceName = _getAssociatedDisplayName is not null && _getAssociatedDisplayName(display, nameBuffer) == 0
                ? ReadAnsi(nameBuffer)
                : string.Empty;

            Displays.Add(new NativeDisplay(deviceName, display, info.MinimumLevel, info.MaximumLevel, 0));
        }
    }

    private void EnumerateDisplayIds()
    {
        if (_getConnectedDisplayIds is null || _getDisplayHandleFromDisplayId is null || _gpuHandle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            if (_getConnectedDisplayIds(_gpuHandle, null, out uint count, 0) != 0 || count == 0)
            {
                return;
            }

            var ids = new NvGpuDisplayIds[count];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i].Version = (uint)Marshal.SizeOf<NvGpuDisplayIds>() | (3u << 16);
            }

            uint capacity = count;
            if (_getConnectedDisplayIds(_gpuHandle, ids, out capacity, 0) != 0)
            {
                return;
            }

            for (int i = 0; i < capacity; i++)
            {
                if (_getDisplayHandleFromDisplayId(ids[i].DisplayId, out IntPtr handle) != 0)
                {
                    continue;
                }

                var nameBuffer = new byte[64];
                if (_getAssociatedDisplayName is not null && _getAssociatedDisplayName(handle, nameBuffer) == 0)
                {
                    string deviceName = ReadAnsi(nameBuffer);
                    if (deviceName.Length > 0)
                    {
                        _displayIds[deviceName] = ids[i].DisplayId;
                    }
                }
            }
        }
        catch (Exception exception)
        {
            Log.Warn("NVAPI display-id enumeration failed.", exception);
        }
    }

    private void ReadDriverVersion()
    {
        if (_getDriverAndBranchVersion is not null)
        {
            var branch = new byte[64];
            if (_getDriverAndBranchVersion(out uint driverVersion, branch) == 0 && driverVersion != 0)
            {
                DriverVersion = $"{driverVersion / 100}.{driverVersion % 100:00}";
                return;
            }
        }

        if (_getDisplayDriverVersion is null || Displays.Count == 0)
        {
            return;
        }

        var version = new NvDisplayDriverVersion
        {
            Version = (uint)Marshal.SizeOf<NvDisplayDriverVersion>(),
            BuildBranch = string.Empty,
        };

        if (_getDisplayDriverVersion(Displays[0].Handle, ref version) == 0)
        {
            DriverVersion = $"{version.DriverVersion / 100}.{version.DriverVersion % 100:00}";
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NvGpuDisplayIds
    {
        public uint Version;
        public int ConnectorType;
        public uint DisplayId;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NvGammaCorrectionEx
    {
        public uint Version;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3 * 1024)]
        public float[] Ramp;

        public uint Unknown;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetConnectedDisplayIdsDelegate(IntPtr gpu, [In, Out] NvGpuDisplayIds[]? ids, out uint count, uint flags);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetDisplayHandleFromDisplayIdDelegate(uint displayId, out IntPtr display);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int SetTargetGammaCorrectionDelegate(uint displayId, ref NvGammaCorrectionEx correction);

    private static string ReadAnsi(byte[] buffer)
    {
        int length = Array.IndexOf(buffer, (byte)0);
        if (length < 0)
        {
            length = buffer.Length;
        }

        return Encoding.ASCII.GetString(buffer, 0, length).Trim();
    }

    public void Dispose()
    {
        if (_library == IntPtr.Zero)
        {
            return;
        }

        try
        {
            _unload?.Invoke();
        }
        catch (Exception exception)
        {
            Log.Warn("NvAPI_Unload failed.", exception);
        }

        FreeLibrary(_library);
        _library = IntPtr.Zero;
        IsInitialized = false;
        Displays.Clear();
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibrary(string fileName);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr module, string procName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeLibrary(IntPtr module);
}
