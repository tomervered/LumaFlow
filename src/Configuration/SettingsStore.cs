using System.Text.Json;
using LumaFlow.Effects;

namespace LumaFlow.Configuration;

/// <summary>Owns persistence and recovery. Hardware services never decide where settings live.</summary>
public sealed class SettingsStore(string directory)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    public string DirectoryPath { get; } = Path.GetFullPath(directory);
    public string FilePath => Path.Combine(DirectoryPath, "settings.json");

    public Settings Load()
    {
        Directory.CreateDirectory(DirectoryPath);
        Settings value;
        var warning = "";
        try
        {
            value = Read(FilePath) ?? new();
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            var preserved = FilePath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-ffff");
            File.Copy(FilePath, preserved, false);
            try
            {
                value = Read(FilePath + ".bak") ?? new();
            }
            catch (Exception backupError) when (backupError is JsonException or ArgumentException) { value = new(); }
            warning = "Settings were damaged. A recovery copy was preserved and safe settings loaded; review hardware assignments.";
        }
        value.Store = this;
        value.RecoveryWarning = warning;
        Normalize(value);
        return value;
    }

    public void Save(Settings value)
    {
        lock (value)
        {
            Normalize(value);
            Directory.CreateDirectory(DirectoryPath);
            var temporary = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(value, JsonOptions));
                // Never replace a known-good backup with a corrupt primary file.
                try
                {
                    if (Read(FilePath) is not null)
                        File.Copy(FilePath, FilePath + ".bak", true);
                }
                catch (Exception ex) when (ex is JsonException or ArgumentException) { }
                File.Move(temporary, FilePath, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }

    private static Settings? Read(string path)
    {
        if (!File.Exists(path))
            return null;
        // Antivirus or backup tools can briefly lock the file. Retry instead of failing startup,
        // and never fall back to defaults here: the next Save would overwrite real fan roles and LED counts.
        string json;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                json = File.ReadAllText(path);
                break;
            }
            catch (IOException) when (attempt < 10 && File.Exists(path))
            {
                Thread.Sleep(200);
            }
        }
        var value = JsonSerializer.Deserialize<Settings>(json) ?? throw new JsonException("Settings must be an object.");
        using var document = JsonDocument.Parse(json);
        // Existing installations keep their explicitly installed phone-access behavior.
        if (!document.RootElement.TryGetProperty(nameof(Settings.LanEnabled), out _))
            value.LanEnabled = true;
        return value;
    }

    public static void Normalize(Settings value)
    {
        if (value.Port is < 1024 or > 65535)
            value.Port = AppOptions.DefaultPort;
        if (value.Token is null || value.Token.Length != 64 || !value.Token.All(Uri.IsHexDigit))
            value.Token = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        value.FanPresets ??= new();
        value.FanRoles ??= new();
        value.FanFeedback ??= new();
        value.PairedDevices ??= new();
        foreach (var key in value.PairedDevices.Keys.ToArray())
            if (value.PairedDevices[key] is not { TokenHash.Length: 64 } device || !device.TokenHash.All(Uri.IsHexDigit))
                value.PairedDevices.Remove(key);
        value.RgbZoneCounts ??= new();
        value.LedOverrides ??= new();
        foreach (var key in value.FanRoles.Where(p => !FanMetadata.IsRole(p.Value)).Select(p => p.Key).ToArray())
            value.FanRoles.Remove(key);
        foreach (var key in value.FanPresets.Keys.ToArray())
        {
            try
            {
                Curve.Validate(value.FanPresets[key] ?? throw new ArgumentException("Missing rule."));
            }
            catch (ArgumentException) { value.FanPresets.Remove(key); }
        }
        foreach (var key in value.RgbZoneCounts.Keys.ToArray())
            if (value.RgbZoneCounts[key] is not { Length: <= 32 } counts || counts.Any(n => n is < 0 or > 500))
                value.RgbZoneCounts.Remove(key);
        foreach (var key in value.LedOverrides.Keys.ToArray())
        {
            var colors = value.LedOverrides[key];
            if (colors is null)
            {
                value.LedOverrides.Remove(key);
                continue;
            }
            foreach (var led in colors.Keys.ToArray())
                if (led < 0 || colors[led] is not { Length: 7 } hex || hex[0] != '#' || !hex.AsSpan(1).ToString().All(Uri.IsHexDigit))
                    colors.Remove(led);
        }
        value.Lighting ??= new();
        try
        {
            LightingService.ValidateLighting(value.Lighting);
        }
        catch (ArgumentException) { value.Lighting = new(); }
        value.Layout ??= new([]);
        try
        {
            StudioRules.Validate(value.Layout);
        }
        catch (ArgumentException) { value.Layout = new([]); }
        value.Scene ??= EffectFields.Presets[0].Scene;
        try
        {
            StudioRules.Validate(value.Scene);
        }
        catch (ArgumentException) { value.Scene = EffectFields.Presets[0].Scene; }
    }
}
