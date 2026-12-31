using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using ObdScanner.Obd;

namespace ObdScanner;

// Hyundai/Kia BMS layout from community Torque PID lists:
// github.com/JejuSoul/OBD-PIDs-for-HKMC-EVs and github.com/Esprit1st/Hyundai-Ioniq-5-Torque-Pro-PIDs
public partial class MainWindow
{
    private async void OnEv(object? sender, RoutedEventArgs e)
    {
        CellPanel.Children.Clear();
        ClearReport();
        if (_client == null) { EvText.Text = "Connect first."; return; }
        if (_liveCts != null) { EvText.Text = "Stop live data first."; return; }
        EvBtn.IsEnabled = false;
        EvText.Text = "Reading…";
        await Run(async () =>
        {
            var lines = new List<string>();
            try
            {
                var d = await _client!.QueryAsync(0x01, 0x5B);
                if (d is { Length: > 0 })
                    _soc = d[0] * 100 / 255.0;
                if (d is { Length: > 0 })
                    lines.Add($"Hybrid battery level (standard PID 5B, not health): {d[0] * 100 / 255.0:0}%");
            }
            catch (Exception) { }

            var cells = new List<double>();
            bool toyota = EvCar.SelectedIndex is 2 or 3, camry = EvCar.SelectedIndex == 4;
            if (_client is IUdsClient cam && camry)
            {
                // Standard PID 9A from the hybrid computer: volts = raw / 64, amps = signed raw / 10.
                try
                {
                    await cam.SelectModuleAsync("7E2", "7EA");
                    var r = await cam.UdsAsync(new byte[] { 0x01, 0x9A });
                    if (r.Length >= 8 && r[0] == 0x41 && r[1] == 0x9A && (r[4] != 0 || r[5] != 0))
                    {
                        _volts = (r[4] * 256 + r[5]) / 64.0; _amps = (short)(r[6] * 256 + r[7]) / 10.0;
                        lines.Add($"Pack voltage: {(r[4] * 256 + r[5]) / 64.0:0.0} V");
                        lines.Add($"Pack current: {(short)(r[6] * 256 + r[7]) / 10.0:0.0} A");
                    }
                    else lines.Add("The car did not report pack voltage.");
                }
                catch (IOException ex) { Log("Camry read failed: " + ex.Message); lines.Add("Pack voltage was not available."); }
                catch (TimeoutException ex) { Log("Camry read failed: " + ex.Message); lines.Add("Pack voltage was not available."); }
                finally { await cam.DeselectModuleAsync(); }
            }
            else if (_client is IUdsClient prius && toyota)
            {
                // Gen 2 layout: community Torque list. Gen 3: github.com/OBDb/Toyota-Prius.
                bool gen2 = EvCar.SelectedIndex == 2;
                byte pid = gen2 ? (byte)0xCE : (byte)0x81;
                try
                {
                    await prius.SelectModuleAsync(gen2 ? "7E3" : "7E2", gen2 ? "7EB" : "7EA");
                    var r = await prius.UdsAsync(new byte[] { 0x21, pid });
                    int first = gen2 ? 5 : 2; // gen 2 has charge and current before the blocks
                    if (r.Length >= first + 28 && r[0] == 0x61 && r[1] == pid)
                        for (int i = 0; i < 14; i++)
                        {
                            int raw = r[first + i * 2] * 256 + r[first + i * 2 + 1];
                            cells.Add(gen2 ? raw / 100.0 - 327.68 : raw * 79.99 / 65535);
                        }
                }
                catch (IOException ex) { Log("Toyota read failed: " + ex.Message); }
                catch (TimeoutException ex) { Log("Toyota read failed: " + ex.Message); }
                finally { await prius.DeselectModuleAsync(); }
            }
            else if (_client is IUdsClient golf && EvCar.SelectedIndex == 1)
            {
                // e-Golf layout from github.com/cheshirekow/egolf-battery-report:
                // one DID per cell (1E40-1E97), volts = raw / 1000 + 1.
                try
                {
                    await golf.SelectModuleAsync("7E5", "7ED");
                    await golf.UdsAsync(new byte[] { 0x10, 0x03 });
                    for (int did = 0x1E40; did <= 0x1E97; did++)
                    {
                        var r = await golf.UdsAsync(new byte[] { 0x22, 0x1E, (byte)did });
                        if (r.Length < 5 || r[0] != 0x62 || r[2] != (byte)did) break;
                        double v = (r[3] * 256 + r[4]) / 1000.0 + 1.0;
                        if (v > 4.5) break;
                        cells.Add(v);
                    }
                }
                catch (IOException ex) { Log("e-Golf read stopped: " + ex.Message); }
                catch (TimeoutException ex) { Log("e-Golf read stopped: " + ex.Message); }
                finally
                {
                    try { await golf.UdsAsync(new byte[] { 0x10, 0x01 }); }
                    catch (Exception ex) { Log("Session reset: " + ex.Message); }
                    await golf.DeselectModuleAsync();
                }
            }
            else if (_client is IUdsClient uds)
            {
                try
                {
                    await uds.SelectModuleAsync("7E4", "7EC");

                    async Task<byte[]?> Read(byte did)
                    {
                        try
                        {
                            var r = await uds.UdsAsync(new byte[] { 0x22, 0x01, did });
                            return r.Length > 3 && r[0] == 0x62 && r[1] == 0x01 && r[2] == did ? r[3..] : null;
                        }
                        catch (IOException) { return null; }
                        catch (TimeoutException) { return null; }
                    }

                    if (await Read(0x05) is { Length: > 26 } h)
                    {
                        double soh = (h[25] * 256 + h[26]) / 10.0;
                        if (soh is > 0 and <= 100)
                            { _soh = soh; lines.Add($"State of health (reported by BMS): {soh:0.0}%"); }
                    }
                    // 32 cells per block, 20 mV per step, after a 4-byte mask.
                    foreach (byte did in new byte[] { 0x02, 0x03, 0x04, 0x0A, 0x0B, 0x0C })
                    {
                        // Stop at the first gap, so the cell numbers stay correct.
                        if (await Read(did) is not { Length: >= 36 } b) break;
                        cells.AddRange(b.Skip(4).Take(32).Where(x => x != 0xFF).Select(x => x / 50.0));
                    }
                }
                finally { await uds.DeselectModuleAsync(); }
                // Unused slots at the end of the last block read as zero.
                while (cells.Count > 0 && cells[^1] == 0) cells.RemoveAt(cells.Count - 1);
            }
            else lines.Add("Cell reading needs an ELM327 or J2534 adapter.");

            if (cells.Count > 0)
            {
                double min = cells.Min(), max = cells.Max(), mv = (max - min) * 1000;
                lines.Add($"{cells.Count} {(toyota ? "blocks" : "cells")} read. Lowest {min:0.00} V, highest {max:0.00} V, spread {mv:0} mV.");
                lines.Add("Compare the spread with the maker's limit for this car.");
                // Rule of thumb, not a maker limit: compare each cell with the middle value.
                double median = cells.OrderBy(v => v).ElementAt(cells.Count / 2);
                double limit = toyota ? 0.3 : 0.1, floor = toyota ? 10.0 : 2.5;
                var dead = new List<int>();
                var weak = new List<int>();
                for (int i = 0; i < cells.Count; i++)
                {
                    if (cells[i] < floor) dead.Add(i + 1);
                    else if (median - cells[i] > limit) weak.Add(i + 1);
                }
                string unit = toyota ? "blocks" : "cells";
                lines.Add($"Very low or possibly dead {unit}: {dead.Count}" + (dead.Count > 0 ? $" (#{string.Join(", #", dead)})" : ""));
                lines.Add($"Possibly weak {unit}: {weak.Count}" + (weak.Count > 0 ? $" (#{string.Join(", #", weak)})" : ""));
                lines.Add("A single reading cannot prove a cell is dead or healthy.");
                for (int i = 0; i < cells.Count; i++)
                {
                    var tint = cells[i] == min && max > min ? "#66E5484D" : cells[i] == max && max > min ? "#664C9DFF" : "#22A9C4E8";
                    CellPanel.Children.Add(new Border
                    {
                        Width = 76, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(6),
                        CornerRadius = new CornerRadius(10), Background = Brush.Parse(tint),
                        Child = new TextBlock { Text = $"#{i + 1}\n{cells[i]:0.00} V", TextAlignment = TextAlignment.Center }
                    });
                }
            }
            else if (camry) lines.Add("Block voltages and health are not available for this car yet.");
            else lines.Add("No cell data. Check the car selected above; other layouts are not supported.");
            try
            {
                var battery = (await _client!.ReadDtcsAsync()).Where(c => c.StartsWith("P0A") || (camry || toyota) && c.StartsWith("P30")).ToList();
                lines.Add(battery.Count == 0
                    ? "No hybrid battery codes returned by this check. Other computers may still hold codes."
                    : "Hybrid system codes found: " + string.Join(", ", battery) + ". Have them diagnosed.");
            }
            catch (Exception ex) { Log("Hybrid codes: " + ex.Message); lines.Add("Hybrid codes could not be read."); }
            _cells = cells; _quality = "live"; _car = (EvCar.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";
            UpdateTiles();
            EvText.Text = string.Join("\n", lines);
        });
        if (EvText.Text == "Reading…") EvText.Text = "Reading failed. See the Connection log.";
        EvBtn.IsEnabled = true;
    }
}
