using System.Text.RegularExpressions;

namespace KenForge.Services;

internal static class BlueStacksConf
{
    public static string? Find()
    {
        string pd = Environment.GetEnvironmentVariable("ProgramData") ?? @"C:\ProgramData";
        if (!Directory.Exists(pd)) return null;
        foreach (var dir in Directory.GetDirectories(pd, "BlueStacks*"))
        {
            string f = Path.Combine(dir, "bluestacks.conf");
            if (File.Exists(f)) return f;
        }
        return null;
    }

    // Hanya mengubah key ".fps" yang sudah ada. Backup bertimestamp dibuat dulu.
    public static (string? backup, int count) SetFps(string path, int fps)
    {
        string text = File.ReadAllText(path);
        int count = 0;
        string updated = Regex.Replace(text, "(bst\\.instance\\.[^.\\r\\n=]+\\.fps=\")\\d+(\")", m =>
        {
            count++;
            return m.Groups[1].Value + fps + m.Groups[2].Value;
        });
        if (count == 0) return (null, 0);
        string backup = path + ".kenforge-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".bak";
        File.Copy(path, backup, true);
        File.WriteAllText(path, updated);
        return (backup, count);
    }
}
