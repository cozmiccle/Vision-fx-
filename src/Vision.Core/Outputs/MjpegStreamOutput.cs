using System.Net;
using System.Net.Sockets;
using System.Text;

using OpenCvSharp;

using Vision.Core.Localization;
using Vision.Core.Platform;
using Vision.Core.Video;

namespace Vision.Core.Outputs;

/// <summary>
/// Serves the processed video on http://127.0.0.1:{port}/ as Motion JPEG. Works on every OS with no drivers:
/// <list type="bullet">
/// <item>OBS: add a <b>Browser</b> source with the URL <c>http://127.0.0.1:{port}/</c>, then use OBS's own
/// "Start Virtual Camera" to reach Zoom/Teams/Meet.</item>
/// <item>The macOS camera extension (macos/VisionCamera) reads <c>/stream.mjpg</c> and republishes it as a webcam.</item>
/// <item>Any browser or <c>ffplay http://127.0.0.1:{port}/stream.mjpg</c> for a quick look.</item>
/// </list>
/// Frames are only JPEG-encoded while at least one client is connected.
/// </summary>
public sealed class MjpegStreamOutput : IVideoOutput
{
    public const int DefaultPort = 8090;
    private const string Boundary = "visionframe";
    private const int JpegQuality = 85;

    private readonly TcpListener? _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _frameSignal = new(0, 1);
    private readonly Lock _pendingLock = new();
    private readonly byte[] _pending = new byte[OutputFormat.BufferSize];
    private readonly string _error = string.Empty;
    private bool _hasPending;
    private TaskCompletionSource<byte[]> _nextJpeg = NewSignal();
    private volatile byte[]? _latestJpeg;
    private int _clients;

    public MjpegStreamOutput(int port = DefaultPort, bool allowNetwork = false)
    {
        Port = port;
        try
        {
            _listener = new TcpListener(allowNetwork ? IPAddress.Any : IPAddress.Loopback, port);
            _listener.Start();
            _ = Task.Run(AcceptLoopAsync);
            _ = Task.Factory.StartNew(EncodeLoop, TaskCreationOptions.LongRunning);
        }
        catch (SocketException ex)
        {
            _listener = null;
            _error = Loc.T("Output.Mjpeg.PortBusy", port, ex.Message);
        }
    }

    public int Port { get; }

    public string Url => $"http://127.0.0.1:{Port}/";

    public string Id => "mjpeg";

    public string DisplayName => Loc.T("Output.Mjpeg.Name");

    public int ClientCount => Volatile.Read(ref _clients);

    public OutputState State => _listener is null ? OutputState.Unavailable
        : ClientCount > 0 ? OutputState.InUse : OutputState.Ready;

    public string Detail => _listener is null ? _error : Url;

    public void Send(byte[] bgr24)
    {
        if (_listener is null || ClientCount == 0) return;

        lock (_pendingLock)
        {
            Buffer.BlockCopy(bgr24, 0, _pending, 0, OutputFormat.BufferSize);
            _hasPending = true;
        }

        if (_frameSignal.CurrentCount == 0)
        {
            try { _frameSignal.Release(); }
            catch (SemaphoreFullException) { }
        }
    }

