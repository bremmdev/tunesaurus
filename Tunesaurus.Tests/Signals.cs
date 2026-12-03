namespace Tunesaurus.Tests;

internal static class Signals
{
    public const int SampleRate = 48000;

    /// <summary>Guitar-ish tone: weak fundamental, strong 2nd/3rd harmonics, quiet.</summary>
    public static float[] Guitar(double frequency, double amplitude = 0.01, int length = 4096)
    {
        var buffer = new float[length];
        for (int i = 0; i < length; i++)
        {
            double t = 2 * Math.PI * frequency * i / SampleRate;
            buffer[i] = (float)(amplitude * (0.4 * Math.Sin(t) + 1.0 * Math.Sin(2 * t) + 0.7 * Math.Sin(3 * t) + 0.3 * Math.Sin(4 * t)) / 2.4);
        }
        return buffer;
    }

    public static float[] Sine(double frequency, double amplitude = 0.5, int length = 4096)
    {
        var buffer = new float[length];
        for (int i = 0; i < length; i++)
            buffer[i] = (float)(amplitude * Math.Sin(2 * Math.PI * frequency * i / SampleRate));
        return buffer;
    }

    public static float[] Noise(double amplitude, int length = 4096)
    {
        var random = new Random(42);
        var buffer = new float[length];
        for (int i = 0; i < length; i++) buffer[i] = (float)(amplitude * (random.NextDouble() * 2 - 1));
        return buffer;
    }

    public static double CentsOff(double frequency, double cents) => frequency * Math.Pow(2, cents / 1200);
}
