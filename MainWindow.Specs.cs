using System.Text;
using System.Text.Json;
using Avalonia.Interactivity;
using ObdScanner.Obd;

namespace ObdScanner;

public partial class MainWindow
{
    private static readonly Dictionary<string, string> Wmi = new()
    {
        ["JTH"] = "Lexus", ["JT"] = "Toyota", ["4T"] = "Toyota", ["5T"] = "Toyota", ["JHM"] = "Honda", ["1HG"] = "Honda",
        ["JN"] = "Nissan", ["1N"] = "Nissan", ["WBA"] = "BMW", ["WDD"] = "Mercedes-Benz", ["WVW"] = "Volkswagen",
        ["WAU"] = "Audi", ["WP0"] = "Porsche", ["KMH"] = "Hyundai", ["KNA"] = "Kia", ["5YJ"] = "Tesla",
        ["1FA"] = "Ford", ["1G1"] = "Chevrolet", ["YV1"] = "Volvo"
    };

    private record PreScan(string Vin, DateTime Time, List<string> Codes);
    private static string PreScanPath => Path.Combine(AppSettings.Folder, "prescan.json");

    private async void OnSpecs(object? sender, RoutedEventArgs e) => await InfoRun(async () =>
    {
        var vin = await _client!.ReadVinAsync();
        var sb = new StringBuilder($"VIN: {vin ?? "not reported"}\n");
        if (vin is { Length: 17 })
        {
            var make = Wmi.FirstOrDefault(p => vin.StartsWith(p.Key)).Value;
            sb.AppendLine($"Make: {make ?? "not in the built-in list"}");
            // The year letter repeats every 30 years, so show the newest match up to next year.
            int i = "ABCDEFGHJKLMNPRSTVWXY123456789".IndexOf(vin[9]);
            if (i >= 0)
            {
                int year = 1980 + i;
                while (year + 30 <= DateTime.Now.Year + 1) year += 30;
                sb.AppendLine($"Likely model year: {year} (North American VIN rule)");
            }
        }
        if (_client is IUdsClient uds)
        {
            try
            {
                await uds.SelectModuleAsync("7E0", "7E8");
                foreach (var (pid, name) in new[] { ((byte)0x0A, "Engine computer"), ((byte)0x04, "Calibration ID") })
                {
                    try
                    {
                        var r = await uds.UdsAsync(new byte[] { 0x09, pid });
                        if (r.Length > 3 && r[0] == 0x49 && r[1] == pid)
                            sb.AppendLine($"{name}: {new string(r.Skip(3).Where(b => b is >= 32 and < 127).Select(b => (char)b).ToArray()).Trim()}");
                    }
                    catch (Exception ex) when (ex is IOException or TimeoutException) { sb.AppendLine($"{name}: not reported"); }
                }
            }
            finally { await uds.DeselectModuleAsync(); }
        }
        return sb.ToString();
    });

    // Before and after a repair: stored emissions-related codes only, not ABS or airbag.
    private async void OnPreScan(object? sender, RoutedEventArgs e) => await InfoRun(async () =>
    {
        var vin = await _client!.ReadVinAsync() ?? "";
        var codes = (await _client.ReadDtcsAsync()).ToList();
        File.WriteAllText(PreScanPath, JsonSerializer.Serialize(new PreScan(vin, DateTime.Now, codes)));
        return $"Pre-scan saved: {codes.Count} stored code(s). {string.Join(", ", codes)}";
    });

    private async void OnPostScan(object? sender, RoutedEventArgs e) => await InfoRun(async () =>
    {
        if (!File.Exists(PreScanPath)) return "Save a pre-scan first.";
        var before = JsonSerializer.Deserialize<PreScan>(File.ReadAllText(PreScanPath))!;
        var vin = await _client!.ReadVinAsync() ?? "";
        if (vin != before.Vin) return "The saved pre-scan is for a different vehicle.";
        var after = (await _client.ReadDtcsAsync()).ToList();
        string List(IEnumerable<string> c) => c.Any() ? string.Join(", ", c) : "none";
        return $"Pre-scan: {before.Time:g}{(vin == "" ? " (no VIN, check it is the same car)" : "")}\n"
             + $"No longer stored: {List(before.Codes.Except(after))}\n"
             + $"Still stored: {List(before.Codes.Intersect(after))}\n"
             + $"New: {List(after.Except(before.Codes))}\n"
             + "A missing code may only have been cleared. Drive the car and check readiness.";
    });
}
