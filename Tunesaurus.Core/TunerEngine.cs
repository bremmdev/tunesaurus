namespace Tunesaurus.Core;

/// <summary>The current reading: which string, and how far off it is.</summary>
public sealed record TunerReading(int StringIndex, double Cents)
{
    public bool InTune => Math.Abs(Cents) <= TunerEngine.InTuneCents;
}

/// <summary>Immutable snapshot of everything the UI shows.</summary>
public sealed record TunerState(
    Tuning Tuning,
    double Level,
    TunerReading? Reading,
    int? LockedString,
    IReadOnlyList<bool> Done)
{
    /// <summary>Every string of the tuning has earned its ✓.</summary>
    public bool AllDone => Done.Count > 0 && Done.All(d => d);
}

/// <summary>
/// Turns audio buffers into tuner state: gate → YIN → drop implausible → smooth → pick string → hold → done ticks.
/// Thread-safe: <see cref="Process"/> runs on the audio thread, the rest on the UI thread.
/// </summary>
public sealed class TunerEngine
{
    public const double InTuneCents = 5;
    public const double HoldSeconds = 1.5;
    public const double DoneSeconds = 0.5;

    /// <summary>
    /// Out-of-tune stretches up to this long don't restart the done timer. A string that sits a few cents off
    /// jitters across the ±5¢ edge now and then; without this the ✓ could keep slipping away while the
    /// display mostly says "In tune".
    /// </summary>
    public const double DoneGraceSeconds = 0.3;

    /// <summary>
    /// The done timer also runs while a held reading is shown (pitch faded, display still says "In tune"),
    /// but only once the reading rests on this many detections, so a single stray one can't earn a ✓.
    /// </summary>
    public const int MinReadingsForDone = 3;
    public const int SmoothingCount = 5;

    /// <summary>
    /// Detections further than this from the nearest string are noise (a stray partial, hum, a voice) and are
    /// dropped like silence. Inside the tuning's range the nearest string is never more than ~250¢ away.
    /// </summary>
    public const double MaxCentsOff = 600;

    /// <summary>A locked string accepts up to just under an octave, e.g. to tune a low E down to Drop A (−700¢).</summary>
    public const double MaxCentsOffLocked = 1100;

    /// <summary>RMS below this (−60 dBFS) is treated as silence; keeps room hum out while staying very sensitive.</summary>
    public const double GateRms = 0.001;

    private readonly object _sync = new();
    private readonly YinPitchDetector _detector;
    private readonly List<double> _history = []; // recent frequencies, Hz

    private Tuning _tuning = Tuning.Default;
    private int? _locked;
    private bool[] _done = new bool[Tuning.Default.Strings.Count];
    private TunerReading? _reading;
    private double _level;
    private double _lastPitchTime = double.NegativeInfinity;
    private double? _inTuneSince;
    private double? _outOfTuneSince;

    public TunerEngine(int sampleRate) => _detector = new YinPitchDetector(sampleRate);

    /// <summary>Number of samples <see cref="Process"/> should get per call (~85 ms; 4096 at 48 kHz).</summary>
    public int WindowSize => Math.Max(_detector.SampleRate * 4096 / 48000, _detector.MinimumBufferSize);

    public TunerState State
    {
        get { lock (_sync) return new(_tuning, _level, _reading, _locked, _done.ToArray()); }
    }

    public void SetTuning(Tuning tuning)
    {
        lock (_sync)
        {
            _tuning = tuning;
            _locked = null;
            _done = new bool[tuning.Strings.Count];
            ResetReading();
        }
    }

    /// <summary>Click on a string: lock it, or unlock if it was already locked.</summary>
    public void ToggleLock(int stringIndex)
    {
        lock (_sync)
        {
            _locked = _locked == stringIndex ? null : stringIndex;
            ResetReading();
        }
    }

    /// <param name="samples">Mono samples, ideally <see cref="WindowSize"/> long.</param>
    /// <param name="now">Current time in seconds (any monotonic clock).</param>
    public TunerState Process(ReadOnlySpan<float> samples, double now)
    {
        double rms = Rms(samples);
        double? frequency = rms >= GateRms ? _detector.Detect(samples) : null;

        lock (_sync)
        {
            _level = LevelFromRms(rms);

            if (frequency is double f && IsPlausible(f))
                Accept(f, now);
            else if (now - _lastPitchTime > HoldSeconds)
                ResetReading();

            if (_reading is not null)
                UpdateDone(_reading, now);

            return new(_tuning, _level, _reading, _locked, _done.ToArray());
        }
    }

    private bool IsPlausible(double frequency)
    {
        int index = _locked ?? ClosestString(_tuning, frequency);
        double limit = _locked is null ? MaxCentsOff : MaxCentsOffLocked;
        return Math.Abs(Cents(frequency, _tuning.Strings[index].Frequency)) <= limit;
    }

    /// <summary>
    /// Smooths the raw frequencies first and picks the string from the median, so a single stray detection
    /// (say an octave error) can neither switch strings nor show up on screen.
    /// </summary>
    private void Accept(double frequency, double now)
    {
        _history.Add(frequency);
        if (_history.Count > SmoothingCount) _history.RemoveAt(0);

        double median = Median(_history);
        int index = _locked ?? ClosestString(_tuning, median);

        if (_reading is not null && _reading.StringIndex != index)
        {
            _inTuneSince = null;
            _outOfTuneSince = null;
        }

        _reading = new TunerReading(index, Cents(median, _tuning.Strings[index].Frequency));
        _lastPitchTime = now;
    }

    /// <summary>Runs for live and held readings alike, so the ✓ follows what the display shows.</summary>
    private void UpdateDone(TunerReading reading, double now)
    {
        if (!reading.InTune)
        {
            if (now - (_outOfTuneSince ??= now) > DoneGraceSeconds)
                _inTuneSince = null;
            return;
        }

        _outOfTuneSince = null;
        if ((_inTuneSince ??= now) <= now - DoneSeconds && _history.Count >= MinReadingsForDone)
            _done[reading.StringIndex] = true;
    }

    private void ResetReading()
    {
        _reading = null;
        _history.Clear();
        _inTuneSince = null;
        _outOfTuneSince = null;
        _lastPitchTime = double.NegativeInfinity;
    }

    public static double Cents(double frequency, double target) => 1200 * Math.Log2(frequency / target);

    public static int ClosestString(Tuning tuning, double frequency)
    {
        int best = 0;
        for (int i = 1; i < tuning.Strings.Count; i++)
        {
            if (Math.Abs(Cents(frequency, tuning.Strings[i].Frequency)) < Math.Abs(Cents(frequency, tuning.Strings[best].Frequency)))
                best = i;
        }
        return best;
    }

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0;
        foreach (float s in samples) sum += s * s;
        return samples.Length == 0 ? 0 : Math.Sqrt(sum / samples.Length);
    }

    /// <summary>Maps −70…−10 dBFS onto 0…1 for the level bar.</summary>
    private static double LevelFromRms(double rms)
    {
        double db = 20 * Math.Log10(Math.Max(rms, 1e-9));
        return Math.Clamp((db + 70) / 60, 0, 1);
    }

    private static double Median(List<double> values)
    {
        var sorted = values.Order().ToArray();
        int mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }
}
