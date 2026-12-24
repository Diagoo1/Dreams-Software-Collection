using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace Dreams.Controls
{
    /// <summary>How much of the screen is free above and under a field, for what opens from it.</summary>
    internal static class Under
    {
        /// <summary>In the units of the field itself. The task bar is not free; with several screens it is the one the field stands on.</summary>
        public static (double Above, double Below) Room(FrameworkElement field)
        {
            if (PresentationSource.FromVisual(field) == null || field.ActualHeight <= 0) return (0, double.PositiveInfinity);
            Point top = field.PointToScreen(new Point(0, 0)), bottom = field.PointToScreen(new Point(0, field.ActualHeight));
            var screen = new Info { Size = Marshal.SizeOf(typeof(Info)) };
            if (!GetMonitorInfo(MonitorFromPoint(new Pixel { X = (int)top.X, Y = (int)((top.Y + bottom.Y) / 2) }, 2), ref screen)) return (0, double.PositiveInfinity);
            double scale = (bottom.Y - top.Y) / field.ActualHeight;
            return (Math.Max(0, top.Y - screen.Work.Top) / scale, Math.Max(0, screen.Work.Bottom - bottom.Y) / scale);
        }

        [StructLayout(LayoutKind.Sequential)] private struct Pixel { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct Box { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct Info { public int Size; public Box Screen, Work; public int Flags; }
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Pixel at, int flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref Info info);
    }
}
