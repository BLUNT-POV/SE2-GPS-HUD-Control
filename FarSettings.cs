using System.Text.Json;
using SE2Core;

namespace SE2GPSControl;

/// <summary>Which far-away markers the player has hidden. Kept in settings.json next to the plugin DLL,
/// so it belongs to the player, not to a world or save.</summary>
internal static class FarSettings
{
    private sealed class Data
    {
        public bool HideOre { get; set; } = true;
        public bool HideBlocks { get; set; } = true;
        public bool HideAntennas { get; set; }
    }

    private static readonly object Lock = new();
    private static readonly Data Current = Load();

    private static string FilePath =>
        Path.Combine(Path.GetDirectoryName(typeof(FarSettings).Assembly.Location) ?? AppContext.BaseDirectory, "settings.json");

    public static bool HideOre { get => Current.HideOre; set => Set(() => Current.HideOre = value); }
    public static bool HideBlocks { get => Current.HideBlocks; set => Set(() => Current.HideBlocks = value); }
    public static bool HideAntennas { get => Current.HideAntennas; set => Set(() => Current.HideAntennas = value); }

    private static Data Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath)) ?? new Data();
        }
        catch (Exception ex) { Log.Write($"settings.json unreadable, using defaults: {ex.Message}"); }
        return new Data();
    }

    private static void Set(Action change)
    {
        lock (Lock)
        {
            change();
            Log.Write($"Far markers hidden: ore {Current.HideOre}, blocks {Current.HideBlocks}, antennas {Current.HideAntennas}.");
            try { File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true })); }
            catch (Exception ex) { Log.Write($"settings.json not saved: {ex.Message}"); }
        }
    }
}