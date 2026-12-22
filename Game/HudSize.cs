using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Keen.Game2.Client.UI.MapScreen;
using Keen.Game2.Client.UI.Shared.Mission.ColonizationNotification;
using Keen.Game2.Client.UI.Shared.Mission.MissionObjectives;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// The size of the game's own HUD: 100, 75 or 50 %, set with the "HUD" button in the GPS screen (user 2026-12-18: the toolbar
/// and the control hints are huge and get in the way while filming).
/// Every piece is drawn smaller towards the place it is fixed to, so it stays there: toolbar with hints to the bottom
/// middle, the corner panels to their corner, the flight HUD (pitch indicator with the speed and altitude boxes) as one piece to
/// the middle of the screen (user 2026-12-18).
/// Only the drawing is scaled (RenderTransform), the game's own layout is not touched.
/// The user's own mods follow the same size through the shared SE2Ecosystem.HudScale (user 2026-12-21, Ecosystem
/// Compatibility; replaces "the plugins' own panels keep their size"). Each mod scales its own panels.
/// </summary>
internal static class HudSize
{
    // UI thread only. Weak: the game drops and rebuilds its HUD screens.
    private static readonly List<(WeakReference<Control> Control, RelativePoint Fixed)> Pieces = new();
    private static readonly HashSet<string> Logged = new();

    private static RelativePoint At(double x, double y) => new(x, y, RelativeUnit.Relative);

    /// <summary>Postfix on GPSView.InitializeComponent.</summary>
    public static void ViewPostfix(GPSView __instance) =>
        SizeButtons.Add(__instance, "HUD", "Size of the game's toolbar, control hints, flight and status panels",
            Hooks.Hud, () => FarSettings.HudPercent, SetPercent);

    /// <summary>Postfix on ToolbarScreen.InitializeComponent: the toolbar, its text lines and the control hints above it.</summary>
    public static void ToolbarPostfix(ContentControl __instance) =>
        Add(__instance.Content as Control, At(0.5, 1), "toolbar and control hints");

    /// <summary>Postfix on CockpitHUDScreen.InitializeComponent.</summary>
    public static void CockpitPostfix(ContentControl __instance)
    {
        Add(__instance.FindControl<Control>("BottomLeft"), At(0, 1), "cockpit bottom left");
        Add(__instance.FindControl<Control>("BottomRight"), At(1, 1), "cockpit bottom right");
        Add(__instance.FindControl<Control>("BottomCenter"), At(0.5, 1), "cockpit bottom middle");
        Add((__instance.Content as Panel)?.Children.FirstOrDefault(c => c.GetType().Name == "FlightHUDControl"), At(0.5, 0.5), "cockpit flight HUD");
    }

    /// <summary>Postfix on CharacterHUDScreen.InitializeComponent: on foot. Its panels exist once the template is applied.</summary>
    public static void CharacterPostfix(ContentControl __instance)
    {
        if (__instance.Content is not TemplatedControl hud)
        {
            Add(null, default, "on-foot HUD");
            return;
        }
        hud.TemplateApplied += (_, e) => Hooks.Hud.Run(() =>
        {
            Add(e.NameScope.Find<Control>("BottomLeft"), At(0, 1), "on-foot bottom left");
            Add(e.NameScope.Find<Control>("GravityPanel"), At(0.5, 1), "on-foot gravity");
            Add(e.NameScope.Find<Control>("PART_FlightHUD"), At(0.5, 0.5), "on-foot flight HUD");
        });
    }

    // User 2026-12-21: the mission objective box and the colonization progress box follow the HUD size too, towards
    // the top left. They have no screen hook of their own (the objective box is built from a template), so they are
    // looked up in the game window like MissionText does: only below 100 %, and at most every 5 s while one is missing.
    private static int _missionSearchIn;
    // Set once a HUD screen has been built (UI thread). Until then nothing is posted to the UI thread: posting from the
    // engine at game start, before the game's UI exists, came with a black screen at start (user 2026-12-21, 2 runs).
    private static volatile bool _hudBuilt;
    public static bool HudBuilt => _hudBuilt;

    /// <summary>Engine thread, 1 Hz.</summary>
    public static void Tick()
    {
        if (_hudBuilt && FarSettings.HudPercent != 100)
            Dispatcher.UIThread.Post(() => Hooks.Hud.Run(FindMissionBoxes));
    }

