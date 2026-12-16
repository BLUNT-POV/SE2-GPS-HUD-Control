using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Media;
using Keen.Game2.Client.UI.Library.Controls.CustomControls.AdvancedTreeView;
using Keen.Game2.Client.UI.MapScreen;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Localization;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// The Ore category in the GPS screen, below System and Personal: one group per ore, nearest site first, mined-out
/// ones last and struck through. Rows are the remembered sites themselves (OreSites), so the screen's own show/hide
/// button, name and coordinates work on them. Delete marks a site as mined out, and again takes the mark off.
/// </summary>
internal static class OreRows
{
    /// <summary>GPSTreeCategoryViewModel.DisplayName has no setter; the header text changes with its content. Set by Hooks.</summary>
    public static FieldInfo? DisplayName;

    private interface IHeader
    {
        void Rename(string text);
    }

    private sealed class Category(LocKey key, int order) : GPSTreeCategoryViewModel(key, order), IHeader
    {
        public void Rename(string text) { OreRows.DisplayName!.SetValue(this, text); OnPropertyChanged(nameof(DisplayName)); }
    }

    private sealed class Group(LocKey key, int order, string kind) : GPSSystemGroupViewModel(key, order, _ => false), IHeader
    {
        public string Kind => kind;
        public void Rename(string text) { OreRows.DisplayName!.SetValue(this, text); OnPropertyChanged(nameof(DisplayName)); }
    }

    /// <summary>Everything belonging to one opened GPS screen. Attached to it, so the game disposes it along with the screen.</summary>
    private sealed class Screen
    {
        public required Category Ore;
        public readonly Dictionary<string, Group> Groups = new();
        public readonly Dictionary<OreMarker, GPSMarkerViewModel> Rows = new(ReferenceEqualityComparer.Instance);
        public bool Batch;   // many rows switching at once: refresh the headers once, at the end
    }

    private static readonly ConditionalWeakTable<GPSViewModel, Screen> Screens = new();

    /// <summary>Postfix on GPSViewModel.UpdateTreeItems: the list was just rebuilt, add the Ore category to it.</summary>
    public static void TreePostfix(GPSViewModel __instance, Entity ____player, AvaloniaList<ITreeItem> ____treeItems,
        string ____searchString, GPSMarkersConfiguration ____markersConfiguration)
    {
        Strikeout.Install();
        LocKey key = ____markersConfiguration.SystemMarkersCategoryKey;   // only to satisfy the constructor, Rename replaces it
        bool opened = !Screens.TryGetValue(__instance, out var screen);
        if (opened)
            Screens.Add(__instance, screen = new Screen { Ore = ListLayout.Remember(__instance.Attach(new Category(key, 2)), "Ore") });

        bool searching = !string.IsNullOrWhiteSpace(____searchString);
        var here = ____player.Data.GetWorldTransform().Position;
        var ore = screen!.Ore;
        ore.FilteredChildren.Clear();
        ore.IsSearching = searching;

        var sites = OreSites.All;
        int order = 0;
        foreach (var kind in sites.GroupBy(s => s.Kind).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            bool Matches(string text) => text.Contains(____searchString, StringComparison.OrdinalIgnoreCase);
            var found = kind.Where(s => !searching || Matches(s.Kind) || Matches(s.Name)).ToList();
            if (found.Count == 0)
                continue;
            // FixedOrder is set once, so a group made later would sort wrongly: make them in order, per set of ores.
            string groupKey = $"{order}|{kind.Key}";
            if (!screen.Groups.TryGetValue(groupKey, out var group))
                screen.Groups.Add(groupKey, group = ListLayout.Remember(__instance.Attach(new Group(key, order, kind.Key)), $"Ore/{kind.Key}"));
            order++;
            group.IsSearching = searching;
            group.FilteredChildren.Clear();
            foreach (var site in found)
            {
                if (!screen.Rows.TryGetValue(site, out var row))
                    screen.Rows.Add(site, row = CreateRow(__instance, screen, ____player, site));
                row.UpdateSortDistance(in here);
                group.FilteredChildren.Add(row);
            }
            group.NotifyContentChanged();
            ore.FilteredChildren.Add(group);
        }
        RefreshHeaders(screen);
        ore.NotifyContentChanged();
        if (!searching || ore.HasAnyVisibleChild)
            ____treeItems.Add(ore);
        if (opened)
            Log.Write($"GPS screen opened: Ore has {order} kinds, {sites.Length} sites, {sites.Count(s => !s.Hidden)} shown, {sites.Count(s => s.MinedOut)} mined out.");
    }