    private void EncodeLoop()
    {
        var parameters = new ImageEncodingParam(ImwriteFlags.JpegQuality, JpegQuality);
        using var mat = new Mat(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3);
        var local = new byte[OutputFormat.BufferSize];

        while (!_cts.IsCancellationRequested)
        {
            try { _frameSignal.Wait(_cts.Token); }
            catch (OperationCanceledException) { return; }

            lock (_pendingLock)
            {
                if (!_hasPending) continue;
                Buffer.BlockCopy(_pending, 0, local, 0, local.Length);
                _hasPending = false;
            }

            System.Runtime.InteropServices.Marshal.Copy(local, 0, mat.Data, local.Length);
            Cv2.ImEncode(".jpg", mat, out var jpeg, parameters);
            _latestJpeg = jpeg;
            Interlocked.Exchange(ref _nextJpeg, NewSignal()).TrySetResult(jpeg);
        }
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener!.AcceptTcpClientAsync(_cts.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            _ = Task.Run(() => ServeAsync(client));
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using var _ = client;
        client.NoDelay = true;
        var stream = client.GetStream();

        try
        {
            var path = await ReadRequestPathAsync(stream);
            switch (path)
            {
                case "/stream.mjpg":
                    await StreamAsync(stream);
                    break;
                case "/snapshot.jpg":
                    await SnapshotAsync(stream);
                    break;
                case "/" or "/index.html":
                    await WriteAsync(stream, "200 OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Page));
                    break;
                default:
                    await WriteAsync(stream, "404 Not Found", "text/plain", "not found"u8.ToArray());
                    break;
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
        }
    }

    private async Task StreamAsync(NetworkStream stream)
    {
        Interlocked.Increment(ref _clients);
        try
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                "HTTP/1.1 200 OK\r\n" +
                $"Content-Type: multipart/x-mixed-replace; boundary={Boundary}\r\n" +
                "Cache-Control: no-cache, no-store\r\nConnection: close\r\nAccess-Control-Allow-Origin: *\r\n\r\n"), _cts.Token);

            if (_latestJpeg is { } first)
                await WritePartAsync(stream, first);

            while (!_cts.IsCancellationRequested)
            {
                var jpeg = await _nextJpeg.Task.WaitAsync(TimeSpan.FromSeconds(2), _cts.Token)
                    .ContinueWith(t => t.IsCompletedSuccessfully ? t.Result : _latestJpeg, TaskScheduler.Default);
                if (jpeg is not null)
                    await WritePartAsync(stream, jpeg);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _clients);
        }
    }

    private async Task WritePartAsync(NetworkStream stream, byte[] jpeg)
    {
        var header = Encoding.ASCII.GetBytes(
            $"--{Boundary}\r\nContent-Type: image/jpeg\r\nContent-Length: {jpeg.Length}\r\n\r\n");
        await stream.WriteAsync(header, _cts.Token);
        await stream.WriteAsync(jpeg, _cts.Token);
        await stream.WriteAsync("\r\n"u8.ToArray(), _cts.Token);
    }

    private async Task SnapshotAsync(NetworkStream stream)
    {
        // Count as a client briefly so the encoder produces a frame.
        Interlocked.Increment(ref _clients);
        try
        {
            var jpeg = _latestJpeg ?? await _nextJpeg.Task.WaitAsync(TimeSpan.FromSeconds(2), _cts.Token);
            await WriteAsync(stream, "200 OK", "image/jpeg", jpeg);
        }
        catch (TimeoutException)
        {
            await WriteAsync(stream, "503 Service Unavailable", "text/plain", "no video yet"u8.ToArray());
        }
        finally
        {
            Interlocked.Decrement(ref _clients);
        }
    }

    private static async Task<string> ReadRequestPathAsync(NetworkStream stream)
    {
        var buffer = new byte[4096];
        int read = 0;
        while (read < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(read)).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            if (n == 0) break;
            read += n;
            if (buffer.AsSpan(0, read).IndexOf("\r\n\r\n"u8) >= 0) break;
        }

        var line = Encoding.ASCII.GetString(buffer, 0, read).Split("\r\n")[0].Split(' ');
        if (line.Length < 2) return "/";
        var path = line[1];
        int query = path.IndexOf('?');
        return query >= 0 ? path[..query] : path;
    }

    private static async Task WriteAsync(NetworkStream stream, string status, string contentType, byte[] body)
    {
        var header = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {status}\r\nContent-Type: {contentType}\r\nContent-Length: {body.Length}\r\n" +
            "Cache-Control: no-cache\r\nConnection: close\r\nAccess-Control-Allow-Origin: *\r\n\r\n");
        await stream.WriteAsync(header);
        await stream.WriteAsync(body);
    }

    private static TaskCompletionSource<byte[]> NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Black, edge-to-edge page so an OBS Browser source (1280×720) shows only the video.
    private const string Page = """
        <!DOCTYPE html>
        <html><head><meta charset="utf-8"><title>Vision</title>
        <style>html,body{margin:0;height:100%;background:#000;overflow:hidden}
        img{width:100%;height:100%;object-fit:contain;display:block}</style></head>
        <body><img src="/stream.mjpg" alt=""></body></html>
        """;

    public void Dispose()
    {
        _cts.Cancel();
        _listener?.Stop();
        _listener?.Dispose();
    }
}
