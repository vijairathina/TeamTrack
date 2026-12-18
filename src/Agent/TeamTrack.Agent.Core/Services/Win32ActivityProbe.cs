using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TeamTrack.Agent.Core.Services;

public interface ISystemActivityProbe
{
    (string ProcessName, string ExecutableName)? GetForegroundApplication();
    long GetIdleSeconds();
}

/// <summary>
/// Privacy-safe Windows API probe. Captures only foreground process/executable name
/// and system-wide inactivity duration via GetLastInputInfo.
/// Does NOT capture window titles, keystrokes, mouse coordinates, or screenshots.
/// </summary>
public sealed class Win32ActivityProbe : ISystemActivityProbe
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    public (string ProcessName, string ExecutableName)? GetForegroundApplication()
    {
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
            {
                return null;
            }

            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0)
            {
                return null;
            }

            using var proc = Process.GetProcessById((int)pid);
            var processName = proc.ProcessName;
            if (string.IsNullOrWhiteSpace(processName))
            {
                return null;
            }

            string exeName;
            try
            {
                exeName = Path.GetFileName(proc.MainModule?.FileName) ?? $"{processName}.exe";
            }
            catch
            {
                exeName = $"{processName}.exe";
            }

            return (processName, exeName);
        }
        catch
        {
            return null;
        }
    }

    public long GetIdleSeconds()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info))
        {
            return 0;
        }

        var tickCount = (uint)Environment.TickCount;
        var elapsedMs = tickCount >= info.dwTime
            ? tickCount - info.dwTime
            : uint.MaxValue - info.dwTime + tickCount;

        return (long)(elapsedMs / 1000);
    }
}
