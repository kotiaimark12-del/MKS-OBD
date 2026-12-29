using System.Numerics;
using Avalonia.Interactivity;
using ObdScanner.Obd;

namespace ObdScanner;

// One-button health check, modelled on the feature in Caruspex (MIT).
public partial class MainWindow
{
    private async void OnHealth(object? sender, RoutedEventArgs e)
    {
        if (_client == null) { HealthText.Text = "Connect first."; return; }
        if (_liveCts != null) { HealthText.Text = "Stop live data first."; return; }
        HealthBtn.IsEnabled = false;
        ScoreG.Value = 0;
        HealthText.Text = "Checking…";
        await Run(async () =>
        {
            var now = new List<string>();
            var soon = new List<string>();
            var later = new List<string>();
            var skipped = new List<string>();
            int lost = 0;

            async Task<byte[]?> Read(byte pid, string name, int length = 1)
            {
                try
                {
                    var d = await _client!.QueryAsync(0x01, pid);
                    if (d != null && d.Length >= length) return d;
                }
                catch (Exception) { }
                skipped.Add(name);
                return null;
            }

            var stored = await _client!.ReadDtcsAsync();
            foreach (var c in stored)
                (c.StartsWith("P030") ? now : soon).Add($"{c}: {DtcInfo.Describe(c)}");
            lost += Math.Min(stored.Count * 15, 45);

            try
            {
                var pending = await _client!.ReadDtcsAsync(default, 0x07);
                foreach (var c in pending) later.Add($"Pending {c}: {DtcInfo.Describe(c)}");
                lost += Math.Min(pending.Count * 7, 21);
            }
            catch (Exception) { skipped.Add("Pending codes"); }

            if (await Read(0x01, "Warning light and readiness", 4) is { } r)
            {
                if ((r[0] & 0x80) != 0) { lost += 15; soon.Add("Check-engine light is on"); }
                int open = BitOperations.PopCount((uint)(r[1] & (r[1] >> 4) & 7))
                         + BitOperations.PopCount((uint)(r[2] & r[3]));
                if (open > 0) { lost += open * 3; later.Add($"{open} readiness monitor(s) not finished"); }
            }
            if (await Read(0x05, "Coolant temperature") is { } t && t[0] - 40 > 110)
            {
                lost += 25;
                now.Add($"Coolant is very hot ({t[0] - 40} °C). Stop safely and let the engine cool.");
            }
            if (await Read(0x07, "Fuel trim") is { } f && Math.Abs((f[0] - 128) / 1.28) > 10)
            {
                lost += 10;
                soon.Add($"Fuel mixture correction is high ({(f[0] - 128) / 1.28:0}%)");
            }
            var rpm = await Read(0x0C, "Engine speed", 2);
            var volt = await Read(0x42, "Module voltage", 2);
            if (volt != null && rpm != null && rpm[0] + rpm[1] > 0)
            {
                double v = (volt[0] * 256 + volt[1]) / 1000.0;
                if (v < 13.2 || v > 14.9) { lost += 10; soon.Add($"Charging voltage is {v:0.0} V with the engine running"); }
            }
            else if (volt != null) skipped.Add("Charging voltage (engine not running)");

            ScoreG.Value = Math.Max(0, 100 - lost);
            string Part(string title, List<string> items) =>
                items.Count == 0 ? "" : $"{title}\n• {string.Join("\n• ", items)}\n\n";
            var text = Part("Stop now", now) + Part("See a workshop soon", soon)
                     + Part("Can wait", later) + Part("Not checked", skipped);
            HealthText.Text = (now.Count + soon.Count + later.Count == 0
                ? "No problems found in the checks that ran.\n\n" : "") + text;
        });
        if (HealthText.Text == "Checking…") HealthText.Text = "The check did not finish. See the Connection log.";
        HealthBtn.IsEnabled = true;
    }
}
