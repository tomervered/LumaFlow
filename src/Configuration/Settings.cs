using System.Security.Cryptography;
using System.Text.Json.Serialization;
using LumaFlow.Configuration;
using LumaFlow.Security;

namespace LumaFlow;

public sealed class Settings
{
    public string Token { get; set; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    public int Port { get; set; } = AppOptions.DefaultPort;
    public bool LanEnabled
    {
        get; set;
    }
    public Lighting Lighting { get; set; } = new();
    public Dictionary<string, FanRule> FanPresets { get; set; } = new();
    public Dictionary<string, string> FanRoles { get; set; } = new();
    public Dictionary<string, string> FanFeedback { get; set; } = new();
    public Dictionary<string, PairedDevice> PairedDevices { get; set; } = new();
    public int FanMinimumPolicyVersion
    {
        get; set;
    }
    public Dictionary<string, int[]> RgbZoneCounts { get; set; } = new();
    public Dictionary<string, Dictionary<int, string>> LedOverrides { get; set; } = new();
    public Effects.LayoutConfig Layout { get; set; } = new([]);
    public Effects.SceneConfig Scene { get; set; } = Effects.EffectFields.Presets[0].Scene;
    public string[]? SelectedRgbKeys
    {
        get; set;
    }
    public string? VrmSensor
    {
        get; set;
    }
    [JsonIgnore]
    internal SettingsStore? Store
    {
        get; set;
    }
    [JsonIgnore] public string RecoveryWarning { get; internal set; } = "";
    public static readonly string DirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LumaFlow");
    public static readonly string FilePath = Path.Combine(DirectoryPath, "settings.json");
    [JsonIgnore] public string StorageDirectory => Store?.DirectoryPath ?? DirectoryPath;

    public static Settings Load(string? directory = null)
    {
        var store = new SettingsStore(directory ?? DirectoryPath);
        var value = store.Load();
        var migration = Path.Combine(AppContext.BaseDirectory, "upgrade-led-counts.json");
        if (File.Exists(migration))
        {
            var counts = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int[]>>(File.ReadAllText(migration)) ?? new();
            foreach (var entry in counts)
                if (!value.RgbZoneCounts.ContainsKey(entry.Key) && entry.Value is { Length: <= 32 } && entry.Value.All(n => n is >= 0 and <= 500))
                    value.RgbZoneCounts[entry.Key] = entry.Value;
            value.Save();
            File.Delete(migration);
        }
        return value;
    }

    public void Save() => (Store ??= new SettingsStore(DirectoryPath)).Save(this);
}
