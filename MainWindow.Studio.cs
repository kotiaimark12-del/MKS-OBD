using System.Text;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ObdScanner.Coding;
using ObdScanner.Obd;

namespace ObdScanner;

public partial class MainWindow
{
    private string _ident = "";
    private static string HistoryPath => Path.Combine(AppSettings.Folder, "coding_history.txt");
    private static readonly string[] Protected = { "airbag", "srs", "immobil", "odometer", "abs", "brake", "engine", "emission", "steering" };

    private async Task<string> ReadIdentity(IUdsClient elm, CodingModule m)
    {
        await elm.SelectModuleAsync(m.Request, m.Response);
        try
        {
            var parts = new List<string>();
            foreach (var (id, label) in new[] { (0x90, "VIN"), (0x87, "Part"), (0x89, "Software"), (0x91, "Hardware") })
            {
                string value = "not reported";
                try
                {
                    var r = await elm.UdsAsync(new byte[] { 0x22, 0xF1, (byte)id });
                    if (r.Length > 3 && r[0] == 0x62)
                        value = Encoding.ASCII.GetString(r, 3, r.Length - 3).Trim('\0', ' ');
                }
                catch (Exception ex) when (ex is IOException or TimeoutException) { }
                parts.Add($"{label}: {value};");
            }
            return string.Join(" ", parts);
        }
        finally { await elm.DeselectModuleAsync(); }
    }

    private async Task<bool> SafeToWrite(IUdsClient elm, CodingModule m)
    {
        if (Protected.Any(w => m.Name.Contains(w, StringComparison.OrdinalIgnoreCase)))
        { CodStatus.Text = "Blocked: this is a safety or protected module."; return false; }
        if (_ident.Contains("VIN: not reported") && _ident.Contains("Part: not reported"))
        { CodStatus.Text = "Blocked: the ECU could not be identified."; return false; }
        if (await ReadIdentity(elm, m) != _ident || !(await ReadCodingFromCar(elm, m)).SequenceEqual(_orig))
        { CodStatus.Text = "Blocked: the car or module changed. Read the coding again."; return false; }
        byte[]? v = null;
        try { v = await _client!.QueryAsync(0x01, 0x42); }
        catch (Exception ex) { Log("Voltage check: " + ex.Message); }
        if (v is not { Length: >= 2 } || (v[0] * 256 + v[1]) / 1000.0 < 12.0)
        { CodStatus.Text = "Blocked: battery voltage is below 12.0 V or could not be read."; return false; }
        return true;
    }

    private void LogCoding(CodingModule m, byte[] now, byte[] wanted, bool verified) =>
        File.AppendAllText(HistoryPath, $"{DateTime.Now:g} | {m.Name} | {_ident} | wrote {Convert.ToHexString(wanted)} | "
            + (verified ? "verified" : $"read back {Convert.ToHexString(now)}") + "\n");

    private void OnCodingHistory(object? sender, RoutedEventArgs e) =>
        CodStatus.Text = File.Exists(HistoryPath) ? File.ReadAllText(HistoryPath) : "No coding changes recorded yet.";

    // Loads a backup into the editor. Nothing is sent until Write to car is confirmed.
    private async void OnRestoreCoding(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        if (_orig.Length == 0 || Module is not { } m) { CodStatus.Text = "Read the coding first."; return; }
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose a coding backup" });
        if (files.Count == 0) return;
        await using var stream = await files[0].OpenReadAsync();
        using var reader = new StreamReader(stream);
        var lines = (await reader.ReadToEndAsync()).Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        if (lines.Length < 4 || lines[0] != m.Name || lines[1] != $"request {m.Request} response {m.Response} DID {m.Did}"
            || lines[3] != _ident || lines[2].Length != _orig.Length * 2)
        { CodStatus.Text = "That backup does not match this car and module."; return; }
        _coding = Convert.FromHexString(lines[2]);
        BuildBits();
        CodStatus.Text = "Backup loaded. Press Write to car to restore it.";
    });
}
