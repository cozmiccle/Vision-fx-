using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using OpenCvSharp;

using Vision.App.Platform;
using Vision.Core.Localization;
using Vision.Core.Platform;
using Vision.Core.Settings;
using Vision.Core.Video;

namespace Vision.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly FramePipeline _pipeline = new();
    private readonly DispatcherTimer _statsTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly ICameraProvider _cameras = PlatformServices.CreateCameraProvider();
    private readonly IStartupService _startup = PlatformServices.CreateStartupService();
    private readonly SemaphoreSlim _switchLock = new(1, 1);

    private readonly byte[] _previewBgra = new byte[OutputFormat.Width * OutputFormat.Height * 4];
    private readonly byte[] _blankFrame = new byte[OutputFormat.BufferSize];
    private int _previewPending;
    private int _frameCount;

    private ICameraSource? _camera;
    private CameraInfo? _source;
    private volatile bool _outputEnabled;
    private volatile bool _cameraRunning;

    public MainViewModel()
    {
        Preview = new WriteableBitmap(new PixelSize(OutputFormat.Width, OutputFormat.Height), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Opaque);
        ClearPreview();

        Status = Loc.T("App.Starting");
        Stats = string.Empty;

        Sources = new SourcesViewModel(_settings, _cameras);
        Sources.StatusChanged += s => Dispatcher.UIThread.Post(() => Status = s);
        Sources.SourceChanged += item => _ = SwitchSourceAsync(item);

        Backgrounds = new BackgroundsViewModel(_pipeline, _settings);
        Backgrounds.StatusChanged += s => Dispatcher.UIThread.Post(() => Status = s);
        Backgrounds.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BackgroundsViewModel.IsActive))
            {
                TeleportCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(TeleportHint));
            }
        };

        TeleportStyles = new TeleportStylesViewModel(_pipeline.Teleport, _settings);
        Outputs = new OutputsViewModel(_settings);

        _pipeline.StageFailed += message => Dispatcher.UIThread.Post(() =>
        {
            Backgrounds.Reset();
            Status = message;
        });
        _pipeline.FrameReady += OnFrameComposed;
        _statsTimer.Tick += (_, _) =>
        {
            UpdateStats();
            Outputs.Refresh();
        };
        Loc.LanguageChanged += OnLanguageChanged;
    }

    public SourcesViewModel Sources { get; }
    public BackgroundsViewModel Backgrounds { get; }
    public TeleportStylesViewModel TeleportStyles { get; }
    public OutputsViewModel Outputs { get; }

    /// <summary>The live preview; the same bitmap is rewritten in place, see <see cref="PreviewUpdated"/>.</summary>
    public WriteableBitmap Preview { get; }

    /// <summary>Raised on the UI thread after <see cref="Preview"/> got new pixels (the view must redraw).</summary>
    public event Action? PreviewUpdated;

    [ObservableProperty]
    public partial string Status { get; set; }

    [ObservableProperty]
    public partial string Stats { get; set; }

    public string? ActivePanel
    {
        get;
        set
        {
            if (!SetProperty(ref field, value)) return;

            OnPropertyChanged(nameof(IsPanelOpen));
            OnPropertyChanged(nameof(IsBackgroundsPanel));
            OnPropertyChanged(nameof(IsTeleportPanel));
            OnPropertyChanged(nameof(IsHelpPanel));
            OnPropertyChanged(nameof(IsSettingsPanel));
        }
    }

    public bool IsPanelOpen => ActivePanel is not null;
    public bool IsBackgroundsPanel => ActivePanel == "Backgrounds";
    public bool IsTeleportPanel => ActivePanel == "Teleport";
    public bool IsHelpPanel => ActivePanel == "Help";
    public bool IsSettingsPanel => ActivePanel == "Settings";

    public string TeleportHint => CanTeleport()
        ? Loc.T("Teleport.HintReady")
        : Loc.T("Teleport.HintNeedsBackground");

    public bool IsSourceConnected => _cameraRunning;

    public bool MirrorCameras
    {
        get => _settings.MirrorCameras;
        set
        {
            if (_settings.MirrorCameras == value) return;
            _settings.MirrorCameras = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool CanStartAtLogin => _startup.IsSupported;

    public bool StartAtLogin
    {
        get => _startup.IsSupported && _startup.IsEnabled;
        set
        {
            try
            {
                _startup.SetEnabled(value);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                Status = Loc.T("Startup.Failed", ex.Message);
            }
            OnPropertyChanged();
        }
    }

    public bool StartMinimized
    {
        get => _settings.StartMinimized;
        set
        {
            if (_settings.StartMinimized == value) return;
            _settings.StartMinimized = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool RememberSession
    {
        get => _settings.RememberSession;
        set
        {
            if (_settings.RememberSession == value) return;
            _settings.RememberSession = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<LocalizedText> MattingDevices { get; } =
    [
        new(() => Loc.T("Matting.Gpu")),
        new(() => Loc.T("Matting.Cpu")),
    ];

    private static readonly string?[] LanguageCodes = [null, .. Loc.Languages.Select(l => l.Code)];

    public IReadOnlyList<LocalizedText> Languages { get; } =
    [
        new(() => Loc.T("Language.Auto")),
        .. Loc.Languages.Select(l => new LocalizedText(() => l.NativeName)),
    ];

    public int LanguageIndex
    {
        get => Math.Max(0, Array.IndexOf(LanguageCodes, _settings.Language));
        set
        {
            if (value < 0 || value >= LanguageCodes.Length || LanguageCodes[value] == _settings.Language) return;
            _settings.Language = LanguageCodes[value];
            _settings.Save();
            OnPropertyChanged();
            Loc.SetLanguage(_settings.Language);
        }
    }

    public int MattingDeviceIndex
    {
        get => _settings.UseGpu ? 0 : 1;
        set
        {
            if (value < 0) return;
            bool useGpu = value == 0;
            if (_settings.UseGpu == useGpu) return;
            _settings.UseGpu = useGpu;
            _settings.Save();
            OnPropertyChanged();
            _ = Backgrounds.ReloadModelAsync();
        }
    }

    public string AppVersion { get; } = "Vision " + (Assembly.GetEntryAssembly()?
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? string.Empty);

    public string PlatformName { get; } = $"{RuntimeInformation.OSDescription} · {RuntimeInformation.ProcessArchitecture}";

    public bool IsLinux => OperatingSystem.IsLinux();
    public bool IsMac => OperatingSystem.IsMacOS();
    public bool IsWindows => OperatingSystem.IsWindows();

    public bool StartMinimizedSetting => _settings.StartMinimized;

    /// <summary>Last source id from settings, used to restore a demo source across restarts.</summary>
    public string? LastSource => _settings.LastSource;

    public void Start()
    {
        if (!_settings.RememberSession)
        {
            _settings.LastBackground = null;
            _settings.LastSource = null;
        }

        Outputs.Start();
        _statsTimer.Start();
        Backgrounds.Load();
        TeleportStyles.Load();
        _ = Sources.LoadAsync();
    }

    private const string DemoPrefix = "demo:";
    private CancellationTokenSource? _demo;

    /// <summary>
    /// Adds a still image as a pseudo-camera (demo / screenshots / testing without a webcam):
    /// <c>Vision --demo-image path.png</c>.
    /// </summary>
    public void AddDemoImage(string path) =>
        Sources.AddExtra(new CameraInfo(DemoPrefix + path, Loc.T("Source.Demo", Path.GetFileName(path))));

    private void StartDemo(string path)
    {
        using var image = Cv2.ImRead(path, ImreadModes.Color);
        if (image.Empty())
        {
            SetStatus(Loc.T("Camera.StartFailed", path));
            return;
        }

        var bytes = new byte[image.Width * image.Height * 3];
        Marshal.Copy(image.Data, bytes, 0, bytes.Length);
        int width = image.Width, height = image.Height;

        _demo = new CancellationTokenSource();
        var token = _demo.Token;
        _pipeline.SetMirror(false);
        _cameraRunning = true;
        _outputEnabled = true;
        NotifySourceState();
        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                if (_pipeline.Submit(bytes, width, height, PixelLayout.Bgr24))
                    Interlocked.Increment(ref _frameCount);
                await Task.Delay(33, CancellationToken.None);
            }
        });
    }

    [RelayCommand]
    private void RotateRight() => _pipeline.RotateClockwise();

    [RelayCommand]
    private void RotateLeft() => _pipeline.RotateCounterClockwise();

    [RelayCommand]
    private void Mirror() => _pipeline.ToggleMirror();

    [RelayCommand]
    private void ResetImage()
    {
        _pipeline.ResetRotation();
        _pipeline.SetMirror(_settings.MirrorCameras);
    }

    [RelayCommand]
    private void TogglePanel(string panel) => ActivePanel = ActivePanel == panel ? null : panel;

    [RelayCommand]
    private void OpenRepository() => OpenUrl("https://github.com/adamosmanski/Vision");

    [RelayCommand]
    private void OpenSupport() => OpenUrl("https://buycoffee.to/laos144");

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }
    }

    [RelayCommand(CanExecute = nameof(CanTeleport))]
    private void Teleport() => _pipeline.Teleport.Toggle();

    private bool CanTeleport() => Backgrounds.IsActive;

    private void OnLanguageChanged()
    {
        OnPropertyChanged(nameof(TeleportHint));
        Outputs.OnLanguageChanged();
        if (_camera is not null && _source is not null)
            Status = Loc.T("Camera.Active", _source.Name);
    }

    private async Task SwitchSourceAsync(CameraInfo item)
    {
        await _switchLock.WaitAsync();
        try
        {
            _source = item;
            await StopCameraAsync();
            NotifySourceState();
            ClearOutput();
            _pipeline.ResetRotation();
            _pipeline.SetMirror(_settings.MirrorCameras);

            if (item.Id.StartsWith(DemoPrefix, StringComparison.Ordinal))
            {
                StartDemo(item.Id[DemoPrefix.Length..]);
                SetStatus(Loc.T("Camera.Active", item.Name));
                return;
            }

            SetStatus(Loc.T("Camera.Starting", item.Name));
            var camera = _cameras.Create();
            camera.FrameArrived += OnCameraFrame;
            camera.Failed += message =>
            {
                _cameraRunning = false;
                NotifySourceState();
                ClearOutput();
                SetStatus(Loc.T("Camera.Stopped", message));
            };

            try
            {
                await camera.StartAsync(item.Id);
                _camera = camera;
                _cameraRunning = true;
                NotifySourceState();
                SetStatus(Loc.T("Camera.Active", item.Name));
            }
            catch (Exception ex)
            {
                camera.FrameArrived -= OnCameraFrame;
                await camera.DisposeAsync();
                SetStatus(Loc.T("Camera.StartFailed", ex.Message));
            }
        }
        finally
        {
            _switchLock.Release();
        }
    }

    private async Task StopCameraAsync()
    {
        _demo?.Cancel();
        _demo = null;
        if (_camera is null) return;

        _cameraRunning = false;
        _camera.FrameArrived -= OnCameraFrame;
        await _camera.DisposeAsync();
        _camera = null;
    }

    private void OnCameraFrame(byte[] pixels, int width, int height, PixelLayout layout)
    {
        _outputEnabled = true;
        if (_pipeline.Submit(pixels, width, height, layout))
            Interlocked.Increment(ref _frameCount);
    }

    private void OnFrameComposed(byte[] frame)
    {
        // A frame that finished after the source disconnected must not bring back a stale picture.
        if (!_outputEnabled) return;

        Outputs.Send(frame);

        if (Interlocked.Exchange(ref _previewPending, 1) == 1) return;

        using (var bgr = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, frame))
        using (var bgra = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC4, _previewBgra))
            Cv2.CvtColor(bgr, bgra, ColorConversionCodes.BGR2BGRA);

        Dispatcher.UIThread.Post(() =>
        {
            if (_outputEnabled)
                CopyToPreview(_previewBgra);
            Interlocked.Exchange(ref _previewPending, 0);
        }, DispatcherPriority.Render);
    }

    private void CopyToPreview(byte[] bgra)
    {
        using (var buffer = Preview.Lock())
        {
            int rowBytes = OutputFormat.Width * 4;
            if (buffer.RowBytes == rowBytes)
                Marshal.Copy(bgra, 0, buffer.Address, bgra.Length);
            else
                for (int y = 0; y < OutputFormat.Height; y++)
                    Marshal.Copy(bgra, y * rowBytes, buffer.Address + y * buffer.RowBytes, rowBytes);
        }
        PreviewUpdated?.Invoke();
    }

    private void ClearPreview()
    {
        var black = new byte[OutputFormat.Width * OutputFormat.Height * 4];
        for (int i = 3; i < black.Length; i += 4) black[i] = 255;
        CopyToPreview(black);
    }

    private void NotifySourceState() =>
        Dispatcher.UIThread.Post(() => OnPropertyChanged(nameof(IsSourceConnected)));

    private void SetStatus(string status) => Dispatcher.UIThread.Post(() => Status = status);

    // When the source goes away: black preview and a black virtual camera instead of a frozen frame.
    private void ClearOutput()
    {
        _outputEnabled = false;
        Outputs.Send(_blankFrame);
        Dispatcher.UIThread.Post(ClearPreview);
    }

    private void UpdateStats()
    {
        var frames = Interlocked.Exchange(ref _frameCount, 0);
        Stats = Loc.T("Stats.Format", frames, string.Empty, _pipeline.ProcessingMs, _pipeline.MattingMs);
    }

    public void Dispose()
    {
        _statsTimer.Stop();
        Loc.LanguageChanged -= OnLanguageChanged;
        if (_camera is { } camera)
        {
            camera.FrameArrived -= OnCameraFrame;
            Task.Run(() => camera.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(2));
        }
        Outputs.Dispose();
        Backgrounds.Dispose();
        _pipeline.Dispose();
    }
}
