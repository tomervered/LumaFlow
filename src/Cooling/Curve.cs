namespace LumaFlow;

public static class Curve
{
    public static void Validate(FanRule r)
    {
        if (r is null)
            throw new ArgumentException("Provide a fan rule.");
        if (r.Mode is not ("curve" or "manual" or "auto" or "rpm"))
            throw new ArgumentException("Unknown fan mode.");
        if (!float.IsFinite(r.TargetRpm) || r.TargetRpm < 0 || r.TargetRpm > 6000 || (r.TargetRpm > 0 && r.TargetRpm < 200) || r.RpmSensor?.Length > 256)
            throw new ArgumentException("RPM targets must be zero (stop) or 200–6000.");
        if (!float.IsFinite(r.Speed) || r.Speed < 0 || r.Speed > 100 || !float.IsFinite(r.Minimum) || r.Minimum < 0 || r.Minimum > 100 || !float.IsFinite(r.Critical) || r.Critical < 60 || r.Critical > 90)
            throw new ArgumentException("Speed and minimum must be 0–100%; critical temperature must be 60–90°C.");
        if (r.Points is null || r.Points.Length < 2 || r.Points.Length > 12)
            throw new ArgumentException("Use 2–12 curve points.");
        for (int i = 0; i < r.Points.Length; i++)
        {
            var p = r.Points[i];
            if (p is null || !float.IsFinite(p.Temperature) || !float.IsFinite(p.Speed) || p.Temperature < 0 || p.Temperature > 110 || p.Speed < 0 || p.Speed > 100 || (i > 0 && (p.Temperature <= r.Points[i - 1].Temperature || p.Speed < r.Points[i - 1].Speed)))
                throw new ArgumentException("Curve temperatures must increase and speeds must not decrease (0–100%).");
        }
    }
    public static float Target(FanRule r, float? temperature)
    {
        if (temperature is null || !float.IsFinite(temperature.Value) || temperature >= r.Critical)
            return 100;
        if (r.Mode == "manual")
            return Math.Max(r.Minimum, r.Speed);
        var points = r.Points;
        if (temperature <= points[0].Temperature)
            return Math.Max(r.Minimum, points[0].Speed);
        for (int i = 1; i < points.Length; i++)
            if (temperature <= points[i].Temperature)
            {
                var a = points[i - 1];
                var b = points[i];
                return Math.Max(r.Minimum, a.Speed + (b.Speed - a.Speed) * (temperature.Value - a.Temperature) / (b.Temperature - a.Temperature));
            }
        return Math.Max(r.Minimum, points[^1].Speed);
    }
    public static float RpmTarget(FanRule r, float? temperature, float? rpm, float previous)
    {
        if (temperature is null || !float.IsFinite(temperature.Value) || temperature >= r.Critical)
            return 100;
        // An explicit stop is distinct from unexpected feedback loss at a positive target.
        if (r.TargetRpm == 0)
            return r.Minimum;
        if (rpm is null || !float.IsFinite(rpm.Value) || rpm <= 0)
            return 100;
        if (!float.IsFinite(previous))
            previous = 100;
        float error = r.TargetRpm - rpm.Value;
        if (Math.Abs(error) <= Math.Max(30, r.TargetRpm * .03f))
            return Math.Clamp(previous, r.Minimum, 100);
        return Math.Clamp(previous + Math.Clamp(error * .004f, -5, 10), r.Minimum, 100);
    }
}
