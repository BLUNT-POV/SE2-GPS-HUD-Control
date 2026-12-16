using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Core.Render;

namespace SE2GPSControl.Game;

/// <summary>
/// One remembered ore site. A GPS marker of the plugin's own: the HUD draws it and the GPS list shows it, but it
/// is never in the game's marker lists, so the game neither saves it nor sends it to other players.
/// Hidden, Name and Position are the player's to change; Kind and Found stay as the detector reported them.
/// </summary>
internal sealed class OreMarker : GPSMarker
{
    public string Kind { get; }
    public Vector3D Found { get; }
    /// <summary>The definition id the icon and colour come from, so they can be looked up again after a restart.</summary>
    public Guid Material { get; }
    public bool MinedOut { get; set; }

    public OreMarker(GPSMarkerTypeDefinition type, string kind, string name, Vector3D found, Vector3D position,
        ResourceHandle<TextureAsset> icon, ColorSRGB color, Guid material, bool hidden, bool minedOut)
        : base(type, name, string.Empty, position, icon, color, true, hidden, showOnMap: !hidden)
    {
        Kind = kind;
        Found = found;
        Material = material;
        MinedOut = minedOut;
    }
}
