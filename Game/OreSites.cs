using System.Reflection;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Client.GameSystems.GPS;
using Keen.Game2.Client.WorldObjects.Voxels;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.Game2.Simulation.RuntimeSystems.Saves;
using Keen.Game2.Simulation.WorldObjects.Voxels;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// Remembers every ore deposit the player's detectors find, per world, and puts it on the HUD.
///
/// The game's own ore markers exist only while a detector reaches the deposit. So each one is copied once into
/// an SiteMarker that stays, and the game's own are kept off the HUD, or every deposit in range would show twice.
/// To draw ours with the game's code (stacks, distances, the H key), they sit in an extra entry of the list of
/// ore detectors the HUD loops over.
///
/// What counts as the same site: the first long drive (2026-12-16, 165 markers) showed the game cutting one
/// deposit in two at its map sector borders, 2 to 4 m apart, and nothing else of the same ore closer than 44 m.
/// </summary>
internal static class OreSites
{
    private const double SameSite = 30;       // metres
    private const double SamePoi = 150;       // metres, for antennas of one name: a site can have several
    private const int MaxFindLines = 300;     // per world, so a long drive can't flood the log

    private static volatile SiteMarker[] _sites = [];
    private static volatile bool _dirty;
    private static readonly object DefaultsLock = new();
    private static bool _showNew = true, _showNewPoi = true;
    private static Dictionary<string, bool> _showNewOf = new();

    // Touched only inside the HUD draw, which never overlaps itself.
    private static GPSMarkerRenderSessionComponent? _renderer;
    private static OreDetectorLocalHUDComponent? _holder, _poiHolder;   // extra "detectors" that carry our markers; two, so ore and encounters stack apart
    private static GPSMarkerTypeDefinition? _oreType;
    private static OreDetectorHUDConfiguration? _look;
    private static readonly HashSet<string> Seen = new();      // the game's marker ids already dealt with
    private static long _readAt;
    private static int _findLines;
    [ThreadStatic] private static bool _drawing;

    /// <summary>GameSaveInfoSessionComponent._lastContainer: the folder this world was loaded from or last saved to. Set by Hooks.</summary>
    public static FieldInfo? LastContainer;
    private static volatile string _world = "";   // empty until known; an unsaved world has none
    private static bool _known, _unsaved;
    private static string _unsavedFolder = "";
    private static long _startedAt;

    public static SiteMarker[] All => _sites;

    // ---- HUD

    /// <summary>Prefix on GPSMarkerRenderSessionComponent.DrawHUDMarkers. Also runs while the map is open.</summary>
    public static void DrawPrefix(GPSMarkerRenderSessionComponent __instance, PlayerControllerComponent ____playerControllerComponent,
        HashSet<OreDetectorLocalHUDComponent> ____oreDetectors)
    {
        if (!ReferenceEquals(_renderer, __instance))
            NewWorld(__instance);
        if (Environment.TickCount64 - _readAt >= 1000)
        {
            _readAt = Environment.TickCount64;
            FollowWorld();
            if (____oreDetectors.Add(_holder!) | ____oreDetectors.Add(_poiHolder!))
                Log.Write("Ore sites: connected to the HUD.");
            if (____playerControllerComponent != null)
                Read(____oreDetectors, GPSMarkerHelpers.GetAnchorPosition(____playerControllerComponent));
        }
        _drawing = true;
    }

    /// <summary>Postfix on GPSMarkerRenderSessionComponent.DrawHUDMarkers.</summary>
    public static void DrawPostfix() => _drawing = false;

    /// <summary>Postfix on GPSMarker.Hidden (getter): while the HUD is drawn, the game's own ore markers read as hidden.</summary>
    public static void HiddenPostfix(GPSMarker __instance, ref bool __result)
    {
        if (_drawing && !__result && _oreType != null && ReferenceEquals(__instance.GPSMarkerType, _oreType) && __instance is not SiteMarker)
            __result = true;
    }

    private static void NewWorld(GPSMarkerRenderSessionComponent renderer)
    {
        SaveIfChanged(wait: true);
        _renderer = renderer;
        _holder = new OreDetectorLocalHUDComponent();
        _poiHolder = new OreDetectorLocalHUDComponent();
        _look = Singleton<DefinitionManager>.Instance.GetConfiguration<OreDetectorHUDConfiguration>();
        _oreType = _look?.OreDepositGPSType;
        _world = "";
        _sites = [];
        _known = _unsaved = false;
        _startedAt = Environment.TickCount64;
        lock (DefaultsLock)
        {
            _showNew = _showNewPoi = true;
            _showNewOf = new();
        }
        Seen.Clear();
        _readAt = 0;
        _findLines = 0;
        Log.Write($"Ore sites: new world, ore marker type {(_oreType == null ? "NOT FOUND" : "found")}.");
    }

