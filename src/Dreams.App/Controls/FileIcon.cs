using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dreams.Controls
{
    /// <summary>A page that the menu can give more or less room.</summary>
    internal interface IPage { FrameworkElement Sheet { get; } }

    internal static class FileIcon
    {
        /// <summary>The icon of a program, or null. It may be called away from the window.</summary>
        public static ImageSource Of(string file, int index = 0)
        {
            if (!File.Exists(file) || ExtractIconEx(file, index, out IntPtr large, IntPtr.Zero, 1) == 0 || large == IntPtr.Zero) return null;
            try
            {
                var picture = Imaging.CreateBitmapSourceFromHIcon(large, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                picture.Freeze();
                return picture;
            }
            finally { DestroyIcon(large); }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern uint ExtractIconEx(string file, int index, out IntPtr large, IntPtr small, uint count);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    }
}
