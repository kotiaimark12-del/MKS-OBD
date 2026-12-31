using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace ObdScanner;

public partial class MainWindow
{
    // Name, glow colour, accent. Classic keeps the built-in colours.
    private static readonly (string Name, string Glow, string Accent)[] ColorStyles =
    {
        ("Red", "#D62839", "#C62828"), ("Turquoise", "#14B8C4", "#0C93A8"), ("Warm", "#F2A65A", "#C96A2B"), ("Classic", "", "#4F5BE8"), ("Ocean", "#0EA5C6", "#0E8FB5"), ("Forest", "#22A06B", "#1F8A5C"),
        ("Sunset", "#F0703A", "#D9572B"), ("Purple", "#9B6BF2", "#7C4DDB"), ("Ruby", "#E0486A", "#C73357")
    };

    private void InitColorStyles()
    {
        StyleBox.ItemsSource = ColorStyles.Select(s => s.Name).ToArray();
        StyleBox.SelectedIndex = Math.Max(0, Array.FindIndex(ColorStyles, s => s.Name == _settings.ColorStyle));
        StyleBox.SelectionChanged += (_, _) =>
        {
            var s = ColorStyles[Math.Max(0, StyleBox.SelectedIndex)];
            _settings.ColorStyle = s.Name;
            _settings.Accent = s.Accent;
            ApplyAccent(); ApplyColorStyle(); _settings.Save();
        };
        ActualThemeVariantChanged += (_, _) => ApplyColorStyle();
        ApplyColorStyle();
    }

    private void ApplyColorStyle()
    {
        var res = Application.Current!.Resources;
        var style = ColorStyles.FirstOrDefault(s => s.Name == _settings.ColorStyle);
        if (string.IsNullOrEmpty(style.Glow))
        {
            res.Remove("AppBg"); res.Remove("NavActiveBg");
            return;
        }
        bool dark = ActualThemeVariant == ThemeVariant.Dark;
        var glow = Color.Parse(style.Glow);
        var baseColor = Color.Parse(dark ? "#EE14181F" : "#F4F3F5F9");
        Color Mix(double t) => Color.FromArgb(baseColor.A, (byte)(baseColor.R + (glow.R - baseColor.R) * t),
            (byte)(baseColor.G + (glow.G - baseColor.G) * t), (byte)(baseColor.B + (glow.B - baseColor.B) * t));
        res["AppBg"] = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Mix(dark ? 0.28 : 0.2), 0), new GradientStop(baseColor, 0.55), new GradientStop(Mix(0.14), 1) }
        };
        res["NavActiveBg"] = new SolidColorBrush(Color.FromArgb(56, glow.R, glow.G, glow.B));
    }
}
