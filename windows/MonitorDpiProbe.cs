// Windows-only QUALIFICATION helper. Does not ship with the Designer or change DPI settings.
// Enumerates native Windows monitors independently of Avalonia.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace VisualReports.Qualification
{
    public sealed class MonitorDpiReading
    {
        public MonitorDpiReading() { Name = ""; Position = ""; }
        public string Name { get; set; }
        public uint EffectiveDpiX { get; set; }
        public uint EffectiveDpiY { get; set; }
        public double EffectiveScale { get { return Math.Round(EffectiveDpiX / 96.0, 3); } }
        public int PreferredScalePercent { get; set; }
        public string Position { get; set; }
    }

    public static class MonitorDpiProbe
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MonitorInfo
        {
            public int Size;
            public Rect Monitor;
            public Rect Work;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string Device;
        }

        private delegate bool MonitorEnum(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr state);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnum callback, IntPtr state);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("shcore.dll")]
        private static extern int GetScaleFactorForMonitor(IntPtr monitor, out int scaleFactor);

        public static MonitorDpiReading[] ReadAll()
        {
            // Per-Monitor V2 is a temporary awareness context on THIS diagnostic thread.
            // Restore it in finally; never change the user's system DPI configuration.
            IntPtr previous = SetThreadDpiAwarenessContext(new IntPtr(-4));
            if (previous == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot establish a DPI-aware Windows monitor probe.");
            try
            {
                var results = new List<MonitorDpiReading>();
                MonitorEnum callback = delegate(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr state)
                {
                    var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)), Device = "" };
                    if (!GetMonitorInfo(monitor, ref info))
                        throw new Win32Exception(Marshal.GetLastWin32Error(), "GetMonitorInfo failed.");
                    uint x, y;
                    int hr = GetDpiForMonitor(monitor, 0, out x, out y); // MDT_EFFECTIVE_DPI
                    if (hr != 0)
                        throw new COMException("GetDpiForMonitor failed.", hr);
                    int preferredScale = 0;
                    // Windows recommended scale is informational; effective DPI is the test baseline.
                    if (GetScaleFactorForMonitor(monitor, out preferredScale) != 0)
                        preferredScale = 0;
                    results.Add(new MonitorDpiReading
                    {
                        Name = info.Device,
                        EffectiveDpiX = x,
                        EffectiveDpiY = y,
                        PreferredScalePercent = preferredScale,
                        Position = string.Format("({0},{1})", info.Monitor.Left, info.Monitor.Top)
                    });
                    return true;
                };
                if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "EnumDisplayMonitors failed.");
                if (results.Count == 0)
                    throw new InvalidOperationException("Windows returned no active display monitors.");
                return results.ToArray();
            }
            finally
            {
                SetThreadDpiAwarenessContext(previous);
            }
        }
    }
}
