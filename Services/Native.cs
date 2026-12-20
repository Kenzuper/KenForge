using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace KenForge.Services;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile,
                     ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX s);

    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr h);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    public static (double usedGb, double totalGb, double percent) Memory()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        GlobalMemoryStatusEx(ref m);
        double total = m.ullTotalPhys / 1e9, avail = m.ullAvailPhys / 1e9;
        return (total - avail, total, m.dwMemoryLoad);
    }

    public static (int code, string output) Run(string file, string args)
    {
        try
        {
            var psi = new ProcessStartInfo(file, args)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = Process.Start(psi)!;
            string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit();
            return (p.ExitCode, o);
        }
        catch (Exception ex) { return (-1, ex.Message); }
    }

    public static string? ActivePowerGuid()
    {
        var (_, o) = Run("powercfg", "/getactivescheme");
        var m = Regex.Match(o, @"[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}");
        return m.Success ? m.Value.ToLowerInvariant() : null;
    }

    public static string ActivePlanName()
    {
        var (_, o) = Run("powercfg", "/getactivescheme");
        var m = Regex.Match(o, @"\(([^)]+)\)");
        return m.Success ? m.Groups[1].Value : "tidak diketahui";
    }

    public static bool IsAdmin()
    {
        try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
        catch { return false; }
    }

    public static bool Trim(Process p)
    {
        try { return EmptyWorkingSet(p.Handle); } catch { return false; }
    }

    public static void DarkTitleBar(IntPtr hwnd)
    {
        try
        {
            int one = 1, caption = 0x00140F0B, text = 0x00F3EDE6;
            DwmSetWindowAttribute(hwnd, 20, ref one, 4);
            DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
            DwmSetWindowAttribute(hwnd, 36, ref text, 4);
        }
        catch { }
    }

    public static string CpuName()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return (k?.GetValue("ProcessorNameString") as string)?.Trim() ?? "tidak diketahui";
        }
        catch { return "tidak diketahui"; }
    }

    public static string GpuNames()
    {
        var list = new List<string>();
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11cd-bfc1-08002be10318}");
            if (cls != null)
            {
                foreach (var n in cls.GetSubKeyNames())
                {
                    if (n.Length != 4 || !n.All(char.IsDigit)) continue;
                    try
                    {
                        using var k = cls.OpenSubKey(n);
                        var d = k?.GetValue("DriverDesc") as string;
                        if (!string.IsNullOrWhiteSpace(d) && !list.Contains(d)) list.Add(d);
                    }
                    catch { }
                }
            }
        }
        catch { }
        return list.Count > 0 ? string.Join("  /  ", list) : "tidak diketahui";
    }
}
