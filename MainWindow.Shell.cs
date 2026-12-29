using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ObdScanner;

public partial class MainWindow
{
    private readonly Dictionary<Button, string> _navText = new();
    private bool _folded;

    private void OnFold(object? sender, RoutedEventArgs e)
    {
        _folded = !_folded;
        Side.Width = _folded ? 66 : 220;
        SideStatus.IsVisible = !_folded;
        foreach (var t in NavStack.Children.OfType<TextBlock>()) t.IsVisible = !_folded;
        foreach (var b in NavStack.Children.OfType<Button>().Append(FoldBtn))
        {
            _navText.TryAdd(b, (string)b.Content!);
            var full = _navText[b];
            var parts = full.Split("   ", 2);
            b.Content = _folded ? parts[0] : full;
            ToolTip.SetTip(b, _folded ? parts[1] : null);
        }
    }
}

public partial class MainWindow
{
    private void OnWelcomeConnect(object? sender, RoutedEventArgs e) => Show(9);

    private void OnWelcomeReport(object? sender, RoutedEventArgs e)
    {
        Show(3);
        ReportBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