    private static GPSMarkerViewModel CreateRow(GPSViewModel view, Screen screen, Entity player, OreMarker site)
    {
        var row = view.Attach(new GPSMarkerViewModel(site, site.Name, player));
        row.PropertyChanged += (_, e) =>   // the row is this screen's own, so this ends with the screen
        {
            if (e.PropertyName == nameof(GPSMarkerViewModel.IsHiddenOnMap) && !screen.Batch)
                Hooks.Ore.Run(() => RefreshHeaders(screen));
        };
        return row;
    }

    /// <summary>"Iron (24, nearest 1.2 km, 20 shown, 3 mined out)". The headers have no bright/dim colours of their own.</summary>
    private static void RefreshHeaders(Screen screen)
    {
        int all = 0, allShown = 0, allMined = 0;
        foreach (var group in screen.Ore.FilteredChildren.OfType<Group>())
        {
            var rows = group.FilteredChildren.OfType<GPSMarkerViewModel>().ToList();
            var live = rows.Where(r => !IsMined(r)).ToList();
            int shown = live.Count(r => !r.GPSMarker.Hidden), mined = rows.Count - live.Count;
            all += live.Count;
            allShown += shown;
            allMined += mined;
            group.Rename(live.Count == 0
                ? $"{group.Kind} ({mined} mined out)"
                : $"{group.Kind} ({live.Count}, nearest {Kilometres(live.Min(r => r.SortDistance))}, {Shown(shown, live.Count)}{Mined(mined)})");
        }
        screen.Ore.Rename(all + allMined == 0 ? "Ore (none found yet)" : $"Ore ({all}, {Shown(allShown, all)}{Mined(allMined)})");
    }

    private static string Kilometres(float km) => km < 1 ? $"{km * 1000:0} m" : $"{km:0.0} km";
    private static string Shown(int shown, int all) => shown == 0 ? "hidden" : shown == all ? "shown" : $"{shown} shown";
    private static string Mined(int count) => count == 0 ? "" : $", {count} mined out";
    private static bool IsMined(GPSMarkerViewModel row) => row.GPSMarker is OreMarker { MinedOut: true };

    // ---- buttons

    /// <summary>Postfix on GPSViewModel.ToggleVisibility: the game's button only knows single markers, so do our groups here.
    /// A group's choice also decides whether new finds of that ore start on the HUD.</summary>
    public static void TogglePostfix(GPSViewModel __instance)
    {
        if (!Screens.TryGetValue(__instance, out var screen))
            return;
        var headers = __instance.SelectedTreeItems.OfType<IHeader>().ToList();
        if (headers.Count == 0)
            return;

        bool all = headers.Any(h => h is Category);
        var groups = all ? screen.Ore.FilteredChildren.OfType<Group>().ToList() : headers.OfType<Group>().ToList();
        var rows = groups.SelectMany(g => g.FilteredChildren).OfType<GPSMarkerViewModel>().Where(r => !IsMined(r)).ToList();

        // Marker rows selected together with a header were already switched by the game: follow them.
        var single = __instance.SelectedTreeItems.OfType<GPSMarkerViewModel>().FirstOrDefault();
        bool hide = single != null ? single.IsHiddenOnMap
            : rows.Count > 0 ? rows.Any(r => !r.GPSMarker.Hidden)
            : all || groups.Any(g => OreSites.ShowsNew(g.Kind));
        screen.Batch = true;
        try
        {
            foreach (var row in rows)
            {
                row.GPSMarker.Hidden = hide;
                row.GPSMarker.ShowOnMap = !hide;
            }
        }
        finally { screen.Batch = false; }
        // A search can leave sites out of the list: those keep their state, and so does the rule for new finds.
        if (!screen.Ore.IsSearching)
        {
            if (all) OreSites.SetShowsNew(null, !hide);
            else foreach (var group in groups) OreSites.SetShowsNew(group.Kind, !hide);
        }
        RefreshHeaders(screen);
        Log.Write($"Ore switched {(hide ? "off" : "on")}: {(all ? "all ore" : string.Join(", ", groups.Select(g => g.Kind)))}, {rows.Count} sites.");
    }

