using System.Text.Json;
using SE2Core;

namespace SE2GPSControl;

/// <summary>Which far-away markers the player has hidden and which GPS list headers are minimized. Kept in
/// settings.json next to the plugin DLL, so it belongs to the player, not to a world or save.</summary>
internal static class FarSettings
{
    private sealed class Data
    {
        public bool HideBlocks { get; set; } = true;
        public bool HideAntennas { get; set; }
        public SortedSet<string> Minimized { get; set; } = [];
    }

    private static readonly object Lock = new();
    private static readonly Data Current = Load();

    private static string FilePath =>
        Path.Combine(Path.GetDirectoryName(typeof(FarSettings).Assembly.Location) ?? AppContext.BaseDirectory, "settings.json");

    public static bool HideBlocks { get => Current.HideBlocks; set => SetHidden(() => Current.HideBlocks = value); }
    public static bool HideAntennas { get => Current.HideAntennas; set => SetHidden(() => Current.HideAntennas = value); }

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
            Log.Write($"Far markers hidden: blocks {Current.HideBlocks}, antennas {Current.HideAntennas}.");
            Save();
        }
    }

    private static void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) { Log.Write($"settings.json not saved: {ex.Message}"); }
    }
}
