using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Dreams.Controls
{
    /// <summary>The window Windows itself uses to choose a folder, with its places, its search and its address line. The old small tree is not used.</summary>
    internal static class FolderPicker
    {
        /// <summary>The chosen folder, or null.</summary>
        public static string Ask(IntPtr owner, string title, string start)
        {
            var dialog = (IFileDialog)new FileOpenDialog();
            try
            {
                dialog.GetOptions(out uint options);
                dialog.SetOptions(options | 0x20 | 0x40 | 0x800 | 0x8); // folders only, real ones that exist, and the current folder of the app stays
                dialog.SetTitle(title);
                var shell = typeof(IShellItem).GUID;
                if (Directory.Exists(start) && SHCreateItemFromParsingName(start, IntPtr.Zero, ref shell, out var from) == 0) dialog.SetFolder(from);
                int answer = dialog.Show(owner);
                if (answer == unchecked((int)0x800704C7)) return null; // cancelled
                Marshal.ThrowExceptionForHR(answer);
                dialog.GetResult(out var item);
                item.GetDisplayName(0x80058000, out string path);
                return path;
            }
            finally { Marshal.FinalReleaseComObject(dialog); }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid type, out IShellItem item);

        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
        private class FileOpenDialog { }

        // The order of the lines is the order Windows calls them by
        [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(uint count, IntPtr types);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetResult(out IShellItem item);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid type, out IntPtr result);
            void GetParent(out IShellItem item);
            void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }
    }
}
