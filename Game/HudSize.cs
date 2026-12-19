using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Keen.Game2.Client.UI.MapScreen;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// The size of the game's own HUD: 100, 75 or 50 %, set with the "HUD" button in the GPS screen (user 2026-12-18: the toolbar
/// and the control hints are huge and get in the way while filming).
/// Every piece is drawn smaller towards the place it is fixed to, so it stays there: toolbar with hints to the bottom
/// middle, the corner panels to their corner, the flight HUD (pitch indicator with the speed and altitude boxes) as one piece to
/// the middle of the screen (user 2026-12-18).
/// Only the drawing is scaled (RenderTransform), the game's own layout is not touched.
/// The plugins' own panels keep their size.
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
        Log.Write($"HUD size: {count} pieces set to {percent} %.");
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
