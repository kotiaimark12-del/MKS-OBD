using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ObdScanner.Obd;

namespace ObdScanner;

public partial class MainWindow
{
    private Border CodeCard(string code)
    {
        var area = ZoneFor(code) switch
        {
            "Intake" => "Air intake / fuel mix", "Engine" => "Engine / ignition", "Trans" => "Transmission",
            "Cabin" => "Cabin", "Drive" => "Wheels / chassis", "Battery" => "Hybrid battery",
            "Exhaust" => "Exhaust / catalyst", "Tank" => "Fuel tank / vapour", _ => "Area not known"
        };
        var search = new Button { Content = "Search on Google", Classes = { "ghost" }, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        search.Click += (_, _) =>
        {
            var url = "https://www.google.com/search?q=" + Uri.EscapeDataString($"{code} car fault code meaning");
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { Log("Could not open the browser: " + ex.Message); }
        };
        var card = new StackPanel { Spacing = 6 };
        card.Children.Add(new TextBlock { Text = code, FontSize = 22, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#E5484D") });
        card.Children.Add(new TextBlock { Text = DtcInfo.Describe(code), FontSize = 15, TextWrapping = TextWrapping.Wrap });
        card.Children.Add(new TextBlock { Text = "Where to look: " + area, Opacity = 0.7 });
        card.Children.Add(search);
        return new Border { Classes = { "card" }, Padding = new Thickness(18), Margin = new Thickness(0, 0, 0, 10), Child = card };
    }
}
