using System.Reflection;
using Avalonia.Controls;
using Keen.VRage.Core;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace SE2GPSControl.Game;

/// <summary>
/// NEXT 3 (user 2026-12-21): the game's contextual hint box ("Press N to activate night vision" and the like) is
/// hidden while the terminal menu (I screen: Character/Grid/Build/Contracts/Trade/Map) is open, and comes back when
/// the menu closes. Outside the menu nothing changes. The box is shown by ContextualHintsSessionComponent through the
/// HUD notification screen; its hint list is left alone, only the box on screen is taken down while the menu is open.
/// </summary>
internal static class HintOverMenu
{
    public static MethodBase? Update, Hide;

    private static volatile bool _menuOpen;
    private static WeakReference<object>? _hints;

    /// <summary>Postfix on TerminalScreen.InitializeComponent (the screen is built once and reused).</summary>
    public static void TerminalPostfix(ContentControl __instance)
    {
        __instance.AttachedToVisualTree += (_, _) => SetOpen(true);
        __instance.DetachedFromVisualTree += (_, _) => SetOpen(false);
    }

    /// <summary>Postfix on ContextualHintsSessionComponent.UpdateNotification (engine thread).</summary>
    public static void UpdatePostfix(object __instance)
    {
        _hints = new WeakReference<object>(__instance);
        if (_menuOpen)
            Hide?.Invoke(__instance, null);
    }

    // UI thread: hand the change to the engine thread, where the hint component lives.
    private static void SetOpen(bool open)
    {
        _menuOpen = open;
        Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() => Hooks.Hint.Run(() =>
        {
            if (_hints == null || !_hints.TryGetTarget(out var hints))
                return;
            // Open: take the box down. Closed: the game shows its newest hint again (nothing if none is active).
            (open ? Hide : Update)?.Invoke(hints, null);
            Log.Write(open ? "Hint box hidden (menu open)." : "Hint box back (menu closed).");
        }));
    }
}
