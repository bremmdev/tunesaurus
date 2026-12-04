using Tunesaurus.Core;

namespace Tunesaurus.Tests;

public class TunerEngineTests
{
    private readonly TunerEngine _engine = new(Signals.SampleRate);
    private static readonly Tuning EStandard = Tuning.ByName("E Standard");
    private static readonly Tuning DropA = Tuning.ByName("Drop A");
    private static readonly Tuning CStandard = Tuning.ByName("C Standard");

    private TunerState Play(double frequency, double now) => _engine.Process(Signals.Guitar(frequency), now);
    private TunerState Silence(double now) => _engine.Process(new float[4096], now);

    [Fact]
    public void Picks_closest_string_and_reports_cents()
    {
        var state = Play(Signals.CentsOff(110, -20), 0); // A2, 20 cents flat
        Assert.Equal(1, state.Reading!.StringIndex);
        Assert.InRange(state.Reading.Cents, -21, -19);
        Assert.False(state.Reading.InTune);
    }

    [Fact]
    public void Handles_drop_A_low_string()
    {
        _engine.SetTuning(DropA);
        var state = Play(Signals.CentsOff(55, 10), 0);
        Assert.Equal(0, state.Reading!.StringIndex);
        Assert.InRange(state.Reading.Cents, 9, 11);
    }

    [Fact]
    public void Locked_string_measures_against_that_string()
    {
        _engine.ToggleLock(0); // low E, but play an A
        var state = Play(110, 0);
        Assert.Equal(0, state.Reading!.StringIndex);
        Assert.InRange(state.Reading.Cents, 499, 501); // A2 is 5 semitones above E2

        _engine.ToggleLock(0);
        Assert.Null(_engine.State.LockedString);
    }

    [Fact]
    public void Smooths_with_median()
    {
        for (int i = 0; i < 4; i++) Play(Signals.CentsOff(110, -10), i * 0.05);
        var state = Play(Signals.CentsOff(110, 30), 0.2); // one outlier
        Assert.InRange(state.Reading!.Cents, -11, -9);
    }

    [Fact]
    public void Single_stray_detection_does_not_switch_string()
    {
        // An octave error on the low C reads as C3, closest to the Bb2/Eb3 strings.
        _engine.SetTuning(CStandard);
        for (int i = 0; i < 4; i++) Play(Signals.CentsOff(65.41, 2), i * 0.05);
        var state = Play(130.81, 0.2);
        Assert.Equal(0, state.Reading!.StringIndex);
        Assert.InRange(state.Reading.Cents, 1, 3);
    }

    [Theory]
    [InlineData(1)]  // one stray frame
    [InlineData(6)]  // a run of them (more than the median window)
    public void Pitch_far_outside_the_tuning_is_ignored(int frames)
    {
        // A low C rings roughly in tune, then the detector hears ~850 Hz: +2036¢ from the high C4 string.
        _engine.SetTuning(CStandard);
        for (int i = 0; i < 5; i++) Play(Signals.CentsOff(65.41, 2), i * 0.05);

        TunerState state = null!;
        for (int i = 0; i < frames; i++) state = _engine.Process(Signals.Sine(848, 0.01), 0.25 + i * 0.05);

        Assert.Equal(0, state.Reading!.StringIndex); // the low C reading is still held
        Assert.InRange(state.Reading.Cents, 1, 3);
    }

    [Fact]
    public void Locked_string_accepts_a_string_tuned_far_away()
    {
        // Retuning E standard → Drop A: the locked A1 string still reads E2 (+700¢), so you can tune it down.
        _engine.SetTuning(DropA);
        _engine.ToggleLock(0);
        var state = Play(82.41, 0);
        Assert.Equal(0, state.Reading!.StringIndex);
        Assert.InRange(state.Reading.Cents, 699, 701);
    }

    [Fact]
    public void Holds_reading_then_goes_idle()
    {
        Play(110, 0);
        Assert.NotNull(Silence(1.4).Reading);
        Assert.Null(Silence(1.6).Reading);
    }

