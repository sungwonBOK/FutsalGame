using System;
using System.Runtime.InteropServices;

/// <summary>윈도우의 파일 열기 창으로 사진 한 장의 경로를 고른다. 다른 운영체제에서는 쓸 수 없다.</summary>
internal static class WindowsImageDialog
{
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    public const bool Supported = true;

    private const int PathLength = 2048;
    private const int FileMustExist = 0x1000, PathMustExist = 0x800, KeepWorkingFolder = 0x8, HideReadOnly = 0x4;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenFileName
    {
        public int size;
        public IntPtr owner, instance;
        [MarshalAs(UnmanagedType.LPWStr)] public string filter;
        public IntPtr customFilter;
        public int customFilterLength, filterIndex;
        public IntPtr file;
        public int fileLength;
        public IntPtr fileTitle;
        public int fileTitleLength;
        public IntPtr initialFolder;
        [MarshalAs(UnmanagedType.LPWStr)] public string title;
        public int flags;
        public short fileOffset, extensionOffset;
        public IntPtr defaultExtension, customData, hook, templateName, reserved;
        public int reservedNumber, extendedFlags;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")]
    private static extern bool GetOpenFileName(ref OpenFileName dialog);

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    /// <summary>고른 파일의 경로. 취소하면 null.</summary>
    public static string Open(string title)
    {
        IntPtr path = Marshal.AllocHGlobal(PathLength * 2);
        try
        {
            Marshal.WriteInt16(path, 0);
            var dialog = new OpenFileName
            {
                size = Marshal.SizeOf<OpenFileName>(),
                owner = GetActiveWindow(),
                filter = "JPG, PNG\0*.jpg;*.jpeg;*.png\0",
                file = path,
                fileLength = PathLength,
                title = title,
                flags = FileMustExist | PathMustExist | KeepWorkingFolder | HideReadOnly
            };
            return GetOpenFileName(ref dialog) ? Marshal.PtrToStringUni(path) : null;
        }
        finally
        {
            Marshal.FreeHGlobal(path);
        }
    }
#else
    public const bool Supported = false;

    public static string Open(string title) => null;
#endif
}
