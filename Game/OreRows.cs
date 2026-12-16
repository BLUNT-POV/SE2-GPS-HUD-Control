using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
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

    private const string PoiName = "Points of Interest";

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
        public required Group Poi;
        public readonly Dictionary<string, Group> Groups = new();
        public readonly Dictionary<SiteMarker, GPSMarkerViewModel> Rows = new(ReferenceEqualityComparer.Instance);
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
            Screens.Add(__instance, screen = new Screen
            {
                Ore = ListLayout.Remember(__instance.Attach(new Category(key, 2)), "Ore"),
                Poi = ListLayout.Remember(__instance.Attach(new Group(key, 3, PoiName)), "System/Points of Interest"),
            });

        bool searching = !string.IsNullOrWhiteSpace(____searchString);
        var here = ____player.Data.GetWorldTransform().Position;
        var ore = screen!.Ore;
        ore.FilteredChildren.Clear();
        ore.IsSearching = searching;

        var sites = OreSites.All.Where(s => !s.Poi).ToArray();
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
                var row = RowOf(__instance, screen, ____player, site);
                row.UpdateSortDistance(in here);
                group.FilteredChildren.Add(row);
            }
            group.NotifyContentChanged();
            ore.FilteredChildren.Add(group);
        }
        FillPoi(__instance, screen, ____player, ____treeItems, ____searchString);
        RefreshHeaders(screen);
        ore.NotifyContentChanged();
        if (!searching || ore.HasAnyVisibleChild)
            ____treeItems.Add(ore);
        if (opened)
            Log.Write($"GPS screen opened: Ore has {order} kinds, {sites.Length} sites, {sites.Count(s => !s.Hidden)} shown, {sites.Count(s => s.Done)} mined out; {OreSites.All.Count(s => s.Poi)} points of interest.");
    }

    /// <summary>Points of Interest, a group under System next to Contracts.</summary>
    private static void FillPoi(GPSViewModel view, Screen screen, Entity player, AvaloniaList<ITreeItem> tree, string search)
    {
        bool searching = !string.IsNullOrWhiteSpace(search);
        var here = player.Data.GetWorldTransform().Position;
        var poi = screen.Poi;
        poi.IsSearching = searching;
        poi.FilteredChildren.Clear();
        foreach (var site in OreSites.All.Where(s => s.Poi && (!searching || s.Name.Contains(search, StringComparison.OrdinalIgnoreCase))))
        {
            var row = RowOf(view, screen, player, site);
            row.UpdateSortDistance(in here);
            poi.FilteredChildren.Add(row);
        }
        poi.NotifyContentChanged();
        if (searching && poi.FilteredChildren.Count == 0)
            return;
        var system = view.SystemCategory;
        system.FilteredChildren.Add(poi);
        system.NotifyContentChanged();
        if (!tree.Contains(system))
            tree.Add(system);
    }

    /// <summary>Whether this header is Points of Interest (ListLayout puts it after Contracts).</summary>
    public static bool IsPoi(object? header) => header is Group { Kind: PoiName };
    /// <summary>The Ore header or one of the ore types under it.</summary>
    public static bool IsOre(object? header) => header is Category || (header is Group && !IsPoi(header));

    private static GPSMarkerViewModel RowOf(GPSViewModel view, Screen screen, Entity player, SiteMarker site)
    {
        if (!screen.Rows.TryGetValue(site, out var row))
            screen.Rows.Add(site, row = CreateRow(view, screen, player, site));
        return row;
    }

    private static GPSMarkerViewModel CreateRow(GPSViewModel view, Screen screen, Entity player, SiteMarker site)
    {
        var row = view.Attach(new GPSMarkerViewModel(site, site.Name, player));
        row.PropertyChanged += (_, e) =>   // the row is this screen's own, so this ends with the screen
        {
            if (e.PropertyName == nameof(GPSMarkerViewModel.IsHiddenOnMap) && !screen.Batch)
                Hooks.Ore.Run(() => RefreshHeaders(screen));
        };
        return row;
    }

    /// <summary>"Iron (24, 1.2 km, 20 shown, 3 mined out)": how many, the nearest one, how many of them are on the HUD. The headers have no bright/dim colours of their own.</summary>
    private static void RefreshHeaders(Screen screen)
    {
        int all = 0, allShown = 0, allDone = 0;
        foreach (var group in screen.Ore.FilteredChildren.OfType<Group>())
        {
            var (live, shown, done) = Describe(group, "mined out");
            all += live;
            allShown += shown;
            allDone += done;
        }
        screen.Ore.Rename(all + allDone == 0 ? "Ore (none found yet)" : $"Ore ({all}{Shown(allShown, all)}{Done(allDone, "mined out")})");
        Describe(screen.Poi, "visited");
    }

    private static (int Live, int Shown, int Done) Describe(Group group, string doneWord)
    {
        var rows = group.FilteredChildren.OfType<GPSMarkerViewModel>().ToList();
        var live = rows.Where(r => !IsDone(r)).ToList();
        int shown = live.Count(r => !r.GPSMarker.Hidden), done = rows.Count - live.Count;
        group.Rename(rows.Count == 0 ? $"{group.Kind} (none found yet)"
            : live.Count == 0 ? $"{group.Kind} ({done} {doneWord})"
            : $"{group.Kind} ({live.Count}, {Kilometres(live.Min(r => r.SortDistance))}{Shown(shown, live.Count)}{Done(done, doneWord)})");
        return (live.Count, shown, done);
    }

    private static string Kilometres(float km) => km < 1 ? $"{km * 1000:0} m" : $"{km:0.0} km";
    private static string Shown(int shown, int all) => shown == all ? "" : shown == 0 ? ", hidden" : $", {shown} shown";
    private static string Done(int count, string word) => count == 0 ? "" : $", {count} {word}";
    private static bool IsDone(GPSMarkerViewModel row) => row.GPSMarker is SiteMarker { Done: true };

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
        var groups = headers.OfType<Group>().Concat(all ? screen.Ore.FilteredChildren.OfType<Group>() : []).Distinct().ToList();
        var rows = groups.SelectMany(g => g.FilteredChildren).OfType<GPSMarkerViewModel>().Where(r => !IsDone(r)).ToList();

        // Marker rows selected together with a header were already switched by the game: follow them.
        var single = __instance.SelectedTreeItems.OfType<GPSMarkerViewModel>().FirstOrDefault();
        bool hide = single != null ? single.IsHiddenOnMap
            : rows.Count > 0 ? rows.Any(r => !r.GPSMarker.Hidden)
            : all || groups.Any(g => IsPoi(g) ? OreSites.ShowsNewPoi : OreSites.ShowsNew(g.Kind));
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
            if (groups.Contains(screen.Poi)) OreSites.ShowsNewPoi = !hide;
            if (all) OreSites.SetShowsNew(null, !hide);
            else foreach (var group in groups.Where(g => !IsPoi(g))) OreSites.SetShowsNew(group.Kind, !hide);
        }
        RefreshHeaders(screen);
        Log.Write($"Sites switched {(hide ? "off" : "on")}: {(all ? "all ore" : string.Join(", ", groups.Select(g => g.Kind)))}, {rows.Count} sites.");
    }

    /// <summary>Prefix on GPSViewModel.DeleteMarker: on an ore site, delete means mined out. The game's own code is
    /// skipped only then; it would look for the marker in the world's list, where ours never is.</summary>
    public static bool DeletePrefix(GPSViewModel __instance)
    {
        if (__instance.SelectedMarker?.GPSMarker is not SiteMarker site)
            return true;
        Hooks.Ore.Run(() =>
        {
            OreSites.SetDone(site, !site.Done);
            Log.Write($"{(site.Poi ? "Point of interest" : "Ore site")} {(site.Done ? (site.Poi ? "visited" : "marked mined out") : "back in use")}: {site.Name}.");
            Strikeout.Refresh();
            MinedButton.Apply(site);
            if (!Screens.TryGetValue(__instance, out var screen) || !screen.Rows.TryGetValue(site, out var row))
                return;
            foreach (var group in screen.Ore.FilteredChildren.OfType<Group>().Append(screen.Poi))
                if (group.FilteredChildren.Remove(row))   // out and in again: the list only re-sorts on a change
                    group.FilteredChildren.Add(row);
            RefreshHeaders(screen);
        });
        return false;
    }

    /// <summary>Postfix on GPSViewModel.SelectedMarker (setter): the delete button says what it does to the selected row.</summary>
    public static void SelectPostfix(GPSViewModel __instance)
    {
        if (__instance.SelectedMarker?.GPSMarker is SiteMarker || MinedButton.Changed)   // later: the panel it sits in appears with the selection
            Dispatcher.UIThread.Post(() => Hooks.Ore.Run(() => MinedButton.Apply(__instance.SelectedMarker?.GPSMarker as SiteMarker)));
    }

    /// <summary>Postfix on GPSMarkerViewModel.IsReadOnly (getter): normal bright/dim colours instead of always grey.</summary>
    public static void ReadOnlyPostfix(GPSMarkerViewModel __instance, ref bool __result)
    {
        if (__result && __instance.GPSMarker is SiteMarker)
            __result = false;
    }

    /// <summary>Postfix on GPSMarkerComparer.Compare: sites of one ore share a name, so always nearest first, mined out last.</summary>
    public static void ComparePostfix(object? x, object? y, ref int __result)
    {
        if (x is GPSMarkerViewModel { GPSMarker: SiteMarker a } rowA && y is GPSMarkerViewModel { GPSMarker: SiteMarker b } rowB && !ReferenceEquals(a, b))
            __result = a.Done != b.Done ? a.Done.CompareTo(b.Done) : rowA.SortDistance.CompareTo(rowB.SortDistance);
    }

    /// <summary>The details panel's delete button. For an ore site its bin icon makes way for the words "Mined out" or
    /// "Put back"; for every other marker it is the game's own again.</summary>
    private static class MinedButton
    {
        private static WeakReference<Button>? _button;
        private static object? _icon, _tip;
        private static bool _logged;

        public static bool Changed { get; private set; }

        public static void Apply(SiteMarker? site)
        {
            Button? button = null;
            if (_button?.TryGetTarget(out button) != true || button!.GetVisualRoot() == null)
            {   // first use, or the game built the screen again
                Changed = false;
                _button = null;
                button = site == null ? null : (Strikeout.AnyRow()?.GetVisualRoot() as Visual)?.GetVisualDescendants().OfType<Button>()
                    .FirstOrDefault(b => b.Content is Image image && image.Classes.Contains("DeleteMarker"));
                if (!_logged && site != null)
                {
                    _logged = true;
                    Log.Write($"Mined out button: {(button == null ? "NOT FOUND, the bin icon stays" : "found")}.");
                }
                if (button == null)
                    return;
                _button = new(button);
                _icon = button.Content;
                _tip = ToolTip.GetTip(button);
            }
            if (site != null)
            {
                var label = new TextBlock
                {
                    Text = site.Done ? "Put back" : site.Poi ? "Visited" : "Mined out",
                    Margin = new Thickness(8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                if (button!.TryFindResource("HighContrast", out var brush) && brush is IBrush text)
                    label.Foreground = text;
                button!.Width = double.NaN;
                button.SetCurrentValue(ContentControl.ContentProperty, label);
                button.SetCurrentValue(ToolTip.TipProperty, site.Done
                    ? "Show this place again" : "Done here: strike it out and take it off the HUD");
                Changed = true;
            }
            else if (Changed)
            {
                button!.ClearValue(Layoutable.WidthProperty);
                button.SetCurrentValue(ContentControl.ContentProperty, _icon);
                button.SetCurrentValue(ToolTip.TipProperty, _tip);
                Changed = false;
            }
        }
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
                bool ore = e.NewValue is GPSMarkerViewModel { GPSMarker: SiteMarker };
                if (ore || ReferenceEquals(text.TextDecorations, TextDecorations.Strikethrough))
                    Hooks.Ore.Run(() =>
                    {
                        if (ore && !Shown.Any(w => w.TryGetTarget(out var t) && ReferenceEquals(t, text)))
                            Shown.Add(new(text));
                        Apply(text);
                    });
            });
        }

        /// <summary>Any row now on screen, as a way into the GPS screen's controls.</summary>
        public static TextBlock? AnyRow()
            => Shown.Select(w => w.TryGetTarget(out var t) ? t : null).FirstOrDefault(t => t?.GetVisualRoot() != null);

        public static void Refresh()
        {
            Shown.RemoveAll(w => !w.TryGetTarget(out _));
            foreach (var w in Shown.ToArray())
                if (w.TryGetTarget(out var text))
                    Apply(text);
        }

        private static void Apply(TextBlock text)
        {
            bool strike = text.DataContext is GPSMarkerViewModel { GPSMarker: SiteMarker { Done: true } };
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
