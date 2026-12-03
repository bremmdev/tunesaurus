using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Tunesaurus.Core;

namespace Tunesaurus;

public sealed record MicDevice(string Id, string Name);

/// <summary>
/// Captures the microphone with WASAPI (shared mode) and feeds ~20 windows per second into a <see cref="TunerEngine"/>.
/// Events fire on the audio thread.
/// </summary>
public sealed class MicInput : IDisposable
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TunerEngine _engine;
    private WasapiCapture? _capture;
    private float[] _window = [];
    private float[] _mono = [];
    private int _hop;
    private int _sinceLastHop;
    private double _pausedUntil;

    public MicInput(Tuning tuning)
    {
        _engine = new TunerEngine(48000);
        _engine.SetTuning(tuning);
    }

    public event Action<TunerState>? StateChanged;
    public event Action<string>? Failed;

    public TunerState State => _engine.State;

    public static IReadOnlyList<MicDevice> Devices()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            return enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active)
                .Select(d => new MicDevice(d.ID, d.FriendlyName))
                .ToArray();
        }
        catch
        {
            return [];
        }
    }

    /// <summary>(Re)starts capture; keeps the current tuning. <paramref name="deviceId"/> null = Windows default.</summary>
    public void Start(string? deviceId)
    {
        Stop();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            var device = Find(enumerator, deviceId) ?? enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console);

            var capture = new WasapiCapture(device, useEventSync: true, audioBufferMillisecondsLength: 20);
            var tuning = _engine.State.Tuning;
            _engine = new TunerEngine(capture.WaveFormat.SampleRate);
            _engine.SetTuning(tuning);
            _window = new float[_engine.WindowSize];
            _hop = capture.WaveFormat.SampleRate / 20;
            _sinceLastHop = 0;

            capture.DataAvailable += OnDataAvailable;
            capture.RecordingStopped += OnRecordingStopped;
            _capture = capture;
            capture.StartRecording();
        }
        catch (Exception)
        {
            Stop();
            Failed?.Invoke("Microphone unavailable — check Settings › Privacy › Microphone");
        }
    }

    public void Stop()
    {
        var capture = _capture;
        _capture = null;
        if (capture is null) return;

        capture.DataAvailable -= OnDataAvailable;
        capture.RecordingStopped -= OnRecordingStopped;
        try { capture.StopRecording(); } catch { /* already stopped */ }
        capture.Dispose();
    }

    public void SetTuning(Tuning tuning) => _engine.SetTuning(tuning);

    public void ToggleLock(int stringIndex) => _engine.ToggleLock(stringIndex);

    /// <summary>Stop analysing for a while, e.g. so the tuner doesn't hear its own reference tone.</summary>
    public void PauseFor(TimeSpan duration) => _pausedUntil = _clock.Elapsed.TotalSeconds + duration.TotalSeconds;

    public void Dispose() => Stop();

    private static MMDevice? Find(MMDeviceEnumerator enumerator, string? id)
    {
        if (id is null) return null;
        try
        {
            var device = enumerator.GetDevice(id);
            return device.State == DeviceState.Active ? device : null;
        }
        catch
        {
            return null; // device unplugged since last run → fall back to default
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (sender != _capture || _capture is null) return;

        int frames = ToMono(_capture.WaveFormat, e.Buffer, e.BytesRecorded);
        AppendToWindow(_mono.AsSpan(0, frames));

        _sinceLastHop += frames;
        if (_sinceLastHop < _hop) return;
        _sinceLastHop = 0;

        double now = _clock.Elapsed.TotalSeconds;
        if (now < _pausedUntil) return;

        var state = _engine.Process(_window, now);
        try { StateChanged?.Invoke(state); } catch (InvalidOperationException) { /* UI shutting down */ }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null)
            Failed?.Invoke("Microphone unavailable — check Settings › Privacy › Microphone");
    }

    /// <summary>Converts interleaved 32-bit float or 16-bit PCM into mono floats in <see cref="_mono"/>.</summary>
    private int ToMono(WaveFormat format, byte[] buffer, int bytes)
    {
        int channels = format.Channels;
        int frames = bytes / format.BlockAlign;
        if (_mono.Length < frames) _mono = new float[frames];

        bool isFloat = format.BitsPerSample == 32;
        for (int f = 0; f < frames; f++)
        {
            float sum = 0;
            for (int c = 0; c < channels; c++)
            {
                int offset = (f * channels + c) * (isFloat ? 4 : 2);
                sum += isFloat
                    ? BitConverter.ToSingle(buffer, offset)
                    : BitConverter.ToInt16(buffer, offset) / 32768f;
            }
            _mono[f] = sum / channels;
        }
        return frames;
    }

    /// <summary>Slides the analysis window left and appends the newest samples.</summary>
    private void AppendToWindow(ReadOnlySpan<float> samples)
    {
        if (samples.Length >= _window.Length)
        {
            samples[^_window.Length..].CopyTo(_window);
            return;
        }
        Array.Copy(_window, samples.Length, _window, 0, _window.Length - samples.Length);
        samples.CopyTo(_window.AsSpan(_window.Length - samples.Length));
    }
}
