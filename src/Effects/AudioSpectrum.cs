// SPDX-License-Identifier: GPL-3.0-or-later
using NAudio.Dsp;
namespace LumaFlow.Effects;

public static class AudioSpectrum
{
    public static float[] Analyze(float[] samples, int sampleRate, int bandCount = 24)
    {
        if (samples.Length != 1024 || sampleRate < 1000 || bandCount < 1 || bandCount > 128)
            throw new ArgumentException("Spectrum analysis needs 1024 samples and a valid sample rate/band count.");
        var result = new float[bandCount];
        new SpectrumAnalyzer(sampleRate, bandCount).Analyze(samples, result);
        return result;
    }
}
public sealed class SpectrumAnalyzer
{
    private readonly Complex[] buffer = new Complex[1024];
    private readonly int sampleRate, bandCount;
    private readonly float[] window = new float[1024];
    private readonly int[] firstBins, lastBins;
    public SpectrumAnalyzer(int sampleRate, int bandCount = 24)
    {
        if (sampleRate < 1000 || bandCount < 1 || bandCount > 128)
            throw new ArgumentException("Invalid audio format.");
        this.sampleRate = sampleRate;
        this.bandCount = bandCount;
        firstBins = new int[bandCount];
        lastBins = new int[bandCount];
        for (int i = 0; i < window.Length; i++)
            window[i] = .5f - .5f * MathF.Cos(2 * MathF.PI * i / (window.Length - 1));
        for (int b = 0; b < bandCount; b++)
        {
            float low = 30 * MathF.Pow(Math.Min(18000, sampleRate / 2f) / 30, (float)b / bandCount), high = 30 * MathF.Pow(Math.Min(18000, sampleRate / 2f) / 30, (float)(b + 1) / bandCount);
            firstBins[b] = Math.Clamp((int)(low * 1024 / sampleRate), 1, 511);
            lastBins[b] = Math.Clamp((int)Math.Ceiling(high * 1024 / sampleRate), firstBins[b] + 1, 512);
        }
    }
    public void Analyze(ReadOnlySpan<float> samples, Span<float> result)
    {
        if (samples.Length != 1024 || result.Length != bandCount)
            throw new ArgumentException("Provide 1024 samples and matching bands.");
        Array.Clear(buffer);

        for (int i = 0; i < buffer.Length; i++)
            buffer[i].X = (float.IsFinite(samples[i]) ? samples[i] : 0) * window[i];
        FastFourierTransform.FFT(true, 10, buffer);

        for (int b = 0; b < bandCount; b++)
        {
            int first = firstBins[b], last = lastBins[b];
            float energy = 0;
            for (int k = first; k < last; k++)
                energy = Math.Max(energy, MathF.Sqrt(buffer[k].X * buffer[k].X + buffer[k].Y * buffer[k].Y));
            result[b] = Math.Clamp(MathF.Sqrt(energy * 8), 0, 1);
        }

    }
}
