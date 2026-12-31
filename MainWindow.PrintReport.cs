using System.Diagnostics;
using System.Net;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform;

namespace ObdScanner;

public partial class MainWindow
{
    private async void OnFaultReport(object? sender, RoutedEventArgs e)
    {
        NavInfo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await InfoRun(async () =>
        {
            static string H(string? s) => WebUtility.HtmlEncode(s ?? "");
            var vin = await _client!.ReadVinAsync();
            var make = vin == null ? null : Wmi.FirstOrDefault(p => vin.StartsWith(p.Key)).Value;

            var codes = new StringBuilder();
            async Task Codes(string status, byte mode)
            {
                try
                {
                    var list = await _client!.ReadDtcsAsync(default, mode);
                    foreach (var c in list)
                        codes.Append($"<tr><td><b>{H(c)}</b></td><td>{H(Obd.DtcInfo.Describe(c))}</td><td>{status}</td></tr>");
                    if (!list.Any()) codes.Append($"<tr><td>-</td><td>No codes returned</td><td>{status}</td></tr>");
                }
                catch (Exception ex) { Log($"{status} codes: {ex.Message}"); codes.Append($"<tr><td>-</td><td>Could not be read</td><td>{status}</td></tr>"); }
            }
            await Codes("Stored", 0x03);
            await Codes("Pending", 0x07);
            await Codes("Permanent", 0x0A);

            var data = new StringBuilder();
            async Task Row(string name, byte pid, int length, Func<byte[], string> value, string unit)
            {
                var text = "Not available";
                try
                {
                    var d = await _client!.QueryAsync(0x01, pid);
                    if (d != null && d.Length >= length) text = value(d);
                }
                catch (Exception ex) { Log($"{name}: {ex.Message}"); }
                data.Append($"<tr><td>{name}</td><td>{text}</td><td>{unit}</td></tr>");
            }
            await Row("Check engine light", 0x01, 1, d => (d[0] & 0x80) != 0 ? "On" : "Off", "");
            await Row("Battery / module voltage", 0x42, 2, d => $"{(d[0] * 256 + d[1]) / 1000.0:0.00}", "volts");
            await Row("Coolant temperature", 0x05, 1, d => $"{d[0] - 40}", "&deg;C");
            await Row("Fuel level", 0x2F, 1, d => $"{d[0] * 100 / 255.0:0}", "%");
            await Row("Distance since codes cleared", 0x31, 2, d => $"{d[0] * 256 + d[1]:N0}", "km");
            await Row("Odometer", 0xA6, 4, d => $"{(((uint)d[0] << 24) | ((uint)d[1] << 16) | ((uint)d[2] << 8) | d[3]) / 10.0:N1}", "km");

            var logo = new MemoryStream();
            using (var s = AssetLoader.Open(new Uri("avares://ObdScanner/assets/mks.png"))) s.CopyTo(logo);

            var html = "<!doctype html><meta charset=utf-8><title>Diagnostic report</title><style>"
                + "body{font:14px Arial;max-width:800px;margin:24px auto;color:#000}header{display:flex;justify-content:space-between;align-items:center}"
                + "h1{text-align:center;font-weight:400}h2{font-size:15px;text-align:center;border:1px solid #000;background:#eee;width:240px;margin:32px auto 14px;padding:6px}"
                + "table{width:100%;border-collapse:collapse}td,th{border:1px solid #000;padding:6px}</style>"
                + $"<header><div>VIN: {H(vin ?? "not reported")}<br>Manufacturer: {H(make ?? "not identified")}</div>"
                + $"<img height=90 alt=\"MKS OBD\" src=\"data:image/png;base64,{Convert.ToBase64String(logo.ToArray())}\">"
                + $"<div style=text-align:right>{DateTime.Now:D}<br>{DateTime.Now:t}</div></header><h1>DIAGNOSTIC REPORT</h1>"
                + $"<h2>Fault Codes</h2><table><tr><th>Code</th><th>Description</th><th>Status</th></tr>{codes}</table>"
                + $"<h2>Vehicle Key Data Points</h2><table><tr><th>Description</th><th>Value</th><th>Units</th></tr>{data}</table>"
                + "<p>Engine and emissions codes only. ABS, airbag and body systems are not included.</p>";

            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MKS OBD Reports");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"report-{DateTime.Now:yyyy-MM-dd-HHmmss}.html");
            await File.WriteAllTextAsync(path, html);
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { Log("Could not open the report: " + ex.Message); }
            return "Report saved to " + path;
        });
    }
}
