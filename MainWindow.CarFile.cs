using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ObdScanner.Obd;

namespace ObdScanner;

// Loads a signal file from github.com/OBDb (signalsets/v3/default.json). Read services 21 and 22 only.
public partial class MainWindow
{
    private async void OnCarFile(object? sender, RoutedEventArgs e)
    {
        if (_client is not IUdsClient uds) { EvText.Text = "Connect an ELM327 or J2534 adapter first."; return; }
        if (_liveCts != null) { EvText.Text = "Stop live data first."; return; }
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose an OBDb JSON file" });
        if (files.Count == 0) return;
        await ReadSignalFile(uds, files[0].OpenReadAsync, _ => true);
    }

    // Built-in data: github.com/OBDb/Toyota-Camry-Hybrid (CC BY-SA 4.0), unmodified.
    private async void OnCamry(object? sender, RoutedEventArgs e)
    {
        if (_client is not IUdsClient uds) { EvText.Text = "Connect an ELM327 or J2534 adapter first."; return; }
        if (_liveCts != null) { EvText.Text = "Stop live data first."; return; }
        await ReadSignalFile(uds,
            () => Task.FromResult(Avalonia.Platform.AssetLoader.Open(new Uri("avares://ObdScanner/assets/camry-hybrid.json"))),
            c => c.GetProperty("hdr").GetString() == "7D2" && AppliesTo(c, 2025));
    }

    private static bool AppliesTo(JsonElement c, int year)
    {
        if (!c.TryGetProperty("filter", out var f)) return true;
        if (f.TryGetProperty("years", out var years) && years.EnumerateArray().Any(y => y.GetInt32() == year)) return true;
        bool hasFrom = f.TryGetProperty("from", out var from), hasTo = f.TryGetProperty("to", out var to);
        if (hasFrom && hasTo)
            return from.GetInt32() <= to.GetInt32()
                ? year >= from.GetInt32() && year <= to.GetInt32()
                : year >= from.GetInt32() || year <= to.GetInt32();
        return hasFrom ? year >= from.GetInt32() : hasTo && year <= to.GetInt32();
    }

    private async Task ReadSignalFile(IUdsClient uds, Func<Task<Stream>> open, Func<JsonElement, bool> wanted)
    {
        CarFileBtn.IsEnabled = EvBtn.IsEnabled = false;
        CellPanel.Children.Clear();
        ClearReport();
        EvText.Text = "Reading car file…";
        int shown = 0, silent = 0, skipped = 0;
        await Run(async () =>
        {
            await using var stream = await open();
            using var doc = await JsonDocument.ParseAsync(stream);
            foreach (var c in doc.RootElement.GetProperty("commands").EnumerateArray())
            {
                if (!ReferenceEquals(_client, uds)) break; // disconnected
                if (!wanted(c)) continue;
                var cmd = c.GetProperty("cmd").EnumerateObject().First();
                string hdr = c.GetProperty("hdr").GetString()!;
                // Extended and 29-bit addressing are not supported.
                if (cmd.Name is not ("21" or "22") || hdr.Length != 3 || c.TryGetProperty("eax", out _) || c.TryGetProperty("cea", out _))
                { skipped++; continue; }
                uint tx = Convert.ToUInt32(hdr, 16);
                uint rx = c.TryGetProperty("rax", out var rax) ? Convert.ToUInt32(rax.GetString(), 16) : tx + 8;
                if (tx == 0x7DF) tx = rx - 8;
                var request = Convert.FromHexString(cmd.Name + cmd.Value.GetString());
                byte[] reply;
                try
                {
                    await uds.SelectModuleAsync(tx.ToString("X3"), rx.ToString("X3"));
                    reply = await uds.UdsAsync(request, 2000);
                }
                catch (Exception ex) when (ex is IOException or TimeoutException) { silent++; continue; }
                if (reply.Length <= request.Length || reply[0] != request[0] + 0x40
                    || !reply.AsSpan(1, request.Length - 1).SequenceEqual(request.AsSpan(1))) { silent++; continue; }
                var data = reply[request.Length..];

                foreach (var s in c.GetProperty("signals").EnumerateArray())
                {
                    var f = s.GetProperty("fmt");
                    double Num(string key, double fallback) => f.TryGetProperty(key, out var v) ? v.GetDouble() : fallback;
                    int start = (int)Num("bix", 0), length = (int)Num("len", 0);
                    // Text, lookup tables and little-endian values are left out.
                    if (length is < 1 or > 32 || start < 0 || start + length > data.Length * 8
                        || f.TryGetProperty("map", out _) || f.TryGetProperty("blsb", out _)) continue;
                    long raw = 0;
                    for (int bit = start; bit < start + length; bit++)
                        raw = (raw << 1) | (long)((data[bit / 8] >> (7 - bit % 8)) & 1);
                    if (f.TryGetProperty("sign", out var sign) && sign.ValueKind == JsonValueKind.True && (raw & (1L << (length - 1))) != 0)
                        raw -= 1L << length;
                    double value = raw * Num("mul", 1) / Num("div", 1) + Num("add", 0);
                    if (value < Num("min", double.MinValue) || value > Num("max", double.MaxValue)) continue;
                    var unit = f.TryGetProperty("unit", out var u) ? u.GetString() : "";
                    CellPanel.Children.Add(new TextBlock
                    {
                        Width = 300, Margin = new Avalonia.Thickness(0, 0, 12, 6), TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                        Text = $"{s.GetProperty("name").GetString()}: {value:0.###} {unit}"
                    });
                    shown++;
                }
            }
            await uds.DeselectModuleAsync();
            EvText.Text = $"{shown} values read. {silent} requests got no usable answer, {skipped} not supported.";
        });
        if (EvText.Text == "Reading car file…") EvText.Text = "Could not read that file. See the Connection log.";
        CarFileBtn.IsEnabled = EvBtn.IsEnabled = true;
    }
}
