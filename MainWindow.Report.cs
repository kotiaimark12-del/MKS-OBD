using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace ObdScanner;

// Ported from the MKS OBD EV & Hybrid Python module.
public partial class MainWindow
{
    private static readonly string[] Makes = { "Toyota", "Lexus", "Volkswagen", "Audi", "BMW", "Mercedes-Benz", "Tesla",
        "Hyundai", "Kia", "Honda", "Nissan", "Ford", "Chevrolet", "Volvo", "Porsche", "Other" };

    private List<double> _cells = new();
    private double? _soc, _soh, _volts, _amps;
    private string _quality = "unavailable", _car = "";

    private void ClearReport()
    {
        _cells = new(); _soc = _soh = _volts = _amps = null; _quality = "unavailable"; _car = "";
        UpdateTiles();
    }

    private void UpdateTiles()
    {
        TileSoc.Text = $"Charge\n{(_soc is { } c ? $"{c:0}%" : "--")}";
        TileSoh.Text = $"Health\n{(_soh is { } h ? $"{h:0.0}%" : "--")}";
        TileVolt.Text = $"Pack voltage\n{(_volts is { } v ? $"{v:0.0} V" : "--")}";
        TileSpread.Text = $"Spread\n{(_cells.Count > 0 ? $"{(_cells.Max() - _cells.Min()) * 1000:0} mV" : "--")}";
    }

    private void OnDemo(object? sender, RoutedEventArgs e)
    {
        if (!EvBtn.IsEnabled || !CarFileBtn.IsEnabled) return; // a real read is running
        ClearReport();
        _quality = "simulated"; _car = "Toyota demo hybrid";
        _soc = 64; _volts = 201.6; _amps = 3.2;
        _cells = new() { 7.61, 7.60, 7.62, 7.59, 7.61, 7.60 };
        CellPanel.Children.Clear();
        for (int i = 0; i < _cells.Count; i++)
            CellPanel.Children.Add(new TextBlock { Width = 90, Text = $"#{i + 1}  {_cells[i]:0.00} V" });
        EvText.Text = "SIMULATED DATA, not connected to a vehicle.\nCharge 64%, pack 201.6 V, 3.2 A, spread 30 mV. Sensors 27 and 28 °C.";
        UpdateTiles();
    }

    private List<object> Findings()
    {
        var list = new List<object>();
        void Add(string severity, string title, string detail) => list.Add(new { severity, title, detail });
        if (_soh == null) Add("info", "SOH unavailable", "No BMS value supplied. SOH is not guessed.");
        if (_soc == null) Add("info", "SOC unavailable", "No charge reading.");
        if (_cells.Count == 0) Add("info", "Cell data unavailable", "No cell or block voltages supplied.");
        else Add("info", "Voltage spread", $"{_cells.Max() - _cells.Min():0.000} V. Compare with the maker's limits.");
        if (_quality == "simulated") Add("info", "Temperature range", "27.0 to 28.0 °C (demo).");
        else Add("info", "Temperature unavailable", "No battery temperatures were read.");
        Add("info", "No BMS codes supplied", "Battery codes are not part of this report. This does not prove the battery fault-free.");
        if (_quality != "live") Add("warning", "Not live data", $"Data quality is {_quality}.");
        return list;
    }

    private async void OnExport(object? sender, RoutedEventArgs e)
    {
        if (_quality == "unavailable") { EvText.Text = "Read the battery or load demo data first."; return; }
        var report = new
        {
            report_type = "MKS OBD EV & Hybrid Battery Report",
            timestamp = DateTimeOffset.UtcNow,
            quality = _quality,
            manufacturer = _quality == "simulated" ? "Toyota" : MakeBox.SelectedItem as string,
            vehicle = _car,
            soc_pct = _soc, soh_pct = _soh, pack_voltage_v = _volts, pack_current_a = _amps,
            pack_power_kw = _volts * _amps / 1000,
            cell_or_block_voltages_v = _cells.ToArray(),
            temperatures_c = _quality == "simulated" ? new[] { 27.0, 28.0 } : Array.Empty<double>(),
            findings = Findings(),
            limitations = new[]
            {
                "Only data supplied by the vehicle is reported.",
                "No universal cell voltage or temperature pass/fail threshold is used.",
                "SOH is not inferred from SOC, voltage or temperature.",
                "Not a substitute for maker service procedures or qualified high-voltage inspection."
            }
        };
        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        await Run(async () =>
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            { Title = "Export battery report", SuggestedFileName = "battery-report.json", DefaultExtension = "json" });
            if (file == null) return;
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(json);
        });
    }
}
