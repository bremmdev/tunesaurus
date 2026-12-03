using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Tunesaurus.Core;

namespace Tunesaurus;

/// <summary>Plays a plucked reference note on the default output device. A new note cuts off the previous one.</summary>
public sealed class ReferenceTone : IDisposable
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(PluckSynth.DefaultSeconds);

    private WasapiOut? _output;

    public void Play(double frequency)
    {
        Stop();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var mix = device.AudioClient.MixFormat; // render at the device rate: no resampling needed

            var samples = PluckSynth.Render(frequency, mix.SampleRate);
            var output = new WasapiOut(device, AudioClientShareMode.Shared, useEventSync: true, latency: 50);
            output.Init(new SampleToWaveProvider(new MonoBuffer(samples, mix.SampleRate, mix.Channels)));
            output.PlaybackStopped += (_, _) => output.Dispose();
            _output = output;
            output.Play();
        }
        catch
        {
            // No output device: the tuner still works, just without the reference note.
        }
    }

    public void Stop()
    {
        var output = _output;
        _output = null;
        output?.Stop(); // PlaybackStopped disposes it
    }

    public void Dispose() => Stop();

    /// <summary>Plays a mono buffer on every channel.</summary>
    private sealed class MonoBuffer(float[] samples, int sampleRate, int channels) : ISampleProvider
    {
        private int _position;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);

        public int Read(float[] buffer, int offset, int count)
        {
            int frames = Math.Min(count / channels, samples.Length - _position);
            for (int f = 0; f < frames; f++)
                for (int c = 0; c < channels; c++)
                    buffer[offset + f * channels + c] = samples[_position + f];
            _position += frames;
            return frames * channels;
        }
    }
}
