using System.Text.Json;
using SE2Core;

namespace SE2GPSControl;

/// <summary>Which far-away markers the player has hidden, whether the Colonization Progress banner is hidden, which GPS list headers are minimized and the sizes of the HUD icons and of the game's HUD.
/// Kept in settings.json next to the plugin DLL, so it belongs to the player, not to a world or save.</summary>
internal static class FarSettings
{
    private sealed class Data
    {
        public bool HideBlocks { get; set; } = true;
        public bool HideColonization { get; set; }
        public int IconPercent { get; set; } = 100;
        public int HudPercent { get; set; } = 100;
        public SortedSet<string> Minimized { get; set; } = [];
    }

    private static readonly object Lock = new();
    private static readonly Data Current = Load();

    private static string FilePath =>
        Path.Combine(Path.GetDirectoryName(typeof(FarSettings).Assembly.Location) ?? AppContext.BaseDirectory, "settings.json");

    public static bool HideBlocks { get => Current.HideBlocks; set => SetHidden(() => Current.HideBlocks = value); }

    public static bool HideColonization
    {
        get => Current.HideColonization;
        set
        {
            lock (Lock)
            {
                Current.HideColonization = value;
                Log.Write($"Colonization Progress banner switched {(value ? "off" : "on")} in the GPS list.");
                Save();
            }
        }
    }

    /// <summary>100, 75 or 50.</summary>
    public static int IconPercent
    {
        get => Current.IconPercent;
        set
        {
            lock (Lock)
            {
                Current.IconPercent = value;
                Log.Write($"HUD icon size: {value} %.");
                Save();
            }
        }
    }

    /// <summary>100, 75 or 50.</summary>
    public static int HudPercent
    {
        get => Current.HudPercent;
        set
        {
            lock (Lock)
            {
                Current.HudPercent = value;
                Save();
            }
        }
    }

    public static bool IsMinimized(string header)
    {
        lock (Lock)
            return Current.Minimized.Contains(header);
    }

    /// <summary>The list raises this for many reasons; only a real change is logged and saved.</summary>
    public static void SetMinimized(string header, bool minimized)
    {
        lock (Lock)
        {
            if (minimized ? !Current.Minimized.Add(header) : !Current.Minimized.Remove(header))
                return;
            Log.Write($"GPS list: {header} {(minimized ? "minimized" : "opened")}.");
            Save();
        }
    }

    private static Data Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var data = JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath)) ?? new Data();
                data.Minimized ??= [];
                if (data.IconPercent is not (100 or 75 or 50))
                    data.IconPercent = 100;
                if (data.HudPercent is not (100 or 75 or 50))
                    data.HudPercent = 100;
                return data;
            }
        }
        catch (Exception ex) { Log.Write($"settings.json unreadable, using defaults: {ex.Message}"); }
        return new Data();
    }

    private static void SetHidden(Action change)
    {
        lock (Lock)
        {
            change();
            Log.Write($"Far markers hidden: blocks {Current.HideBlocks}.");
            Save();
        }
    }

    private static void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) { Log.Write($"settings.json not saved: {ex.Message}"); }
    }
}
