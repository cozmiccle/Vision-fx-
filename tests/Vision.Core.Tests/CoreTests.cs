using System.Net.Http;
using System.Runtime.CompilerServices;

using OpenCvSharp;

using Vision.Core;
using Vision.Core.Backgrounds;
using Vision.Core.Effects.Concealment;
using Vision.Core.Outputs;
using Vision.Core.Platform;
using Vision.Core.Platform.Linux;
using Vision.Core.Segmentation;
using Vision.Core.Video;

using Xunit;

namespace Vision.Core.Tests;

public class PipelineTests
{
    private static Mat Gray(int width, int height) => new(height, width, MatType.CV_8UC3, Scalar.All(128));

    [Fact]
    public void Composer_letterboxes_portrait_input_to_720p()
    {
        using var pipeline = new FramePipeline();
        using var tall = Gray(480, 960);
        var frame = pipeline.ProcessNow(tall);

        Assert.Equal(OutputFormat.BufferSize, frame.Length);
        Assert.Equal(0, frame[0]); // left bar is black
        int center = (OutputFormat.Height / 2 * OutputFormat.Width + OutputFormat.Width / 2) * 3;
        Assert.Equal(128, frame[center]);
    }

    [Fact]
    public void Submit_accepts_bgra_and_bgr_frames()
    {
        using var pipeline = new FramePipeline();
        using var done = new ManualResetEventSlim();
        pipeline.FrameReady += _ => done.Set();

        var bgra = new byte[640 * 360 * 4];
        Assert.True(pipeline.Submit(bgra, 640, 360, PixelLayout.Bgra32));
        Assert.True(done.Wait(TimeSpan.FromSeconds(5)));

        done.Reset();
        SpinWait.SpinUntil(() => pipeline.Submit(new byte[640 * 360 * 3], 640, 360, PixelLayout.Bgr24), 2000);
        Assert.True(done.Wait(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void Background_replacement_runs_on_cpu()
    {
        using var pipeline = new FramePipeline();
        using var compositor = new BackgroundCompositor(
            new BackgroundMatter(AppPaths.MattingModel, useGpu: false), new InpaintConcealment());
        compositor.ReplaceBackground(new StaticBackground(Path.Combine(AppPaths.BuiltInBackgrounds, "black.png")));
        pipeline.SetBackgroundCompositor(compositor);

        // No person in a flat gray frame → everything becomes background (black).
        using var empty = Gray(1280, 720);
        var frame = pipeline.ProcessNow(empty);
        Assert.True(frame.Take(3000).All(b => b < 30));
        pipeline.SetBackgroundCompositor(null);
    }

    [Fact]
    public void Every_teleport_style_completes_a_vanish_and_reappear()
    {
        using var pipeline = new FramePipeline();
        using var compositor = new BackgroundCompositor(
            new BackgroundMatter(AppPaths.MattingModel, useGpu: false), new InpaintConcealment());
        compositor.ReplaceBackground(new StaticBackground(Path.Combine(AppPaths.BuiltInBackgrounds, "black.png")));
        pipeline.SetBackgroundCompositor(compositor);

        var teleport = pipeline.Teleport;
        teleport.FixedStep = TimeSpan.FromSeconds(0.25);
        using var input = Gray(1280, 720);

        foreach (var style in teleport.Styles)
        {
            teleport.Reset();
            teleport.Style = style;
            teleport.Toggle();
            for (int i = 0; i < 40 && teleport.Current != Effects.Teleport.TeleportEffect.State.Gone; i++)
                pipeline.ProcessNow(input);
            Assert.Equal(Effects.Teleport.TeleportEffect.State.Gone, teleport.Current);

            teleport.Toggle();
            for (int i = 0; i < 40 && teleport.Current != Effects.Teleport.TeleportEffect.State.Visible; i++)
                pipeline.ProcessNow(input);
            Assert.Equal(Effects.Teleport.TeleportEffect.State.Visible, teleport.Current);
        }
        pipeline.SetBackgroundCompositor(null);
    }
}

public class OutputTests
{
    [Fact]
    public async Task Mjpeg_stream_serves_page_snapshot_and_stream()
    {
        int port = Random.Shared.Next(20000, 40000);
        using var output = new MjpegStreamOutput(port);
        Assert.Equal(OutputState.Ready, output.State);

        using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(10) };
        var page = await http.GetStringAsync(output.Url);
        Assert.Contains("/stream.mjpg", page);

        var frame = new byte[OutputFormat.BufferSize];
        using var cts = new CancellationTokenSource();
        var feeder = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                output.Send(frame);
                await Task.Delay(20);
            }
        });

        var jpeg = await http.GetByteArrayAsync(output.Url + "snapshot.jpg");
        Assert.True(jpeg.Length > 100);
        Assert.Equal(0xFF, jpeg[0]);
        Assert.Equal(0xD8, jpeg[1]);

        using var response = await http.GetAsync(output.Url + "stream.mjpg", HttpCompletionOption.ResponseHeadersRead);
        Assert.StartsWith("multipart/x-mixed-replace", response.Content.Headers.ContentType!.ToString());
        await using var stream = await response.Content.ReadAsStreamAsync();
        var buffer = new byte[8192];
        int read = await stream.ReadAtLeastAsync(buffer, 200);
        Assert.Contains("--visionframe", System.Text.Encoding.ASCII.GetString(buffer, 0, read));
        Assert.Equal(OutputState.InUse, output.State);

        cts.Cancel();
        await feeder;
    }

    [Fact]
    public void Mjpeg_reports_busy_port()
    {
        int port = Random.Shared.Next(40000, 50000);
        using var first = new MjpegStreamOutput(port);
        using var second = new MjpegStreamOutput(port);
        Assert.Equal(OutputState.Unavailable, second.State);
        Assert.Contains(port.ToString(), second.Detail);
    }

    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    public void V4l2_structs_match_the_kernel_abi()
    {
        // linux/videodev2.h on 64-bit: sizeof(struct v4l2_capability) == 104, sizeof(struct v4l2_format) == 208.
        Assert.Equal(104, Unsafe.SizeOf<LinuxNative.V4l2Capability>());
        Assert.Equal(208, Unsafe.SizeOf<LinuxNative.V4l2Format>());
        Assert.Equal(48, Unsafe.SizeOf<LinuxNative.V4l2PixFormat>());
        Assert.Equal(0xC0D05605u, (uint)LinuxNative.VIDIOC_S_FMT);
        Assert.Equal(0x80685600u, (uint)LinuxNative.VIDIOC_QUERYCAP);
    }

    [Fact]
    public void V4l2_output_explains_missing_module()
    {
        if (!OperatingSystem.IsLinux() || V4l2LoopbackOutput.FindDevice() is not null) return;
        using var output = new V4l2LoopbackOutput();
        Assert.Equal(OutputState.Unavailable, output.State);
        output.Send(new byte[OutputFormat.BufferSize]); // must be a no-op, not a crash
    }
}

public class LibraryTests
{
    [Fact]
    public void Built_in_backgrounds_load_with_thumbnails()
    {
        var items = BackgroundLibrary.Load();
        Assert.True(items[0].IsNone);
        Assert.Contains(items, i => i.Name == "Studio");
        Assert.All(items.Where(i => !i.IsNone), i => Assert.NotNull(i.Thumbnail));
    }
}
