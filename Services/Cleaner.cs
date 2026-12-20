using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KenForge.Services;

internal static class Cleaner
{
    private static readonly EnumerationOptions Opt = new() { IgnoreInaccessible = true, RecurseSubdirectories = true };

    private static IEnumerable<string> Dirs()
    {
        var l = new List<string> { Path.GetTempPath() };
        var win = Environment.GetEnvironmentVariable("SystemRoot");
        if (!string.IsNullOrEmpty(win)) l.Add(Path.Combine(win, "Temp"));
        return l.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static long Scan()
    {
        long total = 0;
        foreach (var d in Dirs())
        {
            try
            {
                foreach (var f in new DirectoryInfo(d).EnumerateFiles("*", Opt))
                {
                    try { total += f.Length; } catch { }
                }
            }
            catch { }
        }
        return total;
    }

    public static long Clean()
    {
        long freed = 0;
        foreach (var d in Dirs())
        {
            try
            {
                foreach (var f in new DirectoryInfo(d).EnumerateFiles("*", Opt))
                {
                    try { long len = f.Length; f.Delete(); freed += len; } catch { }
                }
            }
            catch { }
        }
        return freed;
    }
}
