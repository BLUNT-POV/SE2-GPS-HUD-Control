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
/// list, the objective box leaves the HUD too, and comes back with them.
/// The colonization progress bar is separate (user 2026-12-22): only its own row in the GPS list shows or hides it.
/// The two boxes are found in the game window and made see-through, the way the game's own panel switch
/// hides the objective box. (That switch, ToggleableUIClientSessionComponent.IsVisible, was tried first:
/// a hook on it never fired in game.)
/// </summary>
internal static class MissionText
{
    private static volatile bool _hide;

    // UI thread only.
    private static readonly List<Control> Boxes = new();
    private static string _logged = "";

    /// <summary>Called from the HUD draw with the mission markers' state; only a change does anything.</summary>
    public static void Follow(bool markersOff)
    {
        if (_hide == markersOff)
            return;
        _hide = markersOff;
        Refresh();
    }

    /// <summary>The Colonization Progress row was switched, or the mission markers' state changed.</summary>
    public static void Refresh() => Dispatcher.UIThread.Post(() => Hooks.Text.Run(Apply));

    /// <summary>1 Hz: the game can build the boxes again (new objective, another world) while they should be hidden.</summary>
    public static void Tick()
    {
        // The saved switch is there from the start, so wait for a HUD screen: see HudSize about posting before the UI exists.
        if (_hide || (FarSettings.HideColonization && HudSize.HudBuilt))
            Refresh();
    }

    private static void Apply()
    {
        bool objectives = _hide, colonization = FarSettings.HideColonization;
        if (Boxes.Count < 2 || Boxes.Any(b => b.GetVisualRoot() == null))
            Find();
        foreach (var box in Boxes)
        {
            if (box is ColonizationNotificationView ? colonization : objectives)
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
        string state = $"Mission text: objectives {(objectives ? "hidden" : "shown")}, colonization progress {(colonization ? "hidden" : "shown")}; "
            + $"found on screen: objectives {Boxes.Count(b => b is MissionObjectivesPanel)}, colonization {Boxes.Count(b => b is ColonizationNotificationView)}.";
        if (state != _logged)
        {
            _logged = state;
            Log.Write(state);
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