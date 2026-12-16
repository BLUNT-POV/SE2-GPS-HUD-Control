using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Core.Render;

namespace SE2GPSControl.Game;

/// <summary>
/// One remembered place: an ore site, or a point of interest (one of the game's encounters). A GPS marker of the
/// plugin's own: the HUD draws it and the GPS list shows it, but it is never in the game's marker lists, so the game
/// neither saves it nor sends it to other players.
/// Hidden, Name and Position are the player's to change; Kind and Found stay as the game first reported them.
/// </summary>
internal sealed class SiteMarker : GPSMarker
{
    /// <summary>The ore, or the encounter's own name.</summary>
    public string Kind { get; }
    public Vector3D Found { get; }
    /// <summary>The definition id the icon comes from, so it can be looked up again after a restart.</summary>
    public Guid Look { get; }
    public bool Poi { get; }
    /// <summary>Mined out (ore) or visited (point of interest): struck through and off the HUD.</summary>
    public bool Done { get; set; }

    public SiteMarker(GPSMarkerTypeDefinition type, string kind, string name, Vector3D found, Vector3D position,
        ResourceHandle<TextureAsset> icon, ColorSRGB color, Guid look, bool hidden, bool done, bool poi = false)
        : base(type, name, string.Empty, position, icon, color, true, hidden, showOnMap: !hidden)
    {
        Kind = kind;
        Found = found;
        Look = look;
        Done = done;
        Poi = poi;
    }
}
