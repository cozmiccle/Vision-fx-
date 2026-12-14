using System.Diagnostics;
using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Core;
using Vision.Core.Backgrounds;
using Vision.Core.Effects.Concealment;
using Vision.Core.Effects.Teleport.Styles;
using Vision.Core.Localization;
using Vision.Core.Segmentation;
using Vision.Core.Video;

// vision-render: runs the real Vision pipeline on a still image or video, offline.
//
//   vision-render smoke [--input img]                      load OpenCV + ONNX Runtime, process one frame, report
//   vision-render frames --input img --background bg --out dir [--styles a,b] [--fps 15] [--gpu]
//                                                          teleport frame sequences, one folder per style
//   vision-render still --input img --background bg --out file.png
//                                                          single frame with the background replaced

Loc.Initialize("en");
var options = Options.Parse(args);

switch (options.Command)
{
    case "smoke":
        return Smoke(options);
    case "frames":
        return Frames(options);
    case "still":
        return Still(options);
    default:
        Console.Error.WriteLine("usage: vision-render smoke|frames|still [--input path] [--background path] [--out path] [--styles ids] [--fps n] [--gpu]");
        return 2;
}

static int Smoke(Options o)
{
    Console.WriteLine($"OS: {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture})");
    Console.WriteLine($"OpenCV: {Cv2.GetVersionString()}");
    var videoIo = Cv2.GetBuildInformation().Split('\n')
        .SkipWhile(l => !l.Contains("Video I/O:")).Skip(1).TakeWhile(l => l.StartsWith("    ")).Select(l => l.Trim());
    Console.WriteLine($"OpenCV video I/O: {string.Join("; ", videoIo)}");

    using var input = o.Input is null ? Synthetic() : LoadInput(o.Input);
    using var pipeline = new FramePipeline();
    var watch = Stopwatch.StartNew();
    var plain = pipeline.ProcessNow(input);
    Console.WriteLine($"Compose: {watch.ElapsedMilliseconds} ms, mean={Mean(plain):F1}");

    using var compositor = CreateCompositor(o.UseGpu);
    Console.WriteLine($"ONNX Runtime provider: {compositor.Provider}");
    using var background = new StaticBackground(Path.Combine(AppPaths.BuiltInBackgrounds, "black.png"));
    compositor.ReplaceBackground(background);
    pipeline.SetBackgroundCompositor(compositor);

    watch.Restart();
    var output = pipeline.ProcessNow(input);
    Console.WriteLine($"Background replace: {watch.ElapsedMilliseconds} ms (first frame), mean={Mean(output):F1}");

    pipeline.SetBackgroundCompositor(null);
    compositor.ReplaceBackground(null);
    Console.WriteLine("SMOKE OK");
    return 0;
}

static int Still(Options o)
{
    using var input = LoadInput(o.Require(o.Input, "--input"));
    using var pipeline = new FramePipeline();
    using var compositor = CreateCompositor(o.UseGpu);
    var background = new StaticBackground(o.Require(o.Background, "--background"));
    compositor.ReplaceBackground(background);
    pipeline.SetBackgroundCompositor(compositor);

    // RVM is recurrent: a few passes let the mask settle as it would on live video.
    byte[] frame = [];
    for (int i = 0; i < 4; i++)
        frame = pipeline.ProcessNow(input);

    Save(frame, o.Require(o.Out, "--out"));
    pipeline.SetBackgroundCompositor(null);
    return 0;
}

static int Frames(Options o)
{
    using var input = LoadInput(o.Require(o.Input, "--input"));
    var outDir = o.Require(o.Out, "--out");
    using var pipeline = new FramePipeline();
    using var compositor = CreateCompositor(o.UseGpu);
    var background = new StaticBackground(o.Require(o.Background, "--background"));
    compositor.ReplaceBackground(background);
    pipeline.SetBackgroundCompositor(compositor);

    var teleport = pipeline.Teleport;
    teleport.FixedStep = TimeSpan.FromSeconds(1.0 / o.Fps);
    var beam = teleport.Styles.OfType<LightBeamTeleportStyle>().FirstOrDefault();

    var styles = o.Styles is null
        ? teleport.Styles
        : teleport.Styles.Where(s => o.Styles.Contains(s.Id)).ToList();

    for (int i = 0; i < 4; i++)
        pipeline.ProcessNow(input); // settle the matting state

    foreach (var style in styles)
    {
        var dir = Path.Combine(outDir, style.Id);
        Directory.CreateDirectory(dir);
        teleport.Reset();
        teleport.Style = style;
        if (beam is not null && style == beam)
            beam.Color = LightBeamTeleportStyle.Colors[1];

        int n = 0;
        void Emit(int count)
        {
            for (int i = 0; i < count; i++)
                Save(pipeline.ProcessNow(input), Path.Combine(dir, $"{n++:D4}.png"));
        }

        int guard = o.Fps * 10;
        Emit(o.Fps / 3);                    // visible
        teleport.Toggle();                  // vanish
        while (teleport.Current != Vision.Core.Effects.Teleport.TeleportEffect.State.Gone && guard-- > 0) Emit(1);
        Emit(o.Fps / 2);                    // gone
        teleport.Toggle();                  // reappear
        while (teleport.Current != Vision.Core.Effects.Teleport.TeleportEffect.State.Visible && guard-- > 0) Emit(1);
        Emit(o.Fps / 3);                    // visible again

        Console.WriteLine($"{style.Id,-14} {style.Name,-22} {n} frames");
    }

    pipeline.SetBackgroundCompositor(null);
    return 0;
}

static BackgroundCompositor CreateCompositor(bool gpu) =>
    new(new BackgroundMatter(AppPaths.MattingModel, gpu), new InpaintConcealment());

static Mat LoadInput(string path)
{
    var image = Cv2.ImRead(path, ImreadModes.Color);
    if (image.Empty())
        throw new FileNotFoundException("Can't read input image", path);
    return image;
}

static Mat Synthetic()
{
    var image = new Mat(720, 1280, MatType.CV_8UC3, new Scalar(90, 110, 130));
    Cv2.Circle(image, new Point(640, 300), 120, new Scalar(150, 170, 210), -1);
    Cv2.Rectangle(image, new Rect(470, 420, 340, 300), new Scalar(60, 60, 160), -1);
    return image;
}

static void Save(byte[] bgr, string path)
{
    using var mat = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, bgr);
    Cv2.ImWrite(path, mat);
}

static double Mean(byte[] frame)
{
    long sum = 0;
    for (int i = 0; i < frame.Length; i += 97) sum += frame[i];
    return sum / (double)(frame.Length / 97);
}

sealed record Options(string Command, string? Input, string? Background, string? Out, HashSet<string>? Styles, int Fps, bool UseGpu)
{
    public static Options Parse(string[] args)
    {
        string? Value(string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        return new Options(
            args.FirstOrDefault() ?? string.Empty,
            Value("--input"),
            Value("--background"),
            Value("--out"),
            Value("--styles")?.Split(',').ToHashSet(),
            int.TryParse(Value("--fps"), out var fps) ? fps : 15,
            args.Contains("--gpu"));
    }

    public string Require(string? value, string name) =>
        value ?? throw new ArgumentException($"{name} is required");
}
