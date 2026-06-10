using System;
using System.Linq;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace HudWallpaper.App;

internal sealed class AudioSampler : IDisposable
{
    private readonly object _lock = new();
    private readonly float[] _levels = new float[64];
    private WasapiLoopbackCapture? _capture;
    private MMDevice? _device;

    public double MasterVolumePercent
    {
        get
        {
            try
            {
                _device ??= new MMDeviceEnumerator().GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                return _device.AudioEndpointVolume.MasterVolumeLevelScalar * 100;
            }
            catch
            {
                return 0;
            }
        }
    }

    public void Start()
    {
        if (_capture is not null)
        {
            return;
        }

        try
        {
            _capture = new WasapiLoopbackCapture();
            _capture.DataAvailable += OnDataAvailable;
            _capture.StartRecording();
        }
        catch
        {
            _capture?.Dispose();
            _capture = null;
        }
    }

    public void Stop()
    {
        try
        {
            _capture?.StopRecording();
        }
        catch
        {
        }

        _capture?.Dispose();
        _capture = null;
    }

    public double[] GetLevels()
    {
        lock (_lock)
        {
            return _levels.Select(v => Math.Clamp((double)v, 0, 1)).ToArray();
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded <= 0)
        {
            return;
        }

        var format = _capture?.WaveFormat;
        if (format is null || format.BitsPerSample != 32)
        {
            return;
        }

        var samples = e.BytesRecorded / 4;
        var bins = new double[_levels.Length];
        var counts = new int[_levels.Length];
        for (var i = 0; i < samples; i += Math.Max(1, format.Channels))
        {
            var sample = Math.Abs(BitConverter.ToSingle(e.Buffer, i * 4));
            var bin = (int)((long)i * bins.Length / samples);
            if (bin >= 0 && bin < bins.Length)
            {
                bins[bin] += sample;
                counts[bin]++;
            }
        }

        lock (_lock)
        {
            for (var i = 0; i < _levels.Length; i++)
            {
                var value = counts[i] == 0 ? 0 : bins[i] / counts[i] * 8;
                _levels[i] = (float)Math.Clamp(_levels[i] * 0.68 + value * 0.32, 0, 1);
            }
        }
    }

    public void Dispose()
    {
        Stop();
        _device?.Dispose();
    }
}
