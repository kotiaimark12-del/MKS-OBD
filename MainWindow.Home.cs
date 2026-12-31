using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ObdScanner;

public partial class MainWindow
{
    // A home tile presses the matching sidebar button.
    private void OnTile(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } && this.FindControl<Button>(name) is { } nav)
            nav.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
