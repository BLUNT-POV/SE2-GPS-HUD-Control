using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Data;
using Keen.Game2.Client.UI.Library.Controls.CustomControls.AdvancedTreeView;
using Keen.Game2.Client.UI.MapScreen;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.Game2.Simulation.WorldObjects.Voxels;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;
using Vector3D = Keen.VRage.Library.Mathematics.Vector3D;

namespace SE2GPSControl.Game;

/// <summary>
/// The rows under System in the GPS screen: Distant Blocks (antennas and ore have their own groups: OreRows) and
/// Colonization Progress, the banner at the top left of the HUD. Each is a
/// switch that looks like a marker, so the screen's own show/hide button, sound and bright/dim colours
/// work on it. Its marker exists only inside this screen: it is never added to the game's marker
/// lists, so it can't appear on the HUD or map and is never saved.
/// </summary>
internal static class FarRows
{
    private const string Id = "SE2GPSControl.Far.", Colonization = "Colonization Progress";

    // One set per opened GPS screen; the rows are attached to it, so the game disposes them with it.
    private static readonly ConditionalWeakTable<GPSViewModel, GPSMarkerViewModel[]> Rows = new();

    private static bool IsRow(GPSMarkerViewModel? row)
        => row?.GPSMarker.Identifier?.StartsWith(Id, StringComparison.Ordinal) == true;

    private static bool IsColonization(GPSMarkerViewModel? row) => row?.GPSMarker.Identifier == Id + Colonization;

    private static GPSMarkerViewModel[] Create(GPSViewModel screen, Entity player)
    {
        var type = Singleton<DefinitionManager>.Instance.GetConfiguration<OreDetectorHUDConfiguration>()?.OreDepositGPSType;
        if (type == null)
        {
            Log.Write("GPS screen rows: ore marker type NOT FOUND, no rows added.");
            return [];
        }
        var blocks = Row("Distant Blocks", FarSettings.HideBlocks, v => FarSettings.HideBlocks = v);
        if (!Hooks.Text.On)
        {
            Log.Write("GPS screen opened: distant blocks row added, no colonization progress row (its feature is off).");
            return [blocks];
        }
        Log.Write("GPS screen opened: distant blocks and colonization progress rows added.");
        return
        [
            blocks,
            Row(Colonization, FarSettings.HideColonization, v =>
            {
                FarSettings.HideColonization = v;
                MissionText.Refresh();
            }),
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
        Install();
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

    /// <summary>Postfix on GPSMarkerViewModel.Distance (getter): the limit, for sorting; the row says it in words.
    /// Colonization Progress has no distance: its column is left empty, and ComparePostfix places it.</summary>
    public static void DistancePostfix(GPSMarkerViewModel __instance, ref float __result)
    {
        if (IsRow(__instance))
            __result = (float)(FarMarkers.MaxDistance / 1000);
    }

    /// <summary>Postfix on GPSMarkerComparer.Compare: Colonization Progress is the first row under System, above the
    /// groups, whichever way the list is sorted (user 2026-12-22).</summary>
    public static void ComparePostfix(object? x, object? y, ref int __result)
    {
        bool a = IsColonization(x as GPSMarkerViewModel), b = IsColonization(y as GPSMarkerViewModel);
        if (a != b)
            __result = a ? -1 : 1;
    }

    // ---- "over 5 km" in the distance column, where a plain "5.00 km" looks like the distance to something

    private static readonly ConditionalWeakTable<TextBlock, IDisposable> Limits = new();
    private static bool _installed;

    private static void Install()
    {
        if (_installed)
            return;
        _installed = true;
        // The list reuses its text blocks, so this follows what each one is showing. Column 1 is the distance.
        StyledElement.DataContextProperty.Changed.AddClassHandler<TextBlock>((text, e) =>
        {
            bool row = IsRow(e.NewValue as GPSMarkerViewModel);
            if (row || Limits.TryGetValue(text, out _))
                Hooks.Rows.Run(() =>
                {
                    ShowLimit(text, false);   // a reused text block may still carry the other row's words
                    ShowLimit(text, row && Grid.GetColumn(text) == 1, IsColonization(e.NewValue as GPSMarkerViewModel) ? "" : null);
                });
        });
    }

    /// <summary>Laid over the game's own text, which comes back when this is taken off.</summary>
    public static void ShowLimit(TextBlock text, bool show, string? words = null)
    {
        if (Limits.TryGetValue(text, out var shown))
        {
            if (show)
                return;
            Limits.Remove(text);
            shown.Dispose();
        }
        else if (show && text.SetValue(TextBlock.TextProperty, words ?? $"over {FarMarkers.MaxDistance / 1000:0.#} km", BindingPriority.Animation) is { } over)
            Limits.Add(text, over);
    }
}
