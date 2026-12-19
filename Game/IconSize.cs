using Keen.Game2.Client.GameSystems.GPS;
using Keen.Game2.Client.UI.MapScreen;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// The size of the marker icons on the HUD: 100, 75 or 50 %, set with one button next to the GPS screen's title.
/// Icons, group icons and the arrows at the screen edge; the text keeps its size. The planet map uses the same game code
/// to draw, so the size only applies while the HUD draws.
/// </summary>
internal static class IconSize
{
    [ThreadStatic] private static bool _hud;   // this thread is drawing the HUD
    private static int _logged;

    /// <summary>Prefix on GPSMarkerRenderSessionComponent.DrawHUDMarkers.</summary>
    public static void DrawPrefix() => _hud = true;

    /// <summary>Postfix on GPSMarkerRenderSessionComponent.DrawHUDMarkers.</summary>
    public static void DrawPostfix() => _hud = false;

    /// <summary>Prefix on GPSMarkerHelpers.DisplayMarker. The settings are a copy made for this one marker.</summary>
    public static void DisplayPrefix(ref GPSMarkerHelpers.MarkerDrawSettings settings)
    {
        int percent = FarSettings.IconPercent;
        if (!_hud || percent == 100)
            return;
        float full = settings.IconHalfSize;
        settings.IconHalfSize = full * percent / 100f;
        settings.MarkerBBInflateAmount += full - settings.IconHalfSize;   // aiming at a marker stays as easy as before
        if (_logged != percent)
        {
            _logged = percent;
            Log.Write($"HUD icons drawn at {percent} %: {full:0.#} -> {settings.IconHalfSize:0.#} px half size.");
        }
    }

    /// <summary>Postfix on GPSView.InitializeComponent.</summary>
    public static void ViewPostfix(GPSView __instance) =>
        SizeButtons.Add(__instance, "Icons", "Size of the marker icons on the HUD", Hooks.Icons, () => FarSettings.IconPercent, p => FarSettings.IconPercent = p);
}
