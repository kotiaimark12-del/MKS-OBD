using System.Text.Json;

namespace ObdScanner;

public class AppSettings
{
    public string Theme { get; set; } = "Light";      // Dark | Light | System
    public string ColorStyle { get; set; } = "Turquoise";
    public string Accent { get; set; } = "#0C93A8";
    public string Units { get; set; } = "Metric";    // Metric | Imperial
    public string? HiddenGauges { get; set; } = "";   // comma-separated PID hex, e.g. "15,17"

    public static string Folder
    {
        get
        {
            var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ObdScanner");
            Directory.CreateDirectory(d);
            return d;
        }
    }
    private static string PathOnDisk => Path.Combine(Folder, "settings.json");

    public static AppSettings Load()
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(PathOnDisk)) ?? new(); }
        catch { return new(); }
    }
    public void Save()
    {
        try { File.WriteAllText(PathOnDisk, JsonSerializer.Serialize(this)); } catch { }
    }
}
