using System.Runtime.CompilerServices;
using Keen.Game2.Client.UI.MapScreen;
using Keen.VRage.Core.Game.Data;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// The GPS list's top level: System first, then Personal, then Ore, and which headers are minimized.
/// The game builds these headers anew, all open, every time the screen opens; the choice is kept in
/// settings.json. The player's own groups inside Personal are left to the game, which tracks those itself.
/// </summary>
internal static class ListLayout
{
    private static readonly ConditionalWeakTable<GPSViewModel, object> Restored = new();

    /// <summary>Postfix on GPSViewModel.UpdateTreeItems: once per opened screen, minimize what was minimized before.</summary>
    public static void TreePostfix(GPSViewModel __instance, GPSSystemGroupViewModel[] ____systemGroups)
    {
        if (Restored.TryGetValue(__instance, out _))
            return;
        Restored.Add(__instance, Restored);
        Remember(__instance.SystemCategory, "System");
        Remember(__instance.PersonalCategory, "Personal");
        foreach (var group in ____systemGroups)
            Remember(group, $"System/{group.FixedOrder}");
    }

    /// <summary>Postfix on GPSMarkerComparer.Compare. Only top-level headers: groups inside them keep the game's order.</summary>
    public static void ComparePostfix(object? x, object? y, ref int __result)
    {
        if (x is GPSTreeCategoryViewModel a and not GPSSystemGroupViewModel
            && y is GPSTreeCategoryViewModel b and not GPSSystemGroupViewModel && !ReferenceEquals(a, b))
            __result = Place(a).CompareTo(Place(b));
        else if (OreRows.IsPoi(x) != OreRows.IsPoi(y) && x is GPSTreeCategoryViewModel h && y is GPSTreeCategoryViewModel k)
            __result = OreRows.IsPoi(x) ? (k.FixedOrder <= 1 ? 1 : -1) : (h.FixedOrder <= 1 ? -1 : 1);   // backpack 0, contracts 1, fast travel 2
    }

    // The game's own order is Personal 0, System 1. Ore is made with 2.
    private static int Place(GPSTreeCategoryViewModel header) => header.FixedOrder switch { 1 => 0, 0 => 1, var other => other };

    /// <summary>Puts a header back as the player left it, and saves it when the player opens or minimizes it.</summary>
    public static T Remember<T>(T header, string name) where T : GPSTreeCategoryViewModel
    {
        header.IsExpanded = !FarSettings.IsMinimized(name);
        header.PropertyChanged += (_, e) =>
        {   // a search opens everything for as long as it lasts, which is not the player's choice
            if (e.PropertyName == nameof(GPSTreeCategoryViewModel.IsExpanded) && !header.IsSearching)
                FarSettings.SetMinimized(name, !header.IsExpanded);
        };
        return header;
    }
}
