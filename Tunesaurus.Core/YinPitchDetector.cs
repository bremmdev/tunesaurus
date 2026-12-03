namespace Tunesaurus.Core;

/// <summary>
/// YIN pitch detection (de Cheveigné &amp; Kawahara, 2002).
/// Returns the fundamental frequency of a mono buffer, or null if no clear pitch is present.
/// </summary>
public sealed class YinPitchDetector(int sampleRate, double minFrequency = 45, double maxFrequency = 1000, double threshold = 0.15)
{
    public int SampleRate { get; } = sampleRate;

    /// <summary>Smallest buffer that can detect <c>minFrequency</c>.</summary>
    public int MinimumBufferSize => 2 * TauMax;

    private int TauMin => (int)(SampleRate / maxFrequency);
    private int TauMax => (int)Math.Ceiling(SampleRate / minFrequency);

    public double? Detect(ReadOnlySpan<float> samples)
    {
        int tauMax = Math.Min(TauMax, samples.Length / 2);
        int window = samples.Length - tauMax;
        var d = new double[tauMax + 1];

        // Step 1+2: difference function.
        for (int tau = 1; tau <= tauMax; tau++)
        {
            double sum = 0;
            for (int j = 0; j < window; j++)
            {
                double delta = samples[j] - samples[j + tau];
                sum += delta * delta;
            }
            d[tau] = sum;
        }

        // Step 3: cumulative mean normalized difference.
        d[0] = 1;
        double runningSum = 0;
        for (int tau = 1; tau <= tauMax; tau++)
        {
            runningSum += d[tau];
            d[tau] = runningSum == 0 ? 1 : d[tau] * tau / runningSum;
        }

        // Step 4: first dip below the threshold, followed down to its local minimum.
        for (int tau = Math.Max(2, TauMin); tau < tauMax; tau++)
        {
            if (d[tau] >= threshold) continue;
            while (tau + 1 < tauMax && d[tau + 1] < d[tau]) tau++;

            // Step 5: parabolic interpolation for sub-sample accuracy.
            double a = d[tau - 1], b = d[tau], c = d[tau + 1];
            double denominator = a - 2 * b + c;
            double shift = denominator == 0 ? 0 : (a - c) / (2 * denominator);
            return SampleRate / (tau + shift);
        }

        return null;
    }
}
