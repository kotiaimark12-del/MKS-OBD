using Avalonia.Interactivity;
using ObdScanner.Obd;

namespace ObdScanner;

public partial class MainWindow
{
    // Standard PID 7F: lifetime run and idle seconds. Many cars do not report it.
    private async void OnHours(object? sender, RoutedEventArgs e) => await InfoRun(async () =>
    {
        var lines = new List<string>();
        if (_client is IUdsClient uds)
        {
            try
            {
                await uds.SelectModuleAsync("7E0", "7E8");
                var r = await uds.UdsAsync(new byte[] { 0x01, 0x7F });
                if (r.Length >= 11 && r[0] == 0x41 && r[1] == 0x7F)
                {
                    double Hours(int i) => (((uint)r[i] << 24) | ((uint)r[i + 1] << 16) | ((uint)r[i + 2] << 8) | r[i + 3]) / 3600.0;
                    bool hasRun = (r[2] & 1) != 0, hasIdle = (r[2] & 2) != 0;
                    if (hasRun) lines.Add($"Total engine hours: {Hours(3):0.0}");
                    if (hasIdle) lines.Add($"Idling: {Hours(7):0.0} hours");
                    if (hasRun && hasIdle && Hours(3) >= Hours(7))
                        lines.Add($"Running above idle (mostly driving): {Hours(3) - Hours(7):0.0} hours");
                }
            }
            catch (Exception ex) when (ex is IOException or TimeoutException) { Log("Engine hours: " + ex.Message); }
            finally { await uds.DeselectModuleAsync(); }
        }
        if (lines.Count == 0) lines.Add("Your car did not report total engine hours to this app.");

        var now = await _client!.QueryAsync(0x01, 0x1F);
        if (now is { Length: >= 2 })
            lines.Add($"Since this engine start: {(now[0] * 256 + now[1]) / 60} minutes");
        return string.Join("\n", lines);
    });
}
