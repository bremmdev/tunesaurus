using Tunesaurus.Core;

namespace Tunesaurus.Tests;

public class TunerEngineTests
{
    private readonly TunerEngine _engine = new(Signals.SampleRate);
    private static readonly Tuning EStandard = Tuning.ByName("E Standard");
    private static readonly Tuning DropA = Tuning.ByName("Drop A");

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

    [Fact]
    public void Leaving_tune_restarts_done_timer()
    {
        Play(110, 0.0);
        for (int i = 1; i <= 5; i++) Play(Signals.CentsOff(110, 30), i * 0.05); // flush median
        Assert.False(Play(110, 0.55).Done[1]);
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
