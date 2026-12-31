using System.IO.Ports;
using System.Net.Http;
using System.Text.Json;
using Avalonia.Interactivity;
using ObdScanner.Obd;
using ObdScanner.Transport;

namespace ObdScanner;

public partial class MainWindow
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    private async void OnSmart(object? sender, RoutedEventArgs e)
    {
        if (_liveCts != null) { SmartStage.Text = "Stop live data first."; return; }
        SmartBtn.IsEnabled = false;
        SmartBar.IsVisible = true;
        CarCard.IsVisible = false;
        try
        {
            if (_client == null && !await FindAdapter())
            {
                SmartStage.Text = "No adapter found on the COM ports. For Wi-Fi, J2534 or K-line, connect on the Connection page first.";
                return;
            }
            SmartStage.Text = "Reading VIN…";
            string? vin = null;
            try { vin = await _client!.ReadVinAsync(); }
            catch (Exception ex) { Log("VIN: " + ex.Message); }
            if (vin is not { Length: 17 })
            {
                SmartStage.Text = "The car did not give a VIN. Check the ignition, or enter the details below.";
                ManualBox.IsExpanded = true;
                return;
            }

            SmartStage.Text = "Identifying manufacturer and model…";
            var info = new List<string> { $"VIN: {vin}", $"Connection: {_client!.Version}" };
            bool named = false;
            if (OnlineVin.IsChecked == true)
            {
                try
                {
                    var json = await Http.GetStringAsync($"https://vpic.nhtsa.dot.gov/api/vehicles/DecodeVinValues/{Uri.EscapeDataString(vin)}?format=json");
                    using var doc = JsonDocument.Parse(json);
                    var car = doc.RootElement.GetProperty("Results")[0];
                    foreach (var (key, label) in new[] { ("Make", "Manufacturer"), ("Model", "Model"), ("ModelYear", "Model year"),
                        ("Series", "Series"), ("DisplacementL", "Engine size (L)"), ("EngineCylinders", "Cylinders"),
                        ("EngineModel", "Engine code"), ("FuelTypePrimary", "Fuel") })
                    {
                        if (car.TryGetProperty(key, out var v) && v.GetString() is { Length: > 0 } value)
                        {
                            info.Add($"{label}: {value} (from VIN lookup)");
                            named |= key == "Model";
                        }
                    }
                }
                catch (Exception ex) { Log("VIN lookup: " + ex.Message); info.Add("Online VIN lookup failed."); }
            }
            var make = Wmi.FirstOrDefault(p => vin.StartsWith(p.Key)).Value;
            if (!named) info.Add($"Manufacturer: {make ?? "not identified"}. Model and engine not identified.");

            SmartStage.Text = "Detecting control modules…";
            if (_client is IUdsClient uds)
            {
                try
                {
                    for (uint i = 0; i < 8; i++)
                    {
                        try
                        {
                            await uds.SelectModuleAsync((0x7E0 + i).ToString("X3"), (0x7E8 + i).ToString("X3"));
                            var r = await uds.UdsAsync(new byte[] { 0x01, 0x00 }, 1000);
                            if (r.Length > 1 && r[0] == 0x41)
                                info.Add("● " + (i == 0 ? "Engine computer" : i == 1 ? "Transmission (usual address)" : $"Powertrain unit {0x7E0 + i:X3}") + " responded");
                        }
                        catch (Exception ex) when (ex is IOException or TimeoutException) { }
                    }
                }
                finally { await uds.DeselectModuleAsync(); }
            }
            info.Add("ABS, airbag, body and other systems were not checked here. Use Module scan.");
            CarText.Text = string.Join("\n", info);
            CarCard.IsVisible = true;
            SmartStage.Text = "Finished.";
        }
        catch (Exception ex) { Log("Intelligent Diagnosis: " + ex.Message); SmartStage.Text = "Stopped: " + ex.Message; }
        finally { SmartBar.IsVisible = false; SmartBtn.IsEnabled = true; }
    }

    // Tries an ELM327 on each COM port (USB or paired Bluetooth).
    private async Task<bool> FindAdapter()
    {
        foreach (var port in SerialPort.GetPortNames().Distinct())
            foreach (var baud in new[] { 38400, 115200 })
            {
                SmartStage.Text = $"Searching for adapter: {port} at {baud}…";
                try
                {
                    var t = new SerialTransport(port, baud);
                    _link = t;
                    await t.OpenAsync();
                    _client = new Elm327(t);
                    await _client.InitAsync();
                    SetStatus($"{_client.Version}\n{_client.Protocol}", true);
                    ConnectBtn.Content = "Disconnect";
                    LiveBtn.IsEnabled = DtcBtn.IsEnabled = ClearBtn.IsEnabled = VinBtn.IsEnabled = true;
                    return true;
                }
                catch (Exception ex)
                {
                    Log($"{port}: {ex.Message}");
                    await Disconnect();
                }
            }
        return false;
    }

    private void OnChangeCar(object? sender, RoutedEventArgs e)
    {
        CarCard.IsVisible = false;
        ManualBox.IsExpanded = true;
    }

    private void OnManualCar(object? sender, RoutedEventArgs e)
    {
        CarText.Text = $"ENTERED BY YOU, not detected\nVIN: {ManVin.Text}\nManufacturer: {ManMake.SelectedItem}\n"
            + $"Model: {ManModel.Text}\nYear: {ManYear.Text}\nEngine: {ManEngine.Text}";
        CarCard.IsVisible = true;
    }
}
