using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Keen.Game2.Client.UI.MapScreen;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// NEXT 2 (user 2026-12-21): the game's own windows follow the HUD size. At 75 / 50 % each window is drawn smaller
/// around the middle of the screen (option 1), and (user 12-21, 2nd step) the window is made TALLER so its bottom line
/// and control hints sit about where they are at 100 %: the top stays where the shrink puts it, the width stays, the
/// lists and grids that stretch get more rows. 100 % = the game's own size.
/// All the tabs (Character, Grid, Build, Contracts, Trade, Map) live in one TerminalScreen whose content is one
/// full-screen grid with a fixed 1920 x 1080 middle cell: that grid is scaled around the screen centre, and its middle
/// row is made taller. The map tab's own layer sits in the same grid (first child, full span): its markers and popups
/// are placed on the planets the engine draws, so it is kept at screen size and scaled back by 1 / size; inside it only
/// the middle panel grid (colonization panel, Fast Travel) shrinks.
/// </summary>
internal static class WindowSize
{
    private const double GameRow = 1080;

    // UI thread only. Power +1 = shrink by the HUD size, -1 = undo it (the map layer inside the scaled grid).
    private static readonly List<(WeakReference<Control> Control, int Power)> Pieces = new();
    private static readonly HashSet<string> Logged = new();
    private static WeakReference<Grid>? _root;
    private static WeakReference<Control>? _mapLayer;
    private static string _lastRows = "";

