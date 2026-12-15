using System.Runtime.CompilerServices;
using Avalonia.Collections;
using Keen.Game2.Client.UI.Library.Controls.CustomControls.AdvancedTreeView;
using Keen.Game2.Client.UI.MapScreen;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.Game2.Simulation.WorldObjects.Voxels;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// Three rows under System in the GPS screen: Distant antennas, Distant blocks, Distant ore. They are
/// switches that look like markers, so the screen's own show/hide button, sound and bright/dim colours
/// work on them. Their markers exist only inside this screen: they are never added to the game's marker
/// lists, so they can't appear on the HUD or map and are never saved.
/// </summary>
internal static class FarRows
{
    private const string Id = "SE2GPSControl.Far.";

    // One set per opened GPS screen; the rows are attached to it, so the game disposes them with it.
    private static readonly ConditionalWeakTable<GPSViewModel, GPSMarkerViewModel[]> Rows = new();

    private static bool IsRow(GPSMarkerViewModel? row)
        => row?.GPSMarker.Identifier?.StartsWith(Id, StringComparison.Ordinal) == true;

    private static GPSMarkerViewModel[] Create(GPSViewModel screen, Entity player)
    {
        var type = Singleton<DefinitionManager>.Instance.GetConfiguration<OreDetectorHUDConfiguration>()?.OreDepositGPSType;
        if (type == null)
        {
            Log.Write("GPS screen rows: ore marker type NOT FOUND, no rows added.");
            return [];
        }
        Log.Write("GPS screen opened: distant ore, blocks and antennas rows added.");
        return
        [
            Row("Distant antennas", FarSettings.HideAntennas, v => FarSettings.HideAntennas = v),
            Row("Distant blocks", FarSettings.HideBlocks, v => FarSettings.HideBlocks = v),
            Row("Distant ore", FarSettings.HideOre, v => FarSettings.HideOre = v),
        ];

        GPSMarkerViewModel Row(string name, bool hidden, Action<bool> set)
        {
            var marker = new GPSMarker(type, name, string.Empty, Vector3D.Zero, default, default, false, hidden,
                identifier: Id + name, showOnMap: !hidden);
            marker.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(GPSMarker.Hidden))
                    Hooks.Rows.Run(() => set(marker.Hidden));
            };
            return screen.Attach(new GPSMarkerViewModel(marker, name, player));
        }
    }

    /// <summary>Postfix on GPSViewModel.UpdateTreeItems: the list was just rebuilt, put the rows back in.</summary>
    public static void TreePostfix(GPSViewModel __instance, Entity ____player, AvaloniaList<ITreeItem> ____treeItems, string ____searchString)
    {
        if (!Rows.TryGetValue(__instance, out var rows))
            Rows.Add(__instance, rows = Create(__instance, ____player));

        var system = __instance.SystemCategory;
        foreach (var row in rows)
            if (string.IsNullOrWhiteSpace(____searchString) || row.Name.Contains(____searchString, StringComparison.OrdinalIgnoreCase))
                system.FilteredChildren.Add(row);
        system.NotifyContentChanged();
        if (system.HasAnyVisibleChild && !____treeItems.Contains(system))
            ____treeItems.Add(system);
    }

    /// <summary>Prefix on GPSViewModel.SelectedMarker (setter): a switch has no place or name to edit, so selecting
    /// one leaves the details panel empty. The show/hide button works from the list selection, not from this.</summary>
    public static void SelectPrefix(ref GPSMarkerViewModel? value)
    {
        if (IsRow(value))
            value = null;
    }

    /// <summary>Postfix on GPSMarkerViewModel.IsReadOnly (getter): normal bright/dim colours instead of always grey.</summary>
    public static void ReadOnlyPostfix(GPSMarkerViewModel __instance, ref bool __result)
    {
        if (__result && IsRow(__instance))
            __result = false;
    }

    /// <summary>Postfix on GPSMarkerViewModel.Distance (getter): the row shows the limit instead of a distance.</summary>
    public static void DistancePostfix(GPSMarkerViewModel __instance, ref float __result)
    {
        if (IsRow(__instance))
            __result = (float)(FarMarkers.MaxDistance / 1000);
    }
}