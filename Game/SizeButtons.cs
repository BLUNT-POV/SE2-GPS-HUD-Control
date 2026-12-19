using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Keen.Game2.Client.UI.MapScreen;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>The size buttons right of the GPS screen's title, above the search box: each steps 100, 75, 50 % and back.</summary>
internal static class SizeButtons
{
    private const string PanelName = "GPSControlSizeButtons";

    /// <summary>The map and the terminal each have a GPS screen, so each button exists more than once.</summary>
    public static void Add(GPSView view, string name, string tip, Feature feature, Func<int> get, Action<int> set)
    {
        if (view.Content is not Grid grid)
        {
            Log.Write($"{name} size button: GPS screen layout NOT as expected, no button.");
            return;
        }
        var panel = grid.Children.OfType<StackPanel>().FirstOrDefault(p => p.Name == PanelName);
        if (panel == null)
        {
            panel = new StackPanel
            {
                Name = PanelName,
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            Grid.SetRow(panel, 0);
            Grid.SetColumn(panel, 0);
            grid.Children.Add(panel);
        }
        if (panel.Children.Any(c => Equals(c.Tag, name)))
            return;
        var label = new TextBlock { Margin = new Thickness(8, 0), VerticalAlignment = VerticalAlignment.Center };
        var button = new Button { Content = label, Width = double.NaN, Tag = name };
        void Show() => label.Text = $"{name}: {get()}%";
        button.Classes.Add("GPSMarkerControl");   // the look of the list's own buttons
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => feature.Run(() =>
        {
            set(get() switch { 100 => 75, 75 => 50, _ => 100 });
            Show();
        });
        button.AttachedToVisualTree += (_, _) => feature.Run(() =>
        {
            if (button.TryFindResource("HighContrast", out var brush) && brush is IBrush text)
                label.Foreground = text;
            Show();
        });
        panel.Children.Insert(0, button);   // the Icons button comes first and keeps its place at the right
        Show();
        Log.Write($"{name} size button added.");
    }
}
