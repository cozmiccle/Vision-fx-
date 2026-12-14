using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Core.Localization;
using Vision.Core.Platform;

namespace Vision.Core.Sources;

/// <summary>
/// Camera capture through OpenCV's VideoCapture: V4L2 on Linux, AVFoundation on macOS, Media Foundation on Windows.
/// The camera id is either a device path (/dev/video0) or a numeric index ("0").
/// </summary>
public sealed class OpenCvCamera(VideoCaptureAPIs api) : ICameraSource
{
    private const int PreferredWidth = 1280;
    private const int PreferredHeight = 720;
    private const int PreferredFps = 30;

    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public event CameraFrameHandler? FrameArrived;
    public event Action<string>? Failed;

    public Task StartAsync(string cameraId) => Task.Run(() =>
    {
        var capture = int.TryParse(cameraId, out var index)
            ? new VideoCapture(index, api)
            : new VideoCapture(cameraId, api);

        if (!capture.IsOpened())
        {
            capture.Dispose();
            throw new InvalidOperationException(Loc.T("Camera.OpenFailed"));
        }

        // Most USB webcams only reach 30 fps at 720p when sending MJPEG; uncompressed YUYV is often 5–10 fps.
        if (api == VideoCaptureAPIs.V4L2)
            capture.Set(VideoCaptureProperties.FourCC, VideoWriter.FourCC('M', 'J', 'P', 'G'));
        capture.Set(VideoCaptureProperties.FrameWidth, PreferredWidth);
        capture.Set(VideoCaptureProperties.FrameHeight, PreferredHeight);
        capture.Set(VideoCaptureProperties.Fps, PreferredFps);

        _capture = capture;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _loop = Task.Factory.StartNew(() => ReadLoop(capture, token), TaskCreationOptions.LongRunning);
    });

    private void ReadLoop(VideoCapture capture, CancellationToken ct)
    {
        using var frame = new Mat();
        byte[] buffer = [];
        int failures = 0;

        while (!ct.IsCancellationRequested)
        {
            bool ok;
            try
            {
                ok = capture.Read(frame) && !frame.Empty();
            }
            catch (OpenCVException ex)
            {
                Failed?.Invoke(ex.Message);
                return;
            }

            if (!ok)
            {
                // A few empty reads happen while the camera warms up; a long run means it's gone.
                if (++failures > 50)
                {
                    Failed?.Invoke(Loc.T("Camera.Disconnected"));
                    return;
                }
                Thread.Sleep(20);
                continue;
            }
            failures = 0;

            if (frame.Type() != MatType.CV_8UC3)
                Cv2.CvtColor(frame, frame, frame.Channels() == 4 ? ColorConversionCodes.BGRA2BGR : ColorConversionCodes.GRAY2BGR);

            int size = frame.Width * frame.Height * 3;
            if (buffer.Length != size)
                buffer = new byte[size];

            if (frame.IsContinuous())
                Marshal.Copy(frame.Data, buffer, 0, size);
            else
                using (var copy = frame.Clone())
                    Marshal.Copy(copy.Data, buffer, 0, size);

            FrameArrived?.Invoke(buffer, frame.Width, frame.Height, PixelLayout.Bgr24);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        if (_loop is not null)
            await _loop.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        _capture?.Dispose();
        _cts?.Dispose();
        _capture = null;
        _cts = null;
        _loop = null;
    }
}

/// <summary>
/// Fallback when the OS can't list cameras by name: probes the first few OpenCV indices.
/// </summary>
public sealed class ProbingCameraProvider(VideoCaptureAPIs api, int maxIndex = 4) : ICameraProvider
{
    public Task<IReadOnlyList<CameraInfo>> FindAllAsync() => Task.Run<IReadOnlyList<CameraInfo>>(() =>
    {
        var cameras = new List<CameraInfo>();
        for (int i = 0; i < maxIndex; i++)
        {
            using var capture = new VideoCapture(i, api);
            if (capture.IsOpened())
                cameras.Add(new CameraInfo(i.ToString(), Loc.T("Camera.Numbered", i + 1)));
        }
        return cameras;
    });

    public ICameraSource Create() => new OpenCvCamera(api);
}
