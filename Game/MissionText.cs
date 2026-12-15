using Avalonia.Threading;
using HarmonyLib;
using Keen.Game2.Client.UI.ToggleableUI;
using Keen.Game2.Simulation.GameSystems.UI;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// The mission text goes with the mission markers: when every mission marker is switched off in the GPS
/// list, the objective box and the colonization progress bar leave the HUD too, and come back with them.
/// Uses the game's own per-panel visibility (ToggleableUIClientSessionComponent), answered locally: the
/// game's saved panel settings are not changed.
/// </summary>
internal static class MissionText
{
    private static readonly StringId Objectives = StringId.Get("MissionObjectivesPanel");
    private static readonly StringId Progress = StringId.Get("ColonizationNotificationView");

    private static volatile bool _hide;
    private static volatile ToggleableUIClientSessionComponent? _panels;   // the current world's

    /// <summary>Called from the HUD draw with the mission markers' state; only a change does anything.</summary>
    public static void Follow(bool markersOff)
    {
        if (_hide == markersOff)
            return;
        _hide = markersOff;
        Dispatcher.UIThread.Post(() => Hooks.Text.Run(() =>
        {
            if (_panels is not { } panels)
            {
                Log.Write("Mission text: the game's panel list is not there yet.");
                return;
            }
            AccessTools.Method(typeof(ToggleableUIClientSessionComponent), "ApplyAll").Invoke(panels, null);
            Log.Write($"Mission text {(_hide ? "hidden with" : "shown with")} the mission markers.");
        }));
    }

    /// <summary>Postfix on ToggleableUIClientSessionComponent.IsVisible.</summary>
    public static void VisiblePostfix(ToggleableUIClientSessionComponent __instance, ToggleableUIDefinition definition, ref bool __result)
    {
        _panels = __instance;
        if (_hide && (definition.ScreenId == Objectives || definition.ScreenId == Progress))
            __result = false;
    }
}