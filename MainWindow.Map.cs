using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using ObdScanner.Obd;

namespace ObdScanner;

public partial class MainWindow
{
    // General area from the standard code group. Maker-specific codes are not placed.
    private static string? ZoneFor(string c)
    {
        if (c.StartsWith("C0")) return "Drive";
        if (c.StartsWith("B0")) return "Cabin";
        if (!c.StartsWith("P0") || c.Length < 5) return null;
        if (c.StartsWith("P042") || c.StartsWith("P043")) return "Exhaust";
        if (c.StartsWith("P044") || c.StartsWith("P045")) return "Tank";
        return c[2] switch
        {
            '1' or '2' => "Intake", '3' => "Engine", '7' or '8' or '9' => "Trans", 'A' => "Battery", _ => null
        };
    }

    private async void OnMap(object? sender, RoutedEventArgs e)
    {
        var zones = new Dictionary<string, Border>
        {
            ["Intake"] = ZoneIntake, ["Engine"] = ZoneEngine, ["Trans"] = ZoneTrans, ["Cabin"] = ZoneCabin,
            ["Drive"] = ZoneDrive, ["Battery"] = ZoneBattery, ["Exhaust"] = ZoneExhaust, ["Tank"] = ZoneTank
        };
        foreach (var z in zones.Values) z.Background = new SolidColorBrush(Color.Parse("#22808890"));
        if (_client == null) { MapText.Text = "Connect first."; return; }
        if (_liveCts != null) { MapText.Text = "Stop live data first."; return; }
        MapText.Text = "Reading…";
        await Run(async () =>
        {
            var lines = new List<string>();
            foreach (var c in await _client!.ReadDtcsAsync())
            {
                var zone = ZoneFor(c);
                if (zone != null) zones[zone].Background = new SolidColorBrush(Color.Parse("#99E5484D"));
                lines.Add($"{c}: {DtcInfo.Describe(c)}" + (zone == null ? " (area not known)" : ""));
            }
            MapText.Text = lines.Count == 0 ? "No stored engine codes." : string.Join("\n", lines);
        });
        if (MapText.Text == "Reading…") MapText.Text = "Could not read codes. See the Connection log.";
    }
}
