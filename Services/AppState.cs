using System.Text.Json;

namespace KenForge.Services;

internal class AppState
{
    public string? PrevPower { get; set; }
    public List<int> PrioPids { get; set; } = new();
    public string? Conf { get; set; }
    public string? ConfBackup { get; set; }

    private static string Dir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KenForge");
    private static string FilePath => Path.Combine(Dir, "state.json");

    public static AppState Load()
    {
        try { return JsonSerializer.Deserialize<AppState>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
