using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using NvVibranceGamma.Core.Interop;

namespace NvVibranceGamma.Core.Monitoring;

public sealed record ProcessInfo(uint ProcessId, string ProcessName, string ExecutablePath, string WindowTitle = "")
{
    public bool HasPath => !string.IsNullOrEmpty(ExecutablePath);
}

/// <summary>Win32 process helpers used by the foreground watcher and the "running apps" picker.</summary>
[SupportedOSPlatform("windows")]
public static class ProcessQuery
{
    private const uint ProcessQueryLimitedInformation = 0x1000;

    public static IntPtr GetForegroundWindow() => NativeMethods.GetForegroundWindow();

    public static ProcessInfo FromWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return new ProcessInfo(0, string.Empty, string.Empty);
        }

        NativeMethods.GetWindowThreadProcessId(hwnd, out uint processId);
        ProcessInfo info = FromProcessId(processId);
        return info with { WindowTitle = GetWindowTitle(hwnd) };
    }

    public static ProcessInfo FromProcessId(uint processId)
    {
        string path = GetExecutablePath(processId);
        string name = path.Length > 0
            ? Path.GetFileNameWithoutExtension(path)
            : GetProcessName(processId);
        return new ProcessInfo(processId, name, path);
    }

    /// <summary>Processes that expose a readable image path, de-duplicated and sorted.</summary>
    public static IReadOnlyList<ProcessInfo> EnumerateProcesses()
    {
        var result = new Dictionary<string, ProcessInfo>(StringComparer.OrdinalIgnoreCase);

        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    string path = GetExecutablePath((uint)process.Id);
                    if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    {
                        continue;
                    }

                    string name = Path.GetFileNameWithoutExtension(path);
                    result[path] = new ProcessInfo((uint)process.Id, name, path);
                }
                catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or NotSupportedException)
                {
                    // Process exited between enumeration and inspection.
                }
            }
        }

        return result.Values.OrderBy(info => info.ProcessName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string GetWindowTitle(IntPtr hwnd)
    {
        try
        {
            int length = NativeMethods.GetWindowTextLengthW(hwnd);
            if (length <= 0)
            {
                return string.Empty;
            }

            var buffer = new StringBuilder(length + 1);
            return NativeMethods.GetWindowTextW(hwnd, buffer, buffer.Capacity) > 0 ? buffer.ToString() : string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    public static string GetExecutablePath(uint processId)
    {
        if (processId == 0)
        {
            return string.Empty;
        }

        IntPtr handle = NativeMethods.OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (handle == IntPtr.Zero)
        {
            return string.Empty;
        }

        try
        {
            var buffer = new StringBuilder(1024);
            uint size = (uint)buffer.Capacity;
            return NativeMethods.QueryFullProcessImageNameW(handle, 0, buffer, ref size)
                ? buffer.ToString()
                : string.Empty;
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }

    private static string GetProcessName(uint processId)
    {
        try
        {
            using Process process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return string.Empty;
        }
    }
}
