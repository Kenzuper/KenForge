using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace KenForge.Services;

internal static class Emulators
{
    private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["HD-Player"] = "BlueStacks",
        ["dnplayer"] = "LDPlayer",
        ["MEmu"] = "MEmu",
        ["Nox"] = "NoxPlayer",
        ["AndroidEmulatorEx"] = "GameLoop",
        ["aow_exe"] = "GameLoop",
        ["MuMuPlayer"] = "MuMu Player",
        ["NemuPlayer"] = "MuMu Player",
        ["MSIAppPlayer"] = "MSI App Player",
    };

    public static bool IsEmulator(string processName) => Known.ContainsKey(processName);

    public static List<(Process Proc, string Name)> Find()
    {
        var list = new List<(Process, string)>();
        foreach (var p in Process.GetProcesses())
        {
            if (Known.TryGetValue(p.ProcessName, out var n)) list.Add((p, n));
            else p.Dispose();
        }
        return list;
    }
}
