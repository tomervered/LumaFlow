namespace LumaFlow.Effects;

/// <summary>Measures changes against each frequency band's own recent history.</summary>
public sealed class AudioBandDynamics(int count)
{
    private readonly float[] baseline = new float[count];
    public float[] Changes { get; } = new float[count];

    public void Update(ReadOnlySpan<float> bands, float seconds)
    {
        if (bands.Length != baseline.Length || !float.IsFinite(seconds) || seconds <= 0)
            throw new ArgumentException("Provide matching frequency bands and a positive sample duration.");
        var follow = 1 - MathF.Exp(-seconds / .45f);
        var release = MathF.Exp(-seconds / .12f);
        for (var i = 0; i < bands.Length; i++)
        {
            var value = float.IsFinite(bands[i]) ? Math.Clamp(bands[i], 0, 1) : 0;
            // Independent baselines prevent a loud bass band from masking quieter treble changes.
            var change = Math.Abs(value - baseline[i]) / Math.Max(.04f, baseline[i]);
            Changes[i] = value < .015f ? Changes[i] * release : Math.Max(Math.Clamp(change, 0, 1), Changes[i] * release);
            baseline[i] += (value - baseline[i]) * follow;
        }
    }
}