    /// <summary>Works out which world this is, and loads or moves along its sites. The save folder's name is the key:
    /// the game's own PersistentID is written into a save before it is renewed, so a copy made with "save as" comes
    /// back with the original's id. On someone else's server only that id is known, so it is used there.</summary>
    private static void FollowWorld()
    {
        string key;
        if (Sessions.Server is { IsUnloading: false } server && server.SessionComponents?.TryGet<GameSaveInfoSessionComponent>() is { } info)
        {
            string folder = LastContainer?.GetValue(info)?.ToString() ?? "";
            if (!_known && (folder.Length == 0 || info.IsNewWorld))
            {   // never saved, or started from a published world: whatever is kept under that name is another world's
                _known = _unsaved = true;
                _unsavedFolder = folder;
                Log.Write("Ore sites: new world, its sites are kept from the first save on.");
            }
            if (_unsaved && folder == _unsavedFolder)
                return;
            key = folder;
        }
        else if (Sessions.Server == null && Environment.TickCount64 - _startedAt > 5000
            && (_renderer!.Entity.Scene?.UserObject as Session)?.SessionComponents?.TryGet<GameSaveInfoSessionComponent>() is { } remote
            && remote.PersistentID != Guid.Empty)
            key = $"server {remote.PersistentID}";
        else
            return;
        if (key.Length == 0 || key == _world)
            return;

        bool load = !_known;
        bool foundBefore = _sites.Length > 0;
        _known = true;
        _unsaved = false;
        var file = load ? OreFile.Load(key) : null;
        if (file != null && _oreType != null)
        {
            lock (DefaultsLock)
            {
                _showNew = file.ShowNew;
                _showNewPoi = file.ShowNewPoi;
                _showNewOf = file.ShowNewOf ?? new();
            }
            foreach (var s in file.Sites)
            {
                var site = FromFile(s);
                if (!foundBefore || (site.Poi ? FindPoi(site.Kind, site.Found) : Find(site.Kind, site.Found)) == null)
                    Add(site);
            }
        }
        _world = key;
        _dirty = foundBefore || !load;   // a first save or "save as" writes at once, replacing what an older world of that name left
        Log.Write($"Ore sites: world '{key}', {(load ? $"{file?.Sites.Count ?? 0} sites loaded, {_sites.Count(s => s.Done)} of them mined out or visited" : $"{_sites.Length} sites taken along")}.");
    }

    // ---- finding

    private static void Read(HashSet<OreDetectorLocalHUDComponent> detectors, Vector3D player)
    {
        if (_oreType == null)
            return;
        foreach (var detector in detectors)
        {
            if (ReferenceEquals(detector, _holder) || ReferenceEquals(detector, _poiHolder))
                continue;
            foreach (var marker in detector.Markers)
            {
                if (!Seen.Add(marker.Identifier ?? $"{marker.Name}@{marker.Position}") || Find(marker.Name, marker.Position) != null)
                    continue;
                var site = new SiteMarker(_oreType, marker.Name, marker.Name, marker.Position, marker.Position, marker.Icon, marker.Color,
                    MaterialOf(marker), hidden: !ShowsNew(marker.Name), done: false);
                Add(site);
                _dirty = true;
                if (_findLines++ < MaxFindLines)
                    Log.Write($"Ore site {_sites.Length}: {site.Kind}, {(site.Found - player).Length():0} m away, {(site.Hidden ? "hidden" : "shown")}.");
            }
        }
    }

    /// <summary>The site this marker belongs to. Mined-out ones count, so leftover traces don't bring a site back.</summary>
    private static SiteMarker? Find(string kind, Vector3D position)
    {
        foreach (var site in _sites)
            if (!site.Poi && site.Kind == kind && (site.Found - position).LengthSquared() <= SameSite * SameSite)
                return site;
        return null;
    }

    private static void Add(SiteMarker site)
    {
        site.PropertyChanged += (_, _) => _dirty = true;   // shown, hidden, renamed or moved in the GPS list
        _sites = [.. _sites, site];
        (site.Poi ? _poiHolder! : _holder!).Markers.Add(site);
    }

    private static Guid MaterialOf(GPSMarker marker)
    {
        foreach (var info in _look!.VoxelMaterialMarkers)
            if (info.VoxelMaterial != null && info.Icon is { } icon && icon.Equals(marker.Icon) && info.Color is { } color && color.Equals(marker.Color))
                return info.VoxelMaterial.Guid;
        return Guid.Empty;
    }