    /// <summary>Postfix on TerminalScreen.InitializeComponent (the screen is built once and reused).</summary>
    public static void TerminalPostfix(ContentControl __instance)
    {
        if (__instance.Content is not Grid root)
        {
            Add(null, 1, "game windows (terminal)");
            return;
        }
        Add(root, 1, "game windows (terminal)");
        var mapLayer = root.Children.OfType<ContentControl>()
            .FirstOrDefault(c => Grid.GetColumnSpan(c) == 3 && Grid.GetRowSpan(c) == 3 && c.ZIndex == 100);
        Add(mapLayer, -1, "map layer (kept at game size)");
        if (root.RowDefinitions.Count != 3 || root.RowDefinitions[1].Height != new GridLength(GameRow, GridUnitType.Pixel))
        {
            Log.Write("Window size: terminal rows are not the known 1080 px middle row; window keeps its height.");
            return;
        }
        _root = new WeakReference<Grid>(root);
        _mapLayer = mapLayer == null ? null : new WeakReference<Control>(mapLayer);
        // The screen height is known once it is on screen; the screen is reused, so every time it opens.
        root.AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => Hooks.Hud.Run(SetRows), DispatcherPriority.Background);
    }

    /// <summary>Postfix on MapOverlayView.InitializeComponent (built anew each time the map tab opens).</summary>
    public static void MapOverlayPostfix(MapOverlayView __instance)
    {
        var middle = (__instance.Content as Grid)?.Children.OfType<Grid>()
            .FirstOrDefault(g => Grid.GetRow(g) == 1 && Grid.GetColumn(g) == 1);
        Add(middle, 1, "map middle panels");
    }

    // User 12-21: boxes the game gives a fixed height do not stretch with the taller window, so each known one grows by
    // exactly the window's extra height (0 at 100 %): GPS list box 625 + its tree 625, blueprint browser 590.
    private static double _extra;
    private static readonly List<(WeakReference<Control> Control, AvaloniaProperty<double> Property, double Game)> FixedBoxes = new();

    /// <summary>Postfix on GPSView.InitializeComponent.</summary>
    public static void GpsViewPostfix(GPSView __instance)
    {
        var parts = __instance.GetLogicalDescendants().OfType<Control>().ToList();
        var frame = parts.FirstOrDefault(c => c.GetType().Name == "BeveledBorder" && c.Height == 625);
        var list = parts.FirstOrDefault(c => c.GetType().Name == "AdvancedTreeView" && c.MaxHeight == 625);
        Grow(frame, Layoutable.HeightProperty, 625, "GPS list box");
        Grow(list, Layoutable.MaxHeightProperty, 625, "GPS list");
        if (frame != null && list != null)
            FitInFrame(list, frame);
    }

    private static string _lastFit = "";

    /// <summary>User 2026-12-22: the GPS list and its scroll bar ran past the bottom of the frame. The game lays the list
    /// over the frame (both in the same grid row, not one inside the other) and lets it get as tall as the frame, with a
    /// margin on top of that. So: same top edge, and the frame's height less the list's own margins, at every HUD size.</summary>
    private static void FitInFrame(Control list, Control frame)
    {
        void Fit()
        {
            double height = Math.Max(0, frame.Height - list.Margin.Top - list.Margin.Bottom);
            if (list.Height != height)
                list.Height = height;
        }
        list.VerticalAlignment = VerticalAlignment.Top;   // stretched but limited in height, it would be centred in the row
        Fit();
        frame.PropertyChanged += (_, e) =>
        {
            if (e.Property == Layoutable.HeightProperty)
                Hooks.Hud.Run(Fit);
        };
        list.PropertyChanged += (_, e) =>
        {
            if (e.Property == Layoutable.MarginProperty)
                Hooks.Hud.Run(Fit);
        };
        list.SizeChanged += (_, _) => Dispatcher.UIThread.Post(() => Hooks.Hud.Run(() =>
        {
            if (list.TranslatePoint(new Point(0, list.Bounds.Height), frame) is not { } bottom)
                return;
            string fit = $"GPS list ends at {bottom.Y:0} px, its frame at {frame.Bounds.Height:0} px ({FarSettings.HudPercent} %)";
            if (fit == _lastFit)
                return;
            _lastFit = fit;
            Log.Write($"Window size: {fit}.");
        }), DispatcherPriority.Background);
    }

    /// <summary>Postfix on TerminalBlueprintsScreen.InitializeComponent.</summary>
    public static void BlueprintsPostfix(UserControl __instance) =>
        Grow(__instance.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.GetType().Name == "UGCBrowser" && c.Height == 590),
            Layoutable.HeightProperty, 590, "blueprint list");

    private static void Grow(Control? control, AvaloniaProperty<double> property, double game, string what)
    {
        if (control == null)
        {
            if (Logged.Add(what))
                Log.Write($"Window size: {what} NOT found, keeps its fixed height.");
            return;
        }
        FixedBoxes.RemoveAll(b => !b.Control.TryGetTarget(out _));
        FixedBoxes.Add((new WeakReference<Control>(control), property, game));
        control.SetValue(property, game + _extra);
        if (Logged.Add(what))
            Log.Write($"Window size: {what} found, {game:0} + {_extra:0} px.");
    }

    private static void GrowAll()
    {
        foreach (var (weak, property, game) in FixedBoxes)
            if (weak.TryGetTarget(out var control))
                control.SetValue(property, game + _extra);
    }

    /// <summary>Called by HudSize when the HUD size changes.</summary>
    public static int Refresh()
    {
        int count = 0;
        foreach (var (weak, power) in Pieces)
            if (weak.TryGetTarget(out var control))
            {
                Apply(control, power);
                count++;
            }
        SetRows();
        return count;
    }

    /// <summary>The middle row grows so that, drawn at size s around the screen centre cy, the top stays where the
    /// shrink puts it and the bottom lands where it is at 100 %. Rows: [top gap][taller middle][rest].
    /// On screen a layout y lands at cy + (y - cy) * s; bottom at cy + 540 needs a middle row of 540 + 540 / s.</summary>
    private static void SetRows()
    {
        if (_root == null || !_root.TryGetTarget(out var root))
            return;
        Control? map = null;
        _mapLayer?.TryGetTarget(out map);
        int percent = FarSettings.HudPercent;
        double screen = TopLevel.GetTopLevel(root)?.ClientSize.Height ?? 0;
        if (percent == 100 || screen <= 0)
        {
            // User 12-21 bug: swapping the game's row list back did not take; the heights are changed in place instead.
            SetHeights(root, new GridLength(1, GridUnitType.Star), new GridLength(GameRow, GridUnitType.Pixel));
            map?.ClearValue(Layoutable.HeightProperty);
            map?.ClearValue(Layoutable.VerticalAlignmentProperty);
            _extra = 0;
            GrowAll();
            Note(percent == 100 ? "game rows (100 %)" : "game rows (screen height not known yet)");
            return;
        }
        double s = percent / 100.0;
        double top = Math.Max(0, (screen - GameRow) / 2);
        double middle = GameRow / 2 + GameRow / 2 / s;
        SetHeights(root, new GridLength(top, GridUnitType.Pixel), new GridLength(middle, GridUnitType.Pixel));
        // The rows may now run past the screen; the map layer stays exactly one screen tall around the same centre.
        if (map != null)
        {
            map.Height = screen;
            map.VerticalAlignment = VerticalAlignment.Top;
        }
        _extra = middle - GameRow;
        GrowAll();
        Note($"middle row {middle:0} px (top gap {top:0}, screen {screen:0}) at {percent} %");
    }

    /// <summary>The game's own three rows, changed in place: top gap, middle, rest (always one star).</summary>
    private static void SetHeights(Grid root, GridLength top, GridLength middle)
    {
        var rows = root.RowDefinitions;
        rows[0].Height = top;
        rows[1].Height = middle;
        rows[2].Height = new GridLength(1, GridUnitType.Star);
        root.InvalidateMeasure();
    }

    private static void Note(string what)
    {
        if (what == _lastRows)
            return;
        _lastRows = what;
        Log.Write($"Window size: {what}.");
    }

    private static void Add(Control? control, int power, string what)
    {
        if (control == null)
        {
            if (Logged.Add(what))
                Log.Write($"Window size: {what} NOT found, keeps its size.");
            return;
        }
        if (Pieces.Any(p => p.Control.TryGetTarget(out var known) && ReferenceEquals(known, control)))
            return;
        Pieces.RemoveAll(p => !p.Control.TryGetTarget(out _));
        Pieces.Add((new WeakReference<Control>(control), power));
        Apply(control, power);
        if (Logged.Add(what))
            Log.Write($"Window size: {what} found, drawn at {FarSettings.HudPercent} %.");
    }

    private static void Apply(Control control, int power)
    {
        int percent = FarSettings.HudPercent;
        if (percent == 100)
        {
            control.ClearValue(Visual.RenderTransformProperty);
            control.ClearValue(Visual.RenderTransformOriginProperty);
            return;
        }
        double s = power > 0 ? percent / 100.0 : 100.0 / percent;
        control.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
        control.RenderTransform = new ScaleTransform(s, s);
    }
}
