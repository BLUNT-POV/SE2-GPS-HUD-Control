using System.Text.Json;
using SE2Core;

namespace SE2GPSControl;

/// <summary>What is kept about a world's ore: the found sites, and whether new finds start on the HUD.
/// One file per world, named after its save folder, in ore-sites\ next to the plugin DLL.</summary>
internal sealed class OreFile
{
    public sealed class Site
    {
        public string Kind { get; set; } = "";
        public string Name { get; set; } = "";
        public double[] Found { get; set; } = [];
        public double[] Position { get; set; } = [];
        public Guid Material { get; set; }
        public bool Hidden { get; set; }
        public bool MinedOut { get; set; }                       // for a point of interest: visited
        public bool Poi { get; set; }
    }

    public bool ShowNew { get; set; } = true;                         // the Ore header's last show/hide
    public bool ShowNewPoi { get; set; } = true;                      // the same for Points of Interest
    public Dictionary<string, bool> ShowNewOf { get; set; } = new();  // an ore type's own last show/hide
    public List<Site> Sites { get; set; } = [];

    private static readonly object WriteLock = new();

    public static string PathFor(string world)
        => Path.Combine(Path.GetDirectoryName(typeof(OreFile).Assembly.Location) ?? AppContext.BaseDirectory, "ore-sites", string.Join("_", world.Split(Path.GetInvalidFileNameChars())) + ".json");

    /// <summary>Null when there is nothing to load. An unreadable file is set aside, never overwritten.</summary>
    public static OreFile? Load(string world)
    {
        string path = PathFor(world);
        if (!File.Exists(path))
            return null;
        try
        {
            var file = JsonSerializer.Deserialize<OreFile>(File.ReadAllText(path));
            file?.Sites.RemoveAll(s => s.Found.Length != 3 || s.Position.Length != 3 || s.Kind.Length == 0);
            return file;
        }
        catch (Exception ex)
        {
            Log.Write($"Ore file unreadable, set aside as .bad: {ex.Message}");
            try { File.Move(path, path + ".bad", true); } catch { }
            return null;
        }
    }

    public void Save(string world)
    {
        lock (WriteLock)
        {
            try
            {
                string path = PathFor(world);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(path + ".tmp", path, true);   // a crash half way leaves the old file whole
            }
            catch (Exception ex) { Log.Write($"Ore file not saved: {ex.Message}"); }
        }
    }
}
