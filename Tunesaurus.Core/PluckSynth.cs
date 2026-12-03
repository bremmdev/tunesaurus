namespace Tunesaurus.Core;

/// <summary>
/// Plucked-string reference tone (Karplus-Strong). A burst of filtered noise circulates in a delay line
/// one period long; the averaging filter in the loop makes high harmonics die first, like a real string.
/// An all-pass filter supplies the fractional part of the period so the pitch is exact.
/// </summary>
public static class PluckSynth
{
    public const double DefaultSeconds = 2.0;

    public static float[] Render(double frequency, int sampleRate, double seconds = DefaultSeconds)
    {
        // Loop delay = N (delay line) + 0.5 (averaging filter) + fraction (all-pass) = one period.
        double period = sampleRate / frequency;
        int n = (int)Math.Floor(period - 0.6);
        double fraction = period - 0.5 - n; // kept in [0.1, 1.1) where the all-pass is accurate
        double allpass = (1 - fraction) / (1 + fraction);

        // Loss per trip around the loop so the note fades by 60 dB in ~3 s.
        double loss = Math.Pow(10, -3 / (3.0 * frequency));

        var line = Excitation(n);
        var output = new float[(int)(seconds * sampleRate)];
        double previous = 0, apIn = 0, apOut = 0;
        int index = 0;

        for (int i = 0; i < output.Length; i++)
        {
            double delayed = line[index];
            double averaged = 0.5 * (delayed + previous);
            previous = delayed;

            double shifted = allpass * averaged + apIn - allpass * apOut;
            apIn = averaged;
            apOut = shifted;

            line[index] = shifted * loss;
            index = (index + 1) % n;
            output[i] = (float)delayed;
        }

        Finish(output, sampleRate);
        return output;
    }

    /// <summary>All notes strummed low → high, <paramref name="gapMs"/> apart, ending together.</summary>
    public static float[] RenderStrum(IReadOnlyList<double> frequencies, int sampleRate, int gapMs = 40, double seconds = DefaultSeconds)
    {
        int gap = sampleRate * gapMs / 1000;
        var mix = new float[(int)(seconds * sampleRate)];
        for (int n = 0; n < frequencies.Count; n++)
        {
            int start = n * gap;
            var note = Render(frequencies[n], sampleRate, (double)(mix.Length - start) / sampleRate);
            for (int i = 0; i < note.Length && start + i < mix.Length; i++) mix[start + i] += note[i];
        }

        float peak = mix.Max(Math.Abs);
        if (peak > 0)
            for (int i = 0; i < mix.Length; i++) mix[i] *= 0.6f / peak;
        return mix;
    }

    /// <summary>Soft noise burst, shaped as if picked about 1/7 of the way along the string.</summary>
    private static double[] Excitation(int length)
    {
        var random = new Random(7);
        var noise = new double[length];
        double smoothed = 0;
        for (int i = 0; i < length; i++)
        {
            smoothed = 0.5 * smoothed + 0.5 * (random.NextDouble() * 2 - 1); // a little less bright
            noise[i] = smoothed;
        }

        int pick = Math.Max(1, length / 7);
        var shaped = new double[length];
        for (int i = 0; i < length; i++)
            shaped[i] = noise[i] - noise[(i - pick + length) % length];

        double mean = shaped.Average();
        for (int i = 0; i < length; i++) shaped[i] -= mean; // no DC thump
        return shaped;
    }

    /// <summary>Normalize to a comfortable level and fade the last 50 ms to avoid a click.</summary>
    private static void Finish(float[] samples, int sampleRate)
    {
        float peak = samples.Max(Math.Abs);
        float gain = peak > 0 ? 0.6f / peak : 0;
        int fade = Math.Min(samples.Length, sampleRate / 20);
        for (int i = 0; i < samples.Length; i++)
        {
            int fromEnd = samples.Length - 1 - i; // 0 on the last sample
            float envelope = fromEnd < fade ? (float)fromEnd / fade : 1;
            samples[i] *= gain * envelope;
        }
    }
}