    /// <summary>Prefix on GPSViewModel.DeleteMarker: on an ore site, delete means mined out. The game's own code is
    /// skipped only then; it would look for the marker in the world's list, where ours never is.</summary>
    public static bool DeletePrefix(GPSViewModel __instance)
    {
        if (__instance.SelectedMarker?.GPSMarker is not OreMarker site)
            return true;
        Hooks.Ore.Run(() =>
        {
            OreSites.SetMinedOut(site, !site.MinedOut);
            Log.Write($"Ore site {(site.MinedOut ? "marked mined out" : "back in use")}: {site.Name}.");
            Strikeout.Refresh();
            if (!Screens.TryGetValue(__instance, out var screen) || !screen.Rows.TryGetValue(site, out var row))
                return;
            foreach (var group in screen.Ore.FilteredChildren.OfType<Group>())
                if (group.FilteredChildren.Remove(row))   // out and in again: the list only re-sorts on a change
                    group.FilteredChildren.Add(row);
            RefreshHeaders(screen);
        });
        return false;
    }

    /// <summary>Postfix on GPSMarkerViewModel.IsReadOnly (getter): normal bright/dim colours instead of always grey.</summary>
    public static void ReadOnlyPostfix(GPSMarkerViewModel __instance, ref bool __result)
    {
        if (__result && __instance.GPSMarker is OreMarker)
            __result = false;
    }

    /// <summary>Postfix on GPSMarkerComparer.Compare: sites of one ore share a name, so always nearest first, mined out last.</summary>
    public static void ComparePostfix(object? x, object? y, ref int __result)
    {
        if (x is GPSMarkerViewModel { GPSMarker: OreMarker a } rowA && y is GPSMarkerViewModel { GPSMarker: OreMarker b } rowB && !ReferenceEquals(a, b))
            __result = a.MinedOut != b.MinedOut ? a.MinedOut.CompareTo(b.MinedOut) : rowA.SortDistance.CompareTo(rowB.SortDistance);
    }

    /// <summary>Draws the line through a mined-out site's row. The list reuses its text blocks while scrolling, so this
    /// follows what each one is showing.</summary>
    private static class Strikeout
    {
        private static readonly List<WeakReference<TextBlock>> Shown = new();   // text blocks showing an ore site
        private static bool _installed, _logged;

        public static void Install()
        {
            if (_installed)
                return;
            _installed = true;
            StyledElement.DataContextProperty.Changed.AddClassHandler<TextBlock>((text, e) =>
            {
                bool ore = e.NewValue is GPSMarkerViewModel { GPSMarker: OreMarker };
                if (ore || ReferenceEquals(text.TextDecorations, TextDecorations.Strikethrough))
                    Hooks.Ore.Run(() =>
                    {
                        if (ore && !Shown.Any(w => w.TryGetTarget(out var t) && ReferenceEquals(t, text)))
                            Shown.Add(new(text));
                        Apply(text);
                    });
            });
        }

        public static void Refresh()
        {
            Shown.RemoveAll(w => !w.TryGetTarget(out _));
            foreach (var w in Shown.ToArray())
                if (w.TryGetTarget(out var text))
                    Apply(text);
        }

        private static void Apply(TextBlock text)
        {
            bool strike = text.DataContext is GPSMarkerViewModel { GPSMarker: OreMarker { MinedOut: true } };
            if (strike)
            {
                text.TextDecorations = TextDecorations.Strikethrough;
                if (!_logged)
                {
                    _logged = true;
                    Log.Write("Strikeout drawn on a mined-out row.");
                }
            }
            else if (ReferenceEquals(text.TextDecorations, TextDecorations.Strikethrough))
                text.ClearValue(TextBlock.TextDecorationsProperty);
        }
    }
}
