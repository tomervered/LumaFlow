namespace LumaFlow;

public static class FanMetadata
{
    public static float Minimum(string role, float hardwareMinimum = 0) => Math.Max(role == "cpu" ? 15 : 0, hardwareMinimum);
    public static bool MigrateMinimums(Settings value)
    {
        if (value.FanMinimumPolicyVersion >= 1)
            return false;
        // A public upgrade must preserve deliberately higher user limits.
        foreach (var id in value.FanPresets.Keys.ToArray())
        {
            var role = Role("", id, value.FanRoles.GetValueOrDefault(id));
            value.FanPresets[id] = value.FanPresets[id] with
            {
                Minimum = Math.Max(value.FanPresets[id].Minimum, Minimum(role))
            };
        }
        value.FanMinimumPolicyVersion = 1;
        return true;
    }
    public static FanRule Protect(FanRule rule, string role, float hardwareMinimum = 0)
    {
        if (rule.Mode == "auto")
            return rule;
        if (role == "unknown")
            throw new ArgumentException("Identify this header as CPU or case before enabling fan control.");
        if (role == "pump")
            throw new ArgumentException("Pump control stays with firmware.");
        if (role == "cpu" && rule.Mode == "rpm" && rule.TargetRpm == 0)
            throw new ArgumentException("The CPU fan cannot be stopped. Its minimum output is 15%.");
        return rule with
        {
            Minimum = Math.Max(rule.Minimum, Minimum(role, hardwareMinimum))
        };
    }
    public static bool IsRole(string role) => role is "cpu" or "case" or "gpu" or "pump" or "unknown";
    public static void ValidateRole(string role)
    {
        if (!IsRole(role))
            throw new ArgumentException("Choose CPU, case, GPU, pump or unassigned.");
    }
    public static string Role(string name, string id, string? configured)
    {
        if (name.Contains("pump", StringComparison.OrdinalIgnoreCase))
            return "pump";
        if (name.Contains("cpu", StringComparison.OrdinalIgnoreCase) || name.Contains("processor", StringComparison.OrdinalIgnoreCase))
            return "cpu";
        if (configured is not null)
        {
            ValidateRole(configured);
            return configured;
        }
        if (id.StartsWith("/gpu", StringComparison.OrdinalIgnoreCase))
            return "gpu";
        if (name.Contains("chassis", StringComparison.OrdinalIgnoreCase) || name.Contains("case", StringComparison.OrdinalIgnoreCase) || name.Contains("sys_fan", StringComparison.OrdinalIgnoreCase))
            return "case";
        return "unknown";
    }
    public static bool Present(string id, SensorReading? tach, string? configuredRole)
    {
        // A zero-only generic motherboard tachometer does not prove a fan is fitted.
        // Retain explicitly identified fans if they stop, rather than hiding a fault.
        return tach is not null && (tach.Value is > 0 || tach.Max is > 0 || id.StartsWith("/gpu", StringComparison.OrdinalIgnoreCase) || configuredRole is "cpu" or "case" or "gpu" or "pump");
    }
}
