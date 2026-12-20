using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace KenForge.Services;

internal class AppState
{
    public string? PrevPower { get; set; }
    public List<int> PrioPids { get; set; } = new();
    public string? Conf { get; set; }
    public string? ConfBackup { get; set; }
    public bool AutoPriority { get; set; }
    public bool Boosted { get; set; }
    public Dictionary<string, string> RegBackup { get; set; } = new();

    public static string Dir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KenForge");
    private static string FilePath => Path.Combine(Dir, "state.json");

    public static AppState Load()
    {
        try { return JsonSerializer.Deserialize<AppState>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
