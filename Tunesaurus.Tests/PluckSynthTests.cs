using Tunesaurus.Core;

namespace Tunesaurus.Tests;

public class PluckSynthTests
{
    public static TheoryData<string> AllNotes() =>
        new(Tuning.All.SelectMany(t => t.Strings).Select(n => n.ToString()).Distinct());

    [Theory]
    [MemberData(nameof(AllNotes))]
    public void Reference_tone_is_in_tune(string noteText)
    {
        var note = Note.Parse(noteText);
        var tone = PluckSynth.Render(note.Frequency, Signals.SampleRate);

        // Measure after the attack, like the tuner would.
        var window = tone.AsSpan(Signals.SampleRate / 5, 4096);
        double detected = new YinPitchDetector(Signals.SampleRate).Detect(window)!.Value;

        Assert.InRange(TunerEngine.Cents(detected, note.Frequency), -1, 1);
    }

    [Fact]
    public void Decays_and_does_not_clip()
    {
        var tone = PluckSynth.Render(82.41, Signals.SampleRate);

        Assert.Equal(2 * Signals.SampleRate, tone.Length);
        Assert.True(tone.Max(Math.Abs) <= 0.6f + 1e-6f);
        Assert.True(Rms(tone.AsSpan(0, 4800)) > 4 * Rms(tone.AsSpan(tone.Length - 9600, 4800)));
        Assert.Equal(0f, tone[^1]);
    }

    private static double Rms(ReadOnlySpan<float> s)
    {
        double sum = 0;
        foreach (float x in s) sum += x * x;
        return Math.Sqrt(sum / s.Length);
    }
}
