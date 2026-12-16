using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;
using Keen.Game2.Client.UI.Library.Controls.CustomControls.AdvancedTreeView;
using Keen.Game2.Client.UI.MapScreen;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// The GPS list's headers in the colour of their HUD icons. Only headers: in the rows, bright and dim already mean
/// shown and hidden. System, Distant blocks and the player's own groups keep the game's colour.
/// </summary>
internal static class HeaderColors
{
    public static readonly Color Ore = Color.FromRgb(20, 165, 165), Poi = Color.FromRgb(195, 125, 240),
        Contracts = Color.FromRgb(224, 138, 13), Personal = Color.FromRgb(125, 165, 240);

    private const string Label = "gps-control-";
    private static readonly Color[] All = [Ore, Poi, Contracts, Personal];
    private static readonly ConditionalWeakTable<GPSItemEntry, object> Styled = new();
    private static bool _installed;
    private static readonly HashSet<Color> Logged = new();

    /// <summary>Postfix on GPSViewModel.UpdateTreeItems: runs before the list makes its first header.</summary>
    public static void TreePostfix()
    {
        if (_installed)
            return;
        _installed = true;
        // The list reuses its header controls, so this follows what each one is showing.
        StyledElement.DataContextProperty.Changed.AddClassHandler<GPSItemEntry>((entry, e) => Hooks.Colors.Run(() => Apply(entry, For(e.NewValue))));
    }

    public static Color? For(object? header) => header switch
    {
        GPSSystemGroupViewModel group => OreRows.IsPoi(group) ? Poi : OreRows.IsOre(group) ? Ore : group.FixedOrder == 1 ? Contracts : null,
        GPSTreeCategoryViewModel category => OreRows.IsOre(category) ? Ore : category.FixedOrder == 0 ? Personal : null,
        _ => null,
    };

    /// <summary>Each header control gets one style per color, once, and a class that says which one applies: taking a
    /// style off again does not reach the text. A style on the header itself goes before the game's; the header under
    /// the mouse is left to the game, which lights it up.</summary>
    public static void Apply(GPSItemEntry entry, Color? color)
    {
        if (color != null && !Styled.TryGetValue(entry, out _))
        {
            Styled.Add(entry, Styled);
            foreach (var c in All)
            {
                var style = new Style(x => x.OfType<AdvancedTreeViewItem>().Not(i => i.Class(":pointerover"))
                    .Descendant().OfType<GPSItemEntry>().Class(Label + c).Descendant().OfType<TextBox>());
                style.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(c)));
                entry.Styles.Add(style);
            }
        }
        foreach (var c in All)
            entry.Classes.Set(Label + c, c == color);
        if (color is { } now && Logged.Add(now))
            Log.Write($"Header colored {now}.");
    }
}
