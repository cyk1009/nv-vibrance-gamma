using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NvVibranceGamma.Core.Interop;
using NvVibranceGamma.Core.Logging;

namespace NvVibranceGamma.Core.Platform;

/// <summary>
/// Classic Win32 open dialog. Used instead of the WinRT FileOpenPicker, which can throw
/// E_FAIL (0x80004005) in unpackaged WinUI apps and crash the process from an async handler.
/// </summary>
[SupportedOSPlatform("windows")]
public static class FileDialog
{
    public static string? PickExecutable(IntPtr ownerWindow, string title = "选择游戏可执行文件")
    {
        try
        {
            const int maxPath = 1024;
            IntPtr fileBuffer = Marshal.AllocHGlobal(maxPath * sizeof(char));
            try
            {
                Marshal.WriteInt16(fileBuffer, 0, 0);
                var dialog = new OpenFileName
                {
                    lStructSize = (uint)Marshal.SizeOf<OpenFileName>(),
                    hwndOwner = ownerWindow,
                    lpstrFilter = "可执行文件 (*.exe)\0*.exe\0所有文件 (*.*)\0*.*\0\0",
                    lpstrFile = fileBuffer,
                    nMaxFile = maxPath,
                    lpstrTitle = title,
                    lpstrDefExt = "exe",
                    Flags = 0x00001000 | 0x00000800 | 0x00000008 | 0x00080000, // FILEMUSTEXIST | PATHMUSTEXIST | NOCHANGEDIR | EXPLORER
                    nFilterIndex = 1,
                };

                return NativeMethods.GetOpenFileNameW(ref dialog)
                    ? Marshal.PtrToStringUni(fileBuffer)
                    : null;
            }
            finally
            {
                Marshal.FreeHGlobal(fileBuffer);
            }
        }
        catch (Exception exception)
        {
            Log.Error("Win32 file dialog failed.", exception);
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct OpenFileName
    {
        public uint lStructSize;
        public IntPtr hwndOwner;
        public IntPtr hInstance;
        public string? lpstrFilter;
        public string? lpstrCustomFilter;
        public uint nMaxCustFilter;
        public uint nFilterIndex;
        public IntPtr lpstrFile;
        public uint nMaxFile;
        public string? lpstrFileTitle;
        public uint nMaxFileTitle;
        public string? lpstrInitialDir;
        public string? lpstrTitle;
        public uint Flags;
        public ushort nFileOffset;
        public ushort nFileExtension;
        public string? lpstrDefExt;
        public IntPtr lCustData;
        public IntPtr lpfnHook;
        public string? lpTemplateName;
        public IntPtr pvReserved;
        public uint dwReserved;
        public uint FlagsEx;
    }
}
