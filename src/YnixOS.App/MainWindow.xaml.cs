using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using YnixOS.Engine;

namespace YnixOS.App;
public partial class MainWindow : Window
{
    public MainWindow()
    {
        Title = "YnixOS Builder"; Width = 1050; Height = 720; MinWidth = 820; MinHeight = 560; Background = new SolidColorBrush(Color.FromRgb(16, 19, 25)); Foreground = Brushes.White;
        var root = new DockPanel { Margin = new Thickness(28) };
        var title = new TextBlock { Text = "YnixOS Builder", FontSize = 30, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 10) };
        var subtitle = new TextBlock { Text = "Windows image engineering · safe by design", FontSize = 14, Foreground = new SolidColorBrush(Color.FromRgb(112, 195, 230)), Margin = new Thickness(0, 0, 0, 22) };
        var top = new StackPanel(); top.Children.Add(title); top.Children.Add(subtitle); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
        var status = new TextBlock { Text = string.Join(Environment.NewLine, ToolDetector.Detect().Select(t => $"{t.Name}: {(t.Available ? "detected" : "not detected — see requirements")}")), Foreground = new SolidColorBrush(Color.FromRgb(190, 201, 215)), FontSize = 15, Margin = new Thickness(18) };
        var card = new Border { Background = new SolidColorBrush(Color.FromRgb(26, 31, 40)), BorderBrush = new SolidColorBrush(Color.FromRgb(40, 55, 70)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(16), Child = status };
        var note = new TextBlock { Text = "Foundation build: tool detection is available. ISO extraction, image mounting, customization and ISO generation are not implemented yet; use the CLI for profile validation and safe dry-run planning.", TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(190, 201, 215)), Margin = new Thickness(0, 18, 0, 0), FontSize = 14 };
        var body = new StackPanel(); body.Children.Add(card); body.Children.Add(note); root.Children.Add(body); Content = root;
    }
}
