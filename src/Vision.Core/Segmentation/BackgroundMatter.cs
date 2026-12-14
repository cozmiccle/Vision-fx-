using System.Diagnostics;

using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Vision.Core.Segmentation;

public sealed class BackgroundMatter : IDisposable
{
    public const int Width = 640;
    public const int Height = 360;
    private const float DownsampleRatio = 0.5f;

    private readonly InferenceSession _session;
    private readonly float[] _input = new float[3 * Width * Height];
    private readonly byte[] _alpha = new byte[Width * Height];
    private readonly DenseTensor<float> _ratio = new(new[] { DownsampleRatio }, new[] { 1 });
    private DenseTensor<float> _r1 = EmptyState(), _r2 = EmptyState(), _r3 = EmptyState(), _r4 = EmptyState();
    public void ResetState() => _r1 = _r2 = _r3 = _r4 = EmptyState();
    public BackgroundMatter(string modelPath, bool useGpu = true)
    {
        (_session, Provider) = useGpu ? CreateSession(modelPath) : (new InferenceSession(modelPath), "CPU");
    }

    public string Provider { get; }

    public double LastMs { get; private set; }

    public byte[] Process(byte[] bgr)
    {
        var started = Stopwatch.GetTimestamp();

        const int plane = Width * Height;
        for (int i = 0, p = 0; i < plane; i++, p += 3)
        {
            _input[i] = bgr[p + 2] / 255f;
            _input[plane + i] = bgr[p + 1] / 255f;
            _input[2 * plane + i] = bgr[p] / 255f;
        }

        var inputs = new[]
        {
            NamedOnnxValue.CreateFromTensor("src", new DenseTensor<float>(_input, new[] { 1, 3, Height, Width })),
            NamedOnnxValue.CreateFromTensor("r1i", _r1),
            NamedOnnxValue.CreateFromTensor("r2i", _r2),
            NamedOnnxValue.CreateFromTensor("r3i", _r3),
            NamedOnnxValue.CreateFromTensor("r4i", _r4),
            NamedOnnxValue.CreateFromTensor("downsample_ratio", _ratio),
        };

        using var results = _session.Run(inputs);
        foreach (var result in results)
        {
            var tensor = result.AsTensor<float>();
            switch (result.Name)
            {
                case "pha": WriteAlpha(tensor); break;
                case "r1o": _r1 = Clone(tensor); break;
                case "r2o": _r2 = Clone(tensor); break;
                case "r3o": _r3 = Clone(tensor); break;
                case "r4o": _r4 = Clone(tensor); break;
            }
        }

        LastMs = LastMs * 0.9 + Stopwatch.GetElapsedTime(started).TotalMilliseconds * 0.1;
        return _alpha;
    }

    private void WriteAlpha(Tensor<float> pha)
    {
        var values = pha.ToArray();
        for (int i = 0; i < _alpha.Length; i++)
            _alpha[i] = (byte)(Math.Clamp(values[i], 0f, 1f) * 255f + 0.5f);
    }

    private static DenseTensor<float> Clone(Tensor<float> t) => new(t.ToArray(), t.Dimensions.ToArray());

    private static DenseTensor<float> EmptyState() => new(new float[1], new[] { 1, 1, 1, 1 });

    /// <summary>
    /// Tries the platform's GPU route first — DirectML on Windows, Core ML (GPU / Neural Engine) on macOS,
    /// CUDA on Linux when the CUDA build of ONNX Runtime is installed — and falls back to the CPU.
    /// </summary>
    private static (InferenceSession Session, string Provider) CreateSession(string path)
    {
        var options = new SessionOptions
        {
            EnableMemoryPattern = false,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
        };

        try
        {
            string provider;
            if (OperatingSystem.IsWindows())
            {
                options.AppendExecutionProvider_DML(0);
                provider = "GPU · DirectML";
            }
            else if (OperatingSystem.IsMacOS())
            {
                options.AppendExecutionProvider_CoreML(CoreMLFlags.COREML_FLAG_ENABLE_ON_SUBGRAPH);
                provider = "GPU · Core ML";
            }
            else
            {
                options.AppendExecutionProvider_CUDA(0);
                provider = "GPU · CUDA";
            }
            return (new InferenceSession(path, options), provider);
        }
        catch (Exception ex) when (ex is OnnxRuntimeException or EntryPointNotFoundException or DllNotFoundException or NotSupportedException)
        {
            options.Dispose();
            return (new InferenceSession(path), "CPU");
        }
    }

    public void Dispose() => _session.Dispose();
}