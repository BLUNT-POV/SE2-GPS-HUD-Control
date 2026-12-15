using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Keen.Game2.Client.UI.Shared.Mission.ColonizationNotification;
using Keen.Game2.Client.UI.Shared.Mission.MissionObjectives;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// The mission text goes with the mission markers: when every mission marker is switched off in the GPS
/// list, the objective box and the colonization progress bar leave the HUD too, and come back with them.
/// The two boxes are found in the game window and made see-through, the way the game's own panel switch
/// hides the objective box. (That switch, ToggleableUIClientSessionComponent.IsVisible, was tried first:
/// a hook on it never fired in game.)
/// </summary>
internal static class MissionText
{
    private static volatile bool _hide;

    // UI thread only.
    private static readonly List<Control> Boxes = new();
    private static bool _applied;
    private static int _loggedCount = -1;

    /// <summary>Called from the HUD draw with the mission markers' state; only a change does anything.</summary>
    public static void Follow(bool markersOff)
    {
        if (_hide == markersOff)
            return;
        _hide = markersOff;
        Dispatcher.UIThread.Post(() => Hooks.Text.Run(Apply));
    }

    /// <summary>1 Hz: the game can build the boxes again (new objective, another world) while they should be hidden.</summary>
    public static void Tick()
    {
        if (_hide)
            Dispatcher.UIThread.Post(() => Hooks.Text.Run(Apply));
    }

    private static void Apply()
    {
        bool hide = _hide;
        if (Boxes.Count < 2 || Boxes.Any(b => b.GetVisualRoot() == null))
            Find();
        foreach (var box in Boxes)
        {
            if (hide)
            {
                box.Opacity = 0;
                box.IsHitTestVisible = false;
            }
            else
            {
                box.ClearValue(Visual.OpacityProperty);
                box.ClearValue(InputElement.IsHitTestVisibleProperty);
            }
        }
        if (hide != _applied || Boxes.Count != _loggedCount)
        {
            _applied = hide;
            _loggedCount = Boxes.Count;
            Log.Write($"Mission text {(hide ? "hidden" : "shown")} with the mission markers: {Boxes.Count} of 2 boxes found on screen.");
        }
    }

    private static void Find()
    {
        foreach (var old in Boxes)   // never leave a box we lose track of see-through
        {
            old.ClearValue(Visual.OpacityProperty);
            old.ClearValue(InputElement.IsHitTestVisibleProperty);
        }
        Boxes.Clear();
        if ((Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow is { } window)
            Boxes.AddRange(window.GetVisualDescendants().OfType<Control>().Where(c => c is MissionObjectivesPanel or ColonizationNotificationView));
    }
}