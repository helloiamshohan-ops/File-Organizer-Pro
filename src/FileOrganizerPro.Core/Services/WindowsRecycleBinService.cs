using System.Runtime.InteropServices;

namespace FileOrganizerPro.Core.Services;

public sealed class WindowsRecycleBinService
{
    private const int FO_DELETE = 0x0003;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_NOERRORUI = 0x0400;
    private const ushort FOF_SILENT = 0x0004;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCTW
    {
        public IntPtr hwnd;
        public int wFunc;
        public IntPtr pFrom;
        public IntPtr pTo;
        public ushort fFlags;
        public int fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public IntPtr lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int SHFileOperationW(ref SHFILEOPSTRUCTW lpFileOp);

    public bool IsAvailable => RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && RuntimeInformation.ProcessArchitecture == Architecture.X64;

    public bool TrySendToRecycleBin(string filePath, out string message)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            message = "No path provided.";
            return false;
        }

        if (!IsAvailable)
        {
            message = "Recycle Bin is only available on 64-bit Windows.";
            return false;
        }

        if (!File.Exists(filePath))
        {
            message = "File does not exist.";
            return false;
        }

        try
        {
            var fromPath = filePath + "\0\0"; // Double null-terminated for SHFileOperation
            var fileOp = new SHFILEOPSTRUCTW
            {
                hwnd = IntPtr.Zero,
                wFunc = FO_DELETE,
                pFrom = Marshal.StringToCoTaskMemUni(fromPath),
                pTo = IntPtr.Zero,
                fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT),
                fAnyOperationsAborted = 0,
                hNameMappings = IntPtr.Zero,
                lpszProgressTitle = IntPtr.Zero
            };

            try
            {
                var result = SHFileOperationW(ref fileOp);
                if (result == 0)
                {
                    message = "Sent to Recycle Bin.";
                    return true;
                }

                message = $"Recycle Bin operation returned code {result}.";
                return false;
            }
            finally
            {
                if (fileOp.pFrom != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(fileOp.pFrom);
                }
            }
        }
        catch (Exception ex)
        {
            message = $"Recycle Bin error: {ex.Message}";
            return false;
        }
    }
}
