namespace LumaFlow;

public record FanOutput(float Target, float Output, bool ShouldWrite);

/// <summary>Pure regulation policy. No device access, persistence or HTTP dependencies.</summary>
public static class FanRegulator
{
    public static FanOutput Evaluate(FanRule rule, float? temperature, float? rpm, float previous, float hardwareMinimum, float maximum)
    {
        if (!float.IsFinite(previous))
            previous = 100;
        if (!float.IsFinite(hardwareMinimum) || !float.IsFinite(maximum) || hardwareMinimum < 0 || maximum > 100 || maximum < hardwareMinimum)
            throw new ArgumentException("The fan controller reported invalid output bounds.");
        var target = rule.Mode == "rpm" ? Curve.RpmTarget(rule, temperature, rpm, previous) : Curve.Target(rule, temperature);
        var next = target >= previous ? target : Math.Max(target, previous - 5);
        var output = Math.Clamp(next, hardwareMinimum, maximum);
        var shouldWrite = Math.Abs(output - previous) >= (rule.Mode == "rpm" ? .25f : 2) || target == 100 || next == target && previous != output;
        return new(target, output, shouldWrite);
    }
}