    [Fact]
    public void Marks_string_done_after_staying_in_tune()
    {
        Play(110, 0.0);
        Assert.False(Play(110, 0.3).Done[1]);
        Assert.True(Play(110, 0.55).Done[1]);
    }

    [Theory]
    [InlineData(1)]  // sharp
    [InlineData(-1)] // flat
    public void Brief_wobble_out_of_tune_does_not_restart_done_timer(int sign)
    {
        // Hovering a few cents off: three slightly-out frames flip the median out of tune for ~0.15 s.
        bool sawOutOfTune = false;
        TunerState state = null!;
        for (int i = 0; i <= 12; i++)
        {
            double cents = sign * (i is >= 4 and <= 6 ? 8 : 3);
            state = Play(Signals.CentsOff(110, cents), i * 0.05);
            sawOutOfTune |= !state.Reading!.InTune;
        }
        Assert.True(sawOutOfTune);
        Assert.True(state.Done[1]);
    }

    [Fact]
    public void Held_in_tune_reading_keeps_done_timer_running()
    {
        // From a screen recording: the pluck settles from +13¢ to −3¢, then the pitch fades out after ~0.1 s
        // in tune. The display holds "In tune" for 1.5 s, so the ✓ must not depend on live pitch alone.
        double[] cents = [13, 13, 12, 12, 7, 7, -3, -3, -3];
        for (int i = 0; i < cents.Length; i++) Play(Signals.CentsOff(110, cents[i]), i * 0.05);

        TunerState state = null!;
        for (double t = 0.45; t <= 1.4; t += 0.05) state = Silence(t);

        Assert.True(state.Reading!.InTune); // still held
        Assert.True(state.Done[1]);
    }

    [Fact]
    public void Single_stray_detection_does_not_earn_tick_while_held()
    {
        Play(110, 0.0);
        Assert.False(Silence(1.4).Done[1]);
    }

    [Fact]
    public void Leaving_tune_restarts_done_timer()
    {
        Play(110, 0.0);
        for (int i = 1; i <= 10; i++) Play(Signals.CentsOff(110, 30), i * 0.05); // clearly out for 0.5 s
        for (int i = 11; i <= 15; i++) Assert.False(Play(110, i * 0.05).Done[1]); // back in tune, timer restarted
    }

    [Fact]
    public void All_done_once_every_string_is_ticked()
    {
        var strings = EStandard.Strings;
        for (int i = 0; i < strings.Count; i++)
        {
            Assert.False(_engine.State.AllDone);
            _engine.ToggleLock(i);
            Play(strings[i].Frequency, i * 10.0);
            Play(strings[i].Frequency, i * 10.0 + 0.3);
            Play(strings[i].Frequency, i * 10.0 + 0.6);
            _engine.ToggleLock(i);
        }
        Assert.True(_engine.State.AllDone);
    }

    [Fact]
    public void Changing_tuning_clears_done_and_lock()
    {
        Play(110, 0.0);
        Play(110, 0.6);
        _engine.ToggleLock(2);

        _engine.SetTuning(DropA);

        var state = _engine.State;
        Assert.All(state.Done, Assert.False);
        Assert.Null(state.LockedString);
        Assert.Null(state.Reading);
        Assert.Equal(EStandard.Strings.Count, state.Done.Count);
    }

    [Fact]
    public void Quiet_signal_above_gate_is_detected()
    {
        // Peak 0.004 → RMS ≈ −56 dBFS: a faint pluck into a laptop mic.
        Assert.NotNull(_engine.Process(Signals.Guitar(82.41, amplitude: 0.004), 0).Reading);
    }

    [Fact]
    public void Signal_below_gate_is_ignored()
    {
        // Peak 0.001 → RMS ≈ −68 dBFS: room hum level.
        Assert.Null(_engine.Process(Signals.Guitar(100, amplitude: 0.001), 0).Reading);
        Assert.Equal(0, _engine.Process(new float[4096], 0).Level);
    }
}