    private static bool IsMissionBox(Control c) => c is MissionObjectivesPanel or ColonizationNotificationView;

    private static List<Control> MissionBoxesOnScreen() =>
        Pieces.Select(p => p.Control.TryGetTarget(out var c) ? c : null)
              .Where(c => c != null && IsMissionBox(c) && c.GetVisualRoot() != null).Select(c => c!).ToList();

    private static void FindMissionBoxes()
    {
        var boxes = MissionBoxesOnScreen();
        if (boxes.Count < 2 && --_missionSearchIn <= 0)
        {
            _missionSearchIn = 5;
            if ((Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow is { } window)
                foreach (var box in window.GetVisualDescendants().OfType<Control>().Where(IsMissionBox).ToList())
                    Add(box, At(0, 0), box is MissionObjectivesPanel ? "mission objective box" : "colonization progress box");
            boxes = MissionBoxesOnScreen();
        }
        AlignMissionBoxes(boxes);
    }

    /// <summary>User 2026-12-21: the two mission boxes shrink around one point, the colonization box's top left, so no
    /// gap opens between them. The objective box is scaled at its own top left and moved by (anchor - own corner) x
    /// (1 - size), which is the same as scaling around the anchor. Positions are the game's layout (no transforms).
    /// Only one box on screen: it keeps shrinking towards its own corner.</summary>
    private static void AlignMissionBoxes(List<Control> boxes)
    {
        var colony = boxes.FirstOrDefault(b => b is ColonizationNotificationView);
        var objective = boxes.FirstOrDefault(b => b is MissionObjectivesPanel);
        int percent = FarSettings.HudPercent;
        if (colony == null || objective == null || percent == 100)
            return;
        double s = percent / 100.0;
        var d = LayoutTopLeft(colony) - LayoutTopLeft(objective);
        double tx = d.X * (1 - s), ty = d.Y * (1 - s);
        if (objective.RenderTransform is TransformGroup g && g.Children.Count == 2
            && g.Children[0] is ScaleTransform sc && sc.ScaleX == s
            && g.Children[1] is TranslateTransform tt && Math.Abs(tt.X - tx) < 0.5 && Math.Abs(tt.Y - ty) < 0.5)
            return;
        objective.RenderTransformOrigin = At(0, 0);
        objective.RenderTransform = new TransformGroup { Children = { new ScaleTransform(s, s), new TranslateTransform(tx, ty) } };
    }

    private static Point LayoutTopLeft(Visual v)
    {
        double x = 0, y = 0;
        for (Visual? c = v; c != null; c = c.GetVisualParent())
        {
            x += c.Bounds.X;
            y += c.Bounds.Y;
        }
        return new Point(x, y);
    }

    private static void Add(Control? control, RelativePoint fixedAt, string what)
    {
        if (control == null)
        {
            if (Logged.Add(what))
                Log.Write($"HUD size: {what} NOT found, keeps its size.");
            return;
        }
        if (Pieces.Any(p => p.Control.TryGetTarget(out var known) && ReferenceEquals(known, control)))
            return;
        Pieces.RemoveAll(p => !p.Control.TryGetTarget(out _));
        Pieces.Add((new WeakReference<Control>(control), fixedAt));
        Apply(control, fixedAt);
        _hudBuilt = true;
        if (Logged.Add(what))
            Log.Write($"HUD size: {what} found, drawn at {FarSettings.HudPercent} %.");
    }

    private static void SetPercent(int percent)
    {
        FarSettings.HudPercent = percent;
        int count = 0;
        foreach (var (weak, fixedAt) in Pieces)
            if (weak.TryGetTarget(out var control))
            {
                Apply(control, fixedAt);
                count++;
            }
        AlignMissionBoxes(MissionBoxesOnScreen());
        int windows = WindowSize.Refresh();
        Log.Write($"HUD size: {count} pieces and {windows} window pieces set to {percent} %.");
        SE2Ecosystem.HudScale.Publish(percent);
    }

    private static void Apply(Control control, RelativePoint fixedAt)
    {
        int percent = FarSettings.HudPercent;
        if (percent == 100)
        {
            control.ClearValue(Visual.RenderTransformProperty);
            control.ClearValue(Visual.RenderTransformOriginProperty);
            return;
        }
        control.RenderTransformOrigin = fixedAt;
        control.RenderTransform = new ScaleTransform(percent / 100.0, percent / 100.0);
    }
}
