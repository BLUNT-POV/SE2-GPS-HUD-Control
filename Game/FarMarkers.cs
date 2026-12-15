using Keen.Game2.Simulation.WorldObjects.Voxels;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Client.GameSystems.GPS;
using Keen.Game2.Simulation.GameSystems.Antennas;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// Keeps far-away ore markers, block markers (blocks with "show on HUD" on) and antenna markers off the
/// HUD, each with its own switch (FarSettings, set from the GPS screen: FarRows). The game has no distance
/// limit for ore and blocks, so a build on the other side of the planet still shows up.
/// Only this player's HUD drawing changes: the blocks' settings and the map are untouched. Own GPS points,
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
    private static (int FarOre, int NearOre, int FarBlocks, int NearBlocks, int FarAntennas, int NearAntennas) _seen, _loggedSeen;
    private static long _loggedAt;

    /// <summary>Prefix on GPSMarkerRenderSessionComponent.DrawHUDMarkers.</summary>
    public static void DrawPrefix(object __instance, PlayerControllerComponent ____playerControllerComponent)
    {
        if (!ReferenceEquals(_renderer, __instance))
        {
            _renderer = __instance;
            _loggedSeen = default;
            _oreType = Singleton<DefinitionManager>.Instance.GetConfiguration<OreDetectorHUDConfiguration>()?.OreDepositGPSType;
            Log.Write($"Far markers: ore marker type {(_oreType == null ? "NOT FOUND" : "found")}, limit {MaxDistance / 1000:0.#} km.");
        }
        else if (_seen != _loggedSeen && Environment.TickCount64 - _loggedAt > 2000)
        {   // everything the game wanted to draw, shown or not, so the log can tell "hidden" from "not there"
            _loggedSeen = _seen;
            _loggedAt = Environment.TickCount64;
            Log.Write($"Markers the game has: ore {_seen.FarOre} far ({State(FarSettings.HideOre)}) + {_seen.NearOre} near (one can count twice), "
                + $"blocks {_seen.FarBlocks} far ({State(FarSettings.HideBlocks)}) + {_seen.NearBlocks} near, "
                + $"antennas {_seen.FarAntennas} far ({State(FarSettings.HideAntennas)}) + {_seen.NearAntennas} near.");
        }
        _seen = default;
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
        bool block = !ore && __instance.GetType() == BlockMarker;
        bool antenna = !ore && !block && __instance is AntennaMarkersSessionComponent.AntennaHUDMarker;
        if (!ore && !block && !antenna)
            return;
        bool far = (__instance.Position - _anchor).LengthSquared() > MaxDistance * MaxDistance;
        if (ore) { if (far) _seen.FarOre++; else _seen.NearOre++; }
        else if (block) { if (far) _seen.FarBlocks++; else _seen.NearBlocks++; }
        else { if (far) _seen.FarAntennas++; else _seen.NearAntennas++; }
        if (far && (ore ? FarSettings.HideOre : block ? FarSettings.HideBlocks : FarSettings.HideAntennas))
            __result = true;
    }

    private static string State(bool hidden) => hidden ? "hidden" : "shown";
}
