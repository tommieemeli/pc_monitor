using System.Text.Json;

namespace PcMonitor.Data;

/// <summary>
/// Käyttäjän omat nimet antureille (esim. "Fan #2" → "Pumppu").
/// Tallennetaan %AppData%\PcMonitor\labels.json.
/// </summary>
public sealed class Labels
{
    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PcMonitor", "labels.json");

    readonly object _lock = new();
    Dictionary<string, string> _map = new();

    public static Labels Load()
    {
        var l = new Labels();
        try
        {
            if (File.Exists(FilePath))
                l._map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(FilePath)) ?? new();
        }
        catch { /* rikkinäinen tiedosto → aloitetaan tyhjästä */ }
        return l;
    }

    public string? Get(string key)
    {
        lock (_lock) return _map.TryGetValue(key, out var v) ? v : null;
    }

    public void Set(string key, string? name)
    {
        lock (_lock)
        {
            if (string.IsNullOrWhiteSpace(name)) _map.Remove(key);
            else _map[key] = name.Trim();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(_map, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { /* tallennus ei kriittinen */ }
        }
    }
}
