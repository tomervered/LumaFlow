namespace LumaFlow;

/// <summary>
/// Owns fan rules and transitions. HardwareService serializes access and supplies
/// sensor snapshots; actuators can be replaced with fixtures without a driver.
/// </summary>
public sealed class FanControlService(Settings settings, Func<string, float?> temperature)
{
    private Dictionary<string, IFanActuator> controls = new();
    private readonly Dictionary<string, FanRule> rules = new();
    private readonly Dictionary<string, float> previous = new();
    public string? Error
    {
        get; private set;
    }
    public bool HasActiveRules => rules.Count > 0;

    public void Discover(IEnumerable<IFanActuator> available)
    {
        var next = available.ToDictionary(a => a.Id);
        foreach (var missing in controls.Keys.Except(next.Keys).ToArray())
        {
            try
            {
                Release(missing);
            }
            catch (Exception ex) { Error = "Removed fan could not restore firmware: " + ex.Message; }
            finally { rules.Remove(missing); previous.Remove(missing); }
        }
        controls = next;
    }

    private IFanActuator Control(string id) => controls.GetValueOrDefault(id) ?? throw new ArgumentException("Fan control is no longer available.");
    private string Role(IFanActuator control)
    {
        lock (settings)
            return FanMetadata.Role(control.Name, control.Id, settings.FanRoles.GetValueOrDefault(control.Id));
    }

    private (SensorReading? Reading, bool Confirmed) Feedback(string id, SensorReading[] sensors)
    {
        lock (settings)
        {
            if (settings.FanFeedback.TryGetValue(id, out var sensor))
                return (FanFeedback.Confirmed(id, sensor, sensors), true);
        }
        return (FanFeedback.Suggest(id, null, sensors), false);
    }

    public FanReading[] Readings(SensorReading[] sensors) => controls.Values.Select(control =>
    {
        var role = Role(control);
        var (tach, confirmed) = Feedback(control.Id, sensors);
        return new FanReading(control.Id, control.Name, control.Hardware, control.Value,
            FanMetadata.Minimum(role, control.Minimum), control.Maximum, rules.GetValueOrDefault(control.Id),
            tach?.Id, tach?.Value, role, FanMetadata.Present(control.Id, tach, role), confirmed);
    }).ToArray();

    public void SetRole(string id, string role)
    {
        FanMetadata.ValidateRole(role);
        Control(id);
        Release(id);
        lock (settings)
        {
            settings.FanRoles[id] = role;
            settings.Save();
        }
    }

    public void ConfirmFeedback(string id, string sensor, SensorReading[] sensors)
    {
        Control(id);
        if (FanFeedback.Confirmed(id, sensor, sensors) is null)
            throw new ArgumentException("Choose a tachometer on this controller.");
        Release(id);
        lock (settings)
        {
            settings.FanFeedback[id] = sensor;
            if (settings.FanPresets.TryGetValue(id, out var saved))
                settings.FanPresets[id] = saved with
                {
                    RpmSensor = sensor
                };
            settings.Save();
        }
    }

    public FanRule Apply(string id, FanRule rule, SensorReading[] sensors, bool administrator)
    {
        Curve.Validate(rule);
        var control = Control(id);
        if (rule.Mode == "auto")
        {
            Release(id, true);
            return rule;
        }
        if (!administrator)
            throw new ArgumentException("Restart LumaFlow as administrator to control fans.");
        rule = FanMetadata.Protect(rule, Role(control), control.Minimum);
        if (!float.IsFinite(control.Minimum) || !float.IsFinite(control.Maximum) || control.Minimum < 0 || control.Maximum > 100 || control.Minimum > control.Maximum || rule.Minimum > control.Maximum)
            throw new ArgumentException("Controller bounds cannot satisfy this fan's safety limits.");
        var currentTemperature = temperature(rule.Source);
        if (currentTemperature is null)
            throw new ArgumentException("Choose a temperature source with a current reading.");
        if (rule.Mode == "rpm")
        {
            var (tach, confirmed) = Feedback(id, sensors);
            if (!confirmed || tach is null || rule.RpmSensor != tach.Id || tach.Value is null || !float.IsFinite(tach.Value.Value) || tach.Value < 0)
                throw new ArgumentException("Confirm the physical RPM sensor in Cooling before enabling RPM control.");
            rule = rule with
            {
                RpmSensor = tach.Id
            };
        }
        var stopping = rule.Mode == "rpm" && rule.TargetRpm == 0 || rule.Mode == "manual" && rule.Speed == 0;
        var initial = stopping && currentTemperature < rule.Critical ? rule.Minimum : 100;
        control.SetSoftware(Math.Clamp(initial, control.Minimum, control.Maximum));
        previous[id] = initial;
        rules[id] = rule;
        return rule;
    }

    public void Tick(SensorReading[] sensors)
    {
        Error = null;
        foreach (var (id, saved) in rules.ToArray())
        {
            try
            {
                var control = Control(id);
                var floor = FanMetadata.Minimum(Role(control), control.Minimum);
                var rule = FanMetadata.Protect(saved, Role(control), floor);
                var (tach, _) = Feedback(id, sensors);
                var output = FanRegulator.Evaluate(rule, temperature(rule.Source), tach?.Value, previous.GetValueOrDefault(id, 100), floor, control.Maximum);
                if (output.ShouldWrite)
                {
                    control.SetSoftware(output.Output);
                    previous[id] = output.Output;
                }
            }
            catch (Exception ex)
            {
                Error = "Fan control failed: " + ex.Message;
                // A failing channel must not interrupt regulation of unrelated fans.
                try
                {
                    Control(id).SetSoftware(100);
                    previous[id] = 100;
                }
                catch { }
            }
        }
    }

    public void FailSafe()
    {
        foreach (var id in rules.Keys)
            try
            {
                Control(id).SetSoftware(100);
                previous[id] = 100;
            }
            catch { }
    }

    private void Release(string id, bool force = false)
    {
        if (!force && !rules.ContainsKey(id))
            return;
        Control(id).RestoreFirmware();
        rules.Remove(id);
        previous.Remove(id);
    }

    public void ReleaseAll()
    {
        foreach (var id in rules.Keys.ToArray())
            try
            {
                Release(id);
            }
            catch (Exception ex) { Error = "Could not restore firmware: " + ex.Message; }
    }
}
