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
    public static Feature Main = null!, Row = null!, Far = null!, Rows = null!, Text = null!, Ore = null!, Poi = null!, Layout = null!, FarText = null!, Colors = null!, Icons = null!, Hud = null!, Hint = null!;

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
            f.NeedType("Keen.Game2.Client.UI.Shared.Mission.MissionObjectives.MissionObjectivesPanel");
            f.NeedType("Keen.Game2.Client.UI.Shared.Mission.ColonizationNotification.ColonizationNotificationView");
        }, Main);

        Far = Feature.Define("Hide block markers over 5 km away", f =>
        {
            const string renderer = "Keen.Game2.Client.GameSystems.GPS.GPSMarkerRenderSessionComponent";
            FarMarkers.BlockMarker = f.NeedType("Keen.Game2.Client.GameSystems.GPS.BlockMarkersClientSessionComponent+BlockHUDMarker");
            f.Prefix(renderer, "DrawHUDMarkers", typeof(FarMarkers), nameof(FarMarkers.DrawPrefix));
            f.Postfix(renderer, "DrawHUDMarkers", typeof(FarMarkers), nameof(FarMarkers.DrawPostfix));
            f.Postfix(typeof(GPSMarker), "get_Hidden", typeof(FarMarkers), nameof(FarMarkers.HiddenPostfix));
        });

        Rows = Feature.Define("Distant blocks row in the GPS list", f =>
        {
            const string screen = "Keen.Game2.Client.UI.MapScreen.GPSViewModel", row = "Keen.Game2.Client.UI.MapScreen.GPSMarkerViewModel";
            f.Postfix(screen, "UpdateTreeItems", typeof(FarRows), nameof(FarRows.TreePostfix));
            f.Prefix(screen, "set_SelectedMarker", typeof(FarRows), nameof(FarRows.SelectPrefix));
            f.Postfix(row, "get_IsReadOnly", typeof(FarRows), nameof(FarRows.ReadOnlyPostfix));
            f.Postfix(row, "get_Distance", typeof(FarRows), nameof(FarRows.DistancePostfix));
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSMarkerComparer", "Compare", typeof(FarRows), nameof(FarRows.ComparePostfix));
        }, Far);

        // One feature: the game's own ore markers are only kept off the HUD while ours are there instead.
        Ore = Feature.Define("Found ore and points of interest in the GPS list", f =>
        {
            const string renderer = "Keen.Game2.Client.GameSystems.GPS.GPSMarkerRenderSessionComponent";
            const string screen = "Keen.Game2.Client.UI.MapScreen.GPSViewModel";
            OreRows.DisplayName = f.NeedField("Keen.Game2.Client.UI.MapScreen.GPSTreeCategoryViewModel", "<DisplayName>k__BackingField");
            OreSites.LastContainer = f.NeedField("Keen.Game2.Simulation.RuntimeSystems.Saves.GameSaveInfoSessionComponent", "_lastContainer");
            f.Prefix(renderer, "DrawHUDMarkers", typeof(OreSites), nameof(OreSites.DrawPrefix));
            f.Postfix(renderer, "DrawHUDMarkers", typeof(OreSites), nameof(OreSites.DrawPostfix));
            f.Postfix(typeof(GPSMarker), "get_Hidden", typeof(OreSites), nameof(OreSites.HiddenPostfix));
            f.Postfix(screen, "UpdateTreeItems", typeof(OreRows), nameof(OreRows.TreePostfix));
            f.Postfix(screen, "ToggleVisibility", typeof(OreRows), nameof(OreRows.TogglePostfix));
            f.Prefix(screen, "DeleteMarker", typeof(OreRows), nameof(OreRows.DeletePrefix));
            f.Postfix(screen, "set_SelectedMarker", typeof(OreRows), nameof(OreRows.SelectPostfix));
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSMarkerViewModel", "get_IsReadOnly", typeof(OreRows), nameof(OreRows.ReadOnlyPostfix));
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSMarkerComparer", "Compare", typeof(OreRows), nameof(OreRows.ComparePostfix));
        }, Row);

        Poi = Feature.Define("Encounters remembered as points of interest, in purple", f =>
        {
            const string renderer = "Keen.Game2.Client.GameSystems.GPS.GPSMarkerRenderSessionComponent";
            const string antennas = "Keen.Game2.Simulation.GameSystems.Antennas.AntennaMarkersSessionComponent";
            Encounters.ServerMarkers = f.NeedField(antennas, "_markers");
            Encounters.AntennaToMarker = f.NeedProperty(antennas + "+AntennaMarkersServer", "AntennaToMarker");
            f.Prefix(renderer, "DrawHUDMarkers", typeof(Encounters), nameof(Encounters.DrawPrefix));
            f.Postfix(renderer, "DrawHUDMarkers", typeof(Encounters), nameof(Encounters.DrawPostfix));
            f.Postfix(typeof(GPSMarker), "get_Hidden", typeof(Encounters), nameof(Encounters.HiddenPostfix));
            f.Postfix(typeof(GPSMarker), "get_Color", typeof(Encounters), nameof(Encounters.ColorPostfix));
            f.Postfix(typeof(GPSMarker), "get_Icon", typeof(Encounters), nameof(Encounters.IconPostfix));
        }, Ore);

        Layout = Feature.Define("GPS list: System on top, minimized headers remembered", f =>
        {
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSViewModel", "UpdateTreeItems", typeof(ListLayout), nameof(ListLayout.TreePostfix));
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSMarkerComparer", "Compare", typeof(ListLayout), nameof(ListLayout.ComparePostfix));
        });

        FarText = Feature.Define("Distant block text in a lighter blue", f =>
            f.Postfix(typeof(GPSMarker), "get_Color", typeof(FarMarkers), nameof(FarMarkers.ColorPostfix)), Far);

        Colors = Feature.Define("GPS list headers in the color of their icons", f =>
        {
            f.NeedType("Keen.Game2.Client.UI.MapScreen.GPSItemEntry");
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSViewModel", "UpdateTreeItems", typeof(HeaderColors), nameof(HeaderColors.TreePostfix));
        });

        Icons = Feature.Define("HUD icon size button", f =>
        {
            const string renderer = "Keen.Game2.Client.GameSystems.GPS.GPSMarkerRenderSessionComponent";
            f.Prefix(renderer, "DrawHUDMarkers", typeof(IconSize), nameof(IconSize.DrawPrefix));
            f.Postfix(renderer, "DrawHUDMarkers", typeof(IconSize), nameof(IconSize.DrawPostfix));
            f.Prefix("Keen.Game2.Client.GameSystems.GPS.GPSMarkerHelpers", "DisplayMarker", typeof(IconSize), nameof(IconSize.DisplayPrefix));
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSView", "InitializeComponent", typeof(IconSize), nameof(IconSize.ViewPostfix));
        });

        Hud = Feature.Define("HUD size button (toolbar, hints, flight HUD, status panels)", f =>
        {
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSView", "InitializeComponent", typeof(HudSize), nameof(HudSize.ViewPostfix));
            f.Postfix("Keen.Game2.Client.UI.HUD.Toolbar.ToolbarScreen", "InitializeComponent", typeof(HudSize), nameof(HudSize.ToolbarPostfix));
            f.Postfix("Keen.Game2.Client.UI.HUD.Cockpit.CockpitHUDScreen", "InitializeComponent", typeof(HudSize), nameof(HudSize.CockpitPostfix));
            f.Postfix("Keen.Game2.Client.UI.HUD.Character.CharacterHUDScreen", "InitializeComponent", typeof(HudSize), nameof(HudSize.CharacterPostfix));
            f.Postfix("Keen.Game2.Client.UI.TerminalScreen.TerminalScreen", "InitializeComponent", typeof(WindowSize), nameof(WindowSize.TerminalPostfix));
            f.Postfix("Keen.Game2.Client.UI.MapScreen.MapOverlayView", "InitializeComponent", typeof(WindowSize), nameof(WindowSize.MapOverlayPostfix));
            f.Postfix("Keen.Game2.Client.UI.MapScreen.GPSView", "InitializeComponent", typeof(WindowSize), nameof(WindowSize.GpsViewPostfix));
            f.Postfix("Keen.Game2.Client.UI.TerminalScreen.Blueprint.TerminalBlueprintsScreen", "InitializeComponent", typeof(WindowSize), nameof(WindowSize.BlueprintsPostfix));
        });

        // NEXT 3 (user 12-21): the game's hint box (e.g. "Press N to activate night vision") hides while the menu is open.
        Hint = Feature.Define("Game hint box hidden while the terminal menu is open", f =>
        {
            const string hints = "Keen.Game2.Client.GameSystems.ContextualHintsSessionComponent";
            HintOverMenu.Update = f.NeedMethod(hints, "UpdateNotification");
            HintOverMenu.Hide = f.NeedMethod(hints, "HideNotification");
            f.Postfix(hints, "UpdateNotification", typeof(HintOverMenu), nameof(HintOverMenu.UpdatePostfix));
            f.Postfix("Keen.Game2.Client.UI.TerminalScreen.TerminalScreen", "InitializeComponent", typeof(HintOverMenu), nameof(HintOverMenu.TerminalPostfix));
        });
    }

    /// <summary>Engine thread, 1 Hz (called by the plugin's pump).</summary>
    public static void Tick()
    {
        MissionText.Tick();
        HudSize.Tick();
        Poi.Run(Encounters.Tick);
        Ore.Run(OreSites.Tick);
    }
}
