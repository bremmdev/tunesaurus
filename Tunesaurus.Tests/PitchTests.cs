using Tunesaurus.Core;

namespace Tunesaurus.Tests;

public class PitchTests
{
    private readonly YinPitchDetector _yin = new(Signals.SampleRate);

    [Theory]
    [InlineData(55.0)]     // A1, Drop A low string
    [InlineData(61.74)]    // B1
    [InlineData(82.41)]    // E2
    [InlineData(146.83)]   // D3
    [InlineData(329.63)]   // E4
    [InlineData(880.0)]
    public void Detects_sine_within_one_cent(double frequency)
    {
        double detected = _yin.Detect(Signals.Sine(frequency))!.Value;
        Assert.InRange(TunerEngine.Cents(detected, frequency), -1, 1);
    }

    [Theory]
    [InlineData(55.0)]
    [InlineData(69.30)]    // C#2
    [InlineData(82.41)]
    [InlineData(196.0)]
    public void Detects_fundamental_of_quiet_harmonic_tone(double frequency)
    {
        double detected = _yin.Detect(Signals.Guitar(frequency, amplitude: 0.005))!.Value;
        Assert.InRange(TunerEngine.Cents(detected, frequency), -1, 1);
    }

    [Fact]
    public void Returns_null_for_noise() => Assert.Null(_yin.Detect(Signals.Noise(0.3)));

    [Fact]
    public void Returns_null_for_silence() => Assert.Null(_yin.Detect(new float[4096]));
}

public class TuningTests
{
    [Theory]
    [InlineData("A4", 440.0)]
    [InlineData("E2", 82.41)]
    [InlineData("A1", 55.0)]
    [InlineData("Eb2", 77.78)]
    [InlineData("C#2", 69.30)]
    [InlineData("B1", 61.74)]
    public void Note_frequencies(string note, double expected) =>
        Assert.Equal(expected, Note.Parse(note).Frequency, 0.01);

    [Fact]
    public void Keeps_spelling() => Assert.Equal("Ab", Tuning.ByName("Eb Standard").Strings[1].Name);

    [Fact]
    public void All_tunings_have_six_ascending_strings()
    {
        Assert.Equal(11, Tuning.All.Count);
        foreach (var tuning in Tuning.All)
        {
            Assert.Equal(6, tuning.Strings.Count);
            Assert.True(tuning.Strings.Zip(tuning.Strings.Skip(1)).All(p => p.First.Frequency < p.Second.Frequency), tuning.Name);
        }
    }

    [Fact]
    public void Unknown_name_falls_back_to_E_standard() => Assert.Equal("E Standard", Tuning.ByName("nope").Name);
}