    private static SiteMarker FromFile(OreFile.Site s)
    {
        var found = new Vector3D(s.Found[0], s.Found[1], s.Found[2]);
        var position = new Vector3D(s.Position[0], s.Position[1], s.Position[2]);
        var definitions = Singleton<DefinitionManager>.Instance;
        var plain = definitions.GetConfiguration<GPSMarkersConfiguration>();
        if (s.Poi)
            return new SiteMarker(_oreType!, s.Kind, s.Name, found, position,
                definitions.TryGetDefinition<HUDMarkerDefinition>(s.Material, out var hud) ? Encounters.IconFor(hud.Icon) : plain.DefaultIcon,
                Encounters.Purple, s.Material, s.Hidden, s.MinedOut, poi: true);
        var look = _look!.VoxelMaterialMarkers.FirstOrDefault(i => i.VoxelMaterial != null && i.VoxelMaterial.Guid == s.Material);
        return new SiteMarker(_oreType!, s.Kind, s.Name, found, position,
            look?.Icon ?? plain.DefaultIcon, look?.Color ?? plain.DefaultColor, s.Material, s.Hidden, s.MinedOut);
    }

    // ---- points of interest (found by Encounters, on the HUD thread too)

    /// <summary>The remembered encounter this antenna belongs to: the same name nearby, or anything at that very spot.</summary>
    public static SiteMarker? FindPoi(string name, Vector3D position)
    {
        foreach (var site in _sites)
            if (site.Poi && (site.Found - position).Length() <= (site.Kind == name ? SamePoi : SameSite))
                return site;
        return null;
    }

    public static SiteMarker? AddPoi(GPSMarker antenna, Guid look, ColorSRGB color, double away)
    {
        if (_oreType == null || !_known)   // not before this world's own list is loaded
            return null;
        string name = string.IsNullOrWhiteSpace(antenna.Name) ? "Unknown signal" : antenna.Name;
        var site = new SiteMarker(_oreType, name, name, antenna.Position, antenna.Position, Encounters.IconFor(antenna.Icon), color, look,
            hidden: !ShowsNewPoi, done: false, poi: true);
        Add(site);
        _dirty = true;
        Log.Write($"Point of interest found: '{site.Kind}', {away:0} m away, {(site.Hidden ? "hidden" : "shown")}.");
        return site;
    }

    // ---- what the GPS list changes

    /// <summary>Whether a new find of this ore starts on the HUD: as its group was last switched, else as all ore was.</summary>
    public static bool ShowsNew(string kind)
    {
        lock (DefaultsLock)
            return _showNewOf.TryGetValue(kind, out bool show) ? show : _showNew;
    }

    /// <summary>The show/hide button on an ore type, or on all ore (kind null).</summary>
    public static void SetShowsNew(string? kind, bool show)
    {
        lock (DefaultsLock)
        {
            if (kind != null)
                _showNewOf[kind] = show;
            else
            {
                _showNew = show;
                _showNewOf.Clear();
            }
        }
        _dirty = true;
    }

    /// <summary>Whether a new point of interest starts on the HUD: as the group was last switched.</summary>
    public static bool ShowsNewPoi
    {
        get { lock (DefaultsLock) return _showNewPoi; }
        set { lock (DefaultsLock) _showNewPoi = value; _dirty = true; }
    }

    public static void SetDone(SiteMarker site, bool done)
    {
        site.Done = done;
        site.Hidden = done || !(site.Poi ? ShowsNewPoi : ShowsNew(site.Kind));
        site.ShowOnMap = !site.Hidden;
        _dirty = true;
    }

    // ---- saving

    /// <summary>Engine thread, 1 Hz, in the menu too, so a change made just before leaving a world is still saved.</summary>
    public static void Tick() => SaveIfChanged(wait: false);

    private static void SaveIfChanged(bool wait)
    {
        var world = _world;
        if (!_dirty || world.Length == 0)
            return;
        _dirty = false;
        OreFile file;
        lock (DefaultsLock)
            file = new OreFile { ShowNew = _showNew, ShowNewPoi = _showNewPoi, ShowNewOf = new(_showNewOf) };
        foreach (var s in _sites)
            file.Sites.Add(new OreFile.Site
            {
                Kind = s.Kind, Name = s.Name, Material = s.Look, Hidden = s.Hidden, Poi = s.Poi, MinedOut = s.Done,
                Found = [s.Found.X, s.Found.Y, s.Found.Z], Position = [s.Position.X, s.Position.Y, s.Position.Z],
            });
        if (wait) file.Save(world);
        else Task.Run(() => file.Save(world));
    }
}
