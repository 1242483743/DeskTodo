using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace DesktopTodo
{
    internal static class WindowIcon
    {
        private const uint SetIcon = 0x80;
        private static readonly IntPtr Small = IntPtr.Zero;
        private static readonly IntPtr Large = new IntPtr(1);

        internal static void Attach(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            // Use the original Win32 ICO frames. Converting the HICON through
            // a WPF BitmapSource and back creates another alpha-resampling pass.
            IntPtr large, small;
            ExtractIconEx(Assembly.GetExecutingAssembly().Location, 0, out large, out small, 1);
            if (large == IntPtr.Zero && small == IntPtr.Zero) return;

            Action set = delegate
            {
                if (large != IntPtr.Zero) SetWindowIcon(hwnd, SetIcon, Large, large);
                if (small != IntPtr.Zero) SetWindowIcon(hwnd, SetIcon, Small, small);
            };
            set();
            window.DpiChanged += delegate { set(); };
            window.Closed += delegate
            {
                if (large != IntPtr.Zero) DestroyIcon(large);
                if (small != IntPtr.Zero && small != large) DestroyIcon(small);
            };
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "ExtractIconExW")]
        private static extern uint ExtractIconEx(string executable, int index, out IntPtr large, out IntPtr small, uint count);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SetWindowIcon(IntPtr hwnd, uint message, IntPtr kind, IntPtr icon);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);
    }
}
