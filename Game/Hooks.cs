using Keen.Game2.Simulation.GameSystems.GPS;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// The plugin's features and every game hook/member each one needs. SE2Core runs Declare() once
/// the engine is up, checks EVERYTHING exists before patching anything, then patches only the
/// features that are complete. A game update that removes something switches off just the feature
/// that needed it, with a log line naming what's gone, and scripts\compat-check.ps1 finds it
/// before anyone launches the new build.
///
/// Rules (they're what make this survive updates):
/// - Write targets as literals: typeof(T) or "Full.Type.Name", a "Method" string (use "New|Old"
///   for a renamed method), the patch via nameof.
/// - Patch methods take only the parameters they use. Harmony matches them BY NAME.
/// - Prefer a postfix; a prefix that returns bool can skip the game's code (and other plugins').
/// - Private members: f.NeedField / NeedMethod / NeedProperty (tolerant, checked up front).
///   Public API: plain C# is fine - a break there is a compile error in compat-check.
/// - Feature code outside hooks (ticks, UI): wrap in feature.Run(() => ...) so it stops cleanly
///   if the feature is off and can't crash the game.
/// </summary>
[FeatureDeclarations]
internal static class Hooks
{
    public static Feature Main = null!, Row = null!, Far = null!, Rows = null!, Text = null!;

    public static void Declare()
    {
        Main = Feature.Define("Hide mission markers from the GPS list", f =>
        {
            const string renderer = "Keen.Game2.Client.GameSystems.GPS.GPSMarkerRenderSessionComponent";
            f.Prefix(renderer, "DrawHUDMarkers", typeof(MissionMarkers), nameof(MissionMarkers.DrawPrefix));
            f.Postfix(renderer, "DrawHUDMarkers", typeof(MissionMarkers), nameof(MissionMarkers.DrawPostfix));
            f.Postfix(typeof(GPSMarker), "get_Hidden", typeof(MissionMarkers), nameof(MissionMarkers.HiddenPostfix));
        });

        Row = Feature.Define("Mission rows in the GPS list show on/off", f =>
        {
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSMarkerViewModel", "get_IsReadOnly", typeof(MissionMarkers), nameof(MissionMarkers.ReadOnlyPostfix));
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSViewModel", "get_CanEditMarker", typeof(MissionMarkers), nameof(MissionMarkers.CanEditPostfix));
        }, Main);

        Text = Feature.Define("Mission text hides with the mission markers", f =>
        {
            const string panels = "Keen.Game2.Client.UI.ToggleableUI.ToggleableUIClientSessionComponent";
            f.NeedMethod(panels, "ApplyAll");
            f.Postfix(panels, "IsVisible", typeof(MissionText), nameof(MissionText.VisiblePostfix));
        }, Main);

        Far = Feature.Define("Hide ore, block and antenna markers over 5 km away", f =>
        {
            const string renderer = "Keen.Game2.Client.GameSystems.GPS.GPSMarkerRenderSessionComponent";
            FarMarkers.BlockMarker = f.NeedType("Keen.Game2.Client.GameSystems.GPS.BlockMarkersClientSessionComponent+BlockHUDMarker");
            f.Prefix(renderer, "DrawHUDMarkers", typeof(FarMarkers), nameof(FarMarkers.DrawPrefix));
            f.Postfix(renderer, "DrawHUDMarkers", typeof(FarMarkers), nameof(FarMarkers.DrawPostfix));
            f.Postfix(typeof(GPSMarker), "get_Hidden", typeof(FarMarkers), nameof(FarMarkers.HiddenPostfix));
        });

        Rows = Feature.Define("Distant ore, blocks and antennas rows in the GPS list", f =>
        {
            const string screen = "Keen.Game2.Client.UI.MapScreen.GPSViewModel", row = "Keen.Game2.Client.UI.MapScreen.GPSMarkerViewModel";
            f.Postfix(screen, "UpdateTreeItems", typeof(FarRows), nameof(FarRows.TreePostfix));
            f.Prefix(screen, "set_SelectedMarker", typeof(FarRows), nameof(FarRows.SelectPrefix));
            f.Postfix(row, "get_IsReadOnly", typeof(FarRows), nameof(FarRows.ReadOnlyPostfix));
            f.Postfix(row, "get_Distance", typeof(FarRows), nameof(FarRows.DistancePostfix));
        }, Far);
    }

    /// <summary>Engine thread, 1 Hz (called by the plugin's pump). Nothing to poll.</summary>
    public static void Tick() { }
}
