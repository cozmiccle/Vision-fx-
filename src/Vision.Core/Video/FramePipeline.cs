using System.Diagnostics;

using Microsoft.ML.OnnxRuntime;

using OpenCvSharp;

using Vision.Core.Effects.Teleport;
using Vision.Core.Localization;
using Vision.Core.Platform;

namespace Vision.Core.Video;

/// <summary>
/// Camera frame → rotate/mirror/fit to 1280×720 → (optional) background replacement + teleport → <see cref="FrameReady"/>.
/// Frames that arrive while the previous one is still being processed are dropped, so latency stays low.
/// </summary>
public sealed class FramePipeline : IDisposable
{
    private readonly Lock _stageLock = new();
    private readonly FrameComposer _composer = new();
    private BackgroundCompositor? _compositor;
    private readonly byte[] _output = new byte[OutputFormat.BufferSize];
    private readonly Mat _raw = new();
    private int _busy;
    private int _userRotation;
    private volatile bool _mirror;

    public TeleportEffect Teleport { get; } = new(TeleportStyleCatalog.CreateAll());
    public double ProcessingMs { get; private set; }
    public double MattingMs => _compositor?.MattingMs ?? 0;

    /// <summary>Raised on a worker thread with the finished BGR24 frame; the buffer is reused for the next frame.</summary>
    public event Action<byte[]>? FrameReady;

    public event Action<string>? StageFailed;

    public void RotateClockwise() => Interlocked.Exchange(ref _userRotation, (_userRotation + 90) % 360);

    public void RotateCounterClockwise() => Interlocked.Exchange(ref _userRotation, (_userRotation + 270) % 360);

    public void ToggleMirror() => _mirror = !_mirror;

    public void SetMirror(bool mirror) => _mirror = mirror;

    public void ResetRotation() => Interlocked.Exchange(ref _userRotation, 0);

    /// <summary>Queues a camera frame; returns false if it was dropped because the pipeline is busy.</summary>
    public bool Submit(byte[] pixels, int width, int height, PixelLayout layout)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return false;

        try
        {
            if (layout == PixelLayout.Bgra32)
            {
                using var source = Mat.FromPixelData(height, width, MatType.CV_8UC4, pixels);
                Cv2.CvtColor(source, _raw, ColorConversionCodes.BGRA2BGR);
            }
            else
            {
                using var source = Mat.FromPixelData(height, width, MatType.CV_8UC3, pixels);
                source.CopyTo(_raw);
            }
        }
        catch
        {
            Interlocked.Exchange(ref _busy, 0);
            throw;
        }

        _ = Task.Run(() =>
        {
            try
            {
                ProcessCore(_raw);
                FrameReady?.Invoke(_output);
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        });
        return true;
    }

    /// <summary>
    /// Processes one BGR image synchronously and returns the finished frame (the returned buffer is reused).
    /// For offline rendering and tests; doesn't raise <see cref="FrameReady"/>.
    /// </summary>
    public byte[] ProcessNow(Mat bgr)
    {
        ProcessCore(bgr);
        return _output;
    }

    private void ProcessCore(Mat image)
    {
        var started = Stopwatch.GetTimestamp();
        var rotation = Volatile.Read(ref _userRotation) % 360;
        _composer.Compose(image, rotation, _mirror, _output);
        ApplyBackground();
        ProcessingMs = ProcessingMs * 0.9 + Stopwatch.GetElapsedTime(started).TotalMilliseconds * 0.1;
    }

    private void ApplyBackground()
    {
        lock (_stageLock)
        {
            if (_compositor is null) return;
            try
            {
                _compositor.Apply(_output, Teleport);
            }
            catch (Exception ex) when (ex is OnnxRuntimeException or OpenCVException)
            {
                _compositor = null;
                StageFailed?.Invoke(Loc.T("Pipeline.BackgroundFailed", ex.Message));
            }
        }
    }

    public void SetBackgroundCompositor(BackgroundCompositor? compositor)
    {
        lock (_stageLock)
        {
            _compositor = compositor;
            if (compositor is null)
                Teleport.Reset();
        }
    }

    public void Dispose()
    {
        _composer.Dispose();
        _raw.Dispose();
        Teleport.Dispose();
    }
}
