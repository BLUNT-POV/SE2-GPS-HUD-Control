using Keen.Game2.Simulation.WorldObjects.Voxels;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Client.GameSystems.GPS;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace SE2MissionMarkers.Game;

/// <summary>
/// Keeps far-away ore markers and block markers (blocks with "show on HUD" on) off the HUD. The game has
/// no distance limit for either, so a build on the other side of the planet still shows up.
/// Only the HUD drawing changes: the blocks' settings and the map are untouched. Own GPS points, antenna,
/// fast travel and backpack markers are not affected.
/// </summary>
internal static class FarMarkers
{
    public const double MaxDistance = 5000;   // metres

    /// <summary>The game's private marker class for blocks shown on the HUD. Set by Hooks.</summary>
    public static Type? BlockMarker;

    // Touched only inside the HUD draw, which never overlaps itself.
    private static object? _renderer;
    private static GPSMarkerTypeDefinition? _oreType;
    private static Vector3D _anchor;
    [ThreadStatic] private static bool _ready;   // this thread is drawing the HUD and _anchor is current
    private static int _far, _loggedFar;

    /// <summary>Prefix on GPSMarkerRenderSessionComponent.DrawHUDMarkers.</summary>
    public static void DrawPrefix(object __instance, PlayerControllerComponent ____playerControllerComponent)
    {
        if (!ReferenceEquals(_renderer, __instance))
        {
            _renderer = __instance;
            _loggedFar = 0;
            _oreType = Singleton<DefinitionManager>.Instance.GetConfiguration<OreDetectorHUDConfiguration>()?.OreDepositGPSType;
            Log.Write($"Far markers: ore marker type {(_oreType == null ? "NOT FOUND" : "found")}, limit {MaxDistance / 1000:0.#} km.");
        }
        else if (_far != _loggedFar)
        {
            _loggedFar = _far;
            Log.Write($"Far markers: {_far} ore/block markers beyond {MaxDistance / 1000:0.#} km kept off the HUD.");
        }
        _far = 0;
        if (____playerControllerComponent == null)
            return;
        _anchor = GPSMarkerHelpers.GetAnchorPosition(____playerControllerComponent);   // same point the HUD distances use
        _ready = true;
    }

    /// <summary>Postfix on GPSMarkerRenderSessionComponent.DrawHUDMarkers.</summary>
    public static void DrawPostfix() => _ready = false;

    /// <summary>Postfix on GPSMarker.Hidden (getter).</summary>
    public static void HiddenPostfix(GPSMarker __instance, ref bool __result)
    {
        if (!_ready || __result)
            return;
        bool ore = _oreType != null && ReferenceEquals(__instance.GPSMarkerType, _oreType);
        if (!ore && __instance.GetType() != BlockMarker)
            return;
        if ((__instance.Position - _anchor).LengthSquared() > MaxDistance * MaxDistance)
        {
            _far++;
            __result = true;
        }
    }
}