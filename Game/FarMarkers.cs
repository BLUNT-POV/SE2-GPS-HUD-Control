using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Client.GameSystems.GPS;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Library.Mathematics;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// Keeps far-away block markers (blocks with "show on HUD" on) off the HUD, with
/// a switch (FarSettings, set from the GPS screen: FarRows). The game has no distance limit for
/// blocks, so a build on the other side of the planet still shows up.
/// Only this player's HUD drawing changes: the blocks' settings and the map are untouched. Own GPS points,
/// antenna, fast travel and backpack markers are not affected. Ore and encounters have no distance rule: OreSites.
/// </summary>
internal static class FarMarkers
{
    public const double MaxDistance = 5000;   // metres
    public static readonly ColorSRGB Light = new(140, 185, 235);   // the game's own is 56, 85, 127

    /// <summary>The game's private marker class for blocks shown on the HUD. Set by Hooks.</summary>
    public static Type? BlockMarker;

    // Touched only inside the HUD draw, which never overlaps itself.
    private static object? _renderer;
    private static Vector3D _anchor;
    [ThreadStatic] private static bool _ready;   // this thread is drawing the HUD and _anchor is current
    private static (int FarBlocks, int NearBlocks) _seen, _loggedSeen;
    private static long _loggedAt;

    /// <summary>Prefix on GPSMarkerRenderSessionComponent.DrawHUDMarkers.</summary>
    public static void DrawPrefix(object __instance, PlayerControllerComponent ____playerControllerComponent)
    {
        if (!ReferenceEquals(_renderer, __instance))
        {
            _renderer = __instance;
            _loggedSeen = default;
            Log.Write($"Far markers: limit {MaxDistance / 1000:0.#} km.");
        }
        else if (_seen != _loggedSeen && Environment.TickCount64 - _loggedAt > 2000)
        {   // everything the game wanted to draw, shown or not, so the log can tell "hidden" from "not there"
            _loggedSeen = _seen;
            _loggedAt = Environment.TickCount64;
            Log.Write($"Markers the game has: blocks {_seen.FarBlocks} far ({State(FarSettings.HideBlocks)}) + {_seen.NearBlocks} near.");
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
        if (__instance.GetType() != BlockMarker)
            return;
        bool far = IsFar(__instance);
        if (far) _seen.FarBlocks++; else _seen.NearBlocks++;
        if (far && FarSettings.HideBlocks)
            __result = true;
    }

    /// <summary>Postfix on GPSMarker.Color (getter): the game's dark blue is hard to read over its black shadow.
    /// Text and arrow only, the icon is a picture.</summary>
    public static void ColorPostfix(GPSMarker __instance, ref ColorSRGB __result)
    {
        if (_ready && __instance.GetType() == BlockMarker && IsFar(__instance))
            __result = Light;
    }

    private static bool IsFar(GPSMarker marker) => (marker.Position - _anchor).LengthSquared() > MaxDistance * MaxDistance;

    private static string State(bool hidden) => hidden ? "hidden" : "shown";
}
