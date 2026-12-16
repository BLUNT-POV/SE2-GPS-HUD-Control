using System.Runtime.CompilerServices;
using Keen.Game2.Client.UI.MapScreen;
using Keen.Game2.Simulation.GameSystems.Contracts;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.Game2.Simulation.GameSystems.Missions;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// Makes the GPS screen's show/hide button work on the HUD for mission and contract markers.
///
/// The game already lists them (GPS screen, System > Contracts), but for them the button only
/// changes GPSMarker.ShowOnMap (GPSViewModel.ToggleVisibility), while the HUD only looks at
/// GPSMarker.Hidden, which the contract focus logic owns. So: while the HUD is being drawn, and only
/// then, a mission marker whose ShowOnMap is off also reads as Hidden. Nothing is copied, so there
/// is nothing to keep in sync, clean up or save: ShowOnMap is the game's own per-marker setting.
///
/// Missions replace their marker at every step, and a new one starts visible. If every mission
/// marker was hidden at that moment, the new one is switched off too.
/// </summary>
internal static class MissionMarkers
{
    private static readonly object Boxed = new();

    [ThreadStatic] private static bool _drawing;   // only this thread's HUD draw sees the changed Hidden

    // Touched only inside the HUD draw, which never overlaps itself.
    private static object? _renderer;                                   // changes when another world loads
    private static ConditionalWeakTable<GPSMarker, object> _known = new();
    private static int _shown, _hidden;                                 // mission markers seen this frame
    private static bool _allHidden;
    private static int _loggedShown = -1, _loggedHidden = -1;
    private static GPSMarkerTypeDefinition? _missionType;

    /// <summary>Prefix on GPSMarkerRenderSessionComponent.DrawHUDMarkers.</summary>
    public static void DrawPrefix(object __instance)
    {
        if (!ReferenceEquals(_renderer, __instance))
        {
            _renderer = __instance;
            _known = new();
            _allHidden = false;
            MissionText.Follow(false);   // until this world's markers have been seen
            _shown = _hidden = 0;
            _loggedShown = _loggedHidden = -1;
            _missionType = Singleton<DefinitionManager>.Instance.GetConfiguration<MissionConfiguration>()?.MissionGPSType;
            Log.Write($"HUD markers drawing for a new world; mission marker type {(_missionType == null ? "NOT FOUND" : "found")}.");
        }
        else if (_shown + _hidden > 0)
        {   // last frame's result; a frame with no mission marker (between two steps) keeps the previous one
            _allHidden = _shown == 0;
            MissionText.Follow(_allHidden);
            if (_shown != _loggedShown || _hidden != _loggedHidden)
            {
                _loggedShown = _shown;
                _loggedHidden = _hidden;
                Log.Write($"Mission markers: {_shown} on, {_hidden} switched off in the GPS list.");
            }
        }
        _shown = _hidden = 0;
        _drawing = true;
    }

    /// <summary>Postfix on GPSMarkerRenderSessionComponent.DrawHUDMarkers.</summary>
    public static void DrawPostfix() => _drawing = false;

    /// <summary>Postfix on GPSMarker.Hidden (getter).</summary>
    public static void HiddenPostfix(GPSMarker __instance, ref bool __result)
    {
        if (!_drawing || !IsMissionMarker(__instance))
            return;

        bool off = !__instance.ShowOnMap;
        if (!_known.TryGetValue(__instance, out _))
        {
            _known.Add(__instance, Boxed);
            if (_allHidden && !off)
            {
                off = true;
                SwitchOff(__instance);
            }
        }

        if (off)
        {
            _hidden++;
            __result = true;
        }
        else if (!__result)   // a marker the game itself hides (contract not focused) counts as neither
        {
            _shown++;
        }
    }

    // ---- GPS list row. Its style paints every read-only row grey, shown or hidden ("ReadOnly" and
    // "Hidden.ReadOnly" both use the Disabled colour), so a mission row never showed its state.

    /// <summary>Postfix on GPSMarkerViewModel.IsReadOnly (getter): mission rows get the normal bright/dim colours.
    /// A nameless one stays read-only, because the list renames nameless markers that aren't.</summary>
    public static void ReadOnlyPostfix(GPSMarkerViewModel __instance, bool ____isContractMarker, ref bool __result)
    {
        if (____isContractMarker && !string.IsNullOrWhiteSpace(__instance.GPSMarker.Name))
            __result = false;
    }

    /// <summary>Postfix on GPSViewModel.CanEditMarker (getter): mission markers still can't be edited or deleted.</summary>
    public static void CanEditPostfix(GPSViewModel __instance, ref bool __result)
    {
        if (__result && __instance.SelectedMarker is { } row && !row.GPSMarker.GPSMarkerType.Editable && row.GPSMarker is not SiteMarker)
            __result = false;
    }
    private static bool IsMissionMarker(GPSMarker marker)
        => marker is ContractHUDMarker || (_missionType != null && ReferenceEquals(marker.GPSMarkerType, _missionType));

    /// <summary>The same write the GPS screen's button does, on the engine thread.</summary>
    private static void SwitchOff(GPSMarker marker)
    {
        Log.Write($"New mission marker '{marker.Name}' starts switched off: all the others were.");
        Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() => Hooks.Main.Run(() => marker.ShowOnMap = false));
    }
}
