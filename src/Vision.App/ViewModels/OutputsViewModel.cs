using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.App.Platform;
using Vision.Core.Localization;
using Vision.Core.Outputs;
using Vision.Core.Platform;
using Vision.Core.Settings;

namespace Vision.App.ViewModels;

/// <summary>One output as shown in Settings and in the status pill.</summary>
public sealed partial class OutputItem(IVideoOutput output) : ObservableObject
{
    public IVideoOutput Output => output;

    public string Name => output.DisplayName;

    [ObservableProperty]
    public partial OutputState State { get; private set; } = output.State;

    [ObservableProperty]
    public partial string Detail { get; private set; } = output.Detail;

    public string StateText => Loc.T(State switch
    {
        OutputState.InUse => "Output.InUse",
        OutputState.Ready => "Output.Ready",
        _ => "Output.Unavailable",
    });

    public bool IsInUse => State == OutputState.InUse;
    public bool IsUnavailable => State == OutputState.Unavailable;

    public void Refresh()
    {
        State = output.State;
        Detail = output.Detail;
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(IsInUse));
        OnPropertyChanged(nameof(IsUnavailable));
        OnPropertyChanged(nameof(Name));
    }
}

/// <summary>
/// Owns every place finished frames go: the OS virtual camera and the MJPEG stream for OBS/browsers.
/// <see cref="Send"/> runs on the pipeline thread.
/// </summary>
public sealed partial class OutputsViewModel(AppSettings settings) : ObservableObject, IDisposable
{
    private volatile IVideoOutput[] _active = [];
    private IVideoOutput? _virtualCamera;
    private MjpegStreamOutput? _stream;

    public ObservableCollection<OutputItem> Items { get; } = [];

    /// <summary>Set by the window: copies text to the clipboard.</summary>
    public Func<string, Task>? CopyToClipboard { get; set; }

    public string VirtualCameraDeviceName => PlatformServices.VirtualCameraDeviceName;

    public string StreamUrl => $"http://127.0.0.1:{settings.StreamPort}/";

    public string ObsSteps => Loc.T("Help.ObsSteps", StreamUrl);

    public string LinuxSetupCommand => OperatingSystem.IsLinux() ? V4l2LoopbackOutput.SetupCommand : string.Empty;

    public bool IsLinux => OperatingSystem.IsLinux();
    public bool IsMac => OperatingSystem.IsMacOS();
    public bool IsWindows => OperatingSystem.IsWindows();

    public bool VirtualCameraEnabled
    {
        get => settings.VirtualCameraEnabled;
        set
        {
            if (settings.VirtualCameraEnabled == value) return;
            settings.VirtualCameraEnabled = value;
            settings.Save();
            OnPropertyChanged();
            Rebuild();
        }
    }

    public bool StreamEnabled
    {
        get => settings.StreamEnabled;
        set
        {
            if (settings.StreamEnabled == value) return;
            settings.StreamEnabled = value;
            settings.Save();
            OnPropertyChanged();
            Rebuild();
        }
    }

    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string SummaryTooltip { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial OutputState SummaryState { get; private set; }

    public bool SummaryInUse => SummaryState == OutputState.InUse;
    public bool SummaryUnavailable => SummaryState == OutputState.Unavailable;

    public void Start() => Rebuild();

    public void Send(byte[] frame)
    {
        foreach (var output in _active)
            output.Send(frame);
    }

    public void Refresh()
    {
        foreach (var item in Items)
            item.Refresh();

        var best = Items
            .Where(i => i.Output.Id != "mjpeg" || i.State != OutputState.Unavailable)
            .OrderByDescending(i => i.State)
            .ThenBy(i => i.Output.Id == "mjpeg") // prefer naming the virtual camera
            .FirstOrDefault();

        if (best is null)
        {
            SummaryState = OutputState.Unavailable;
            Summary = Loc.T("Output.None");
        }
        else
        {
            SummaryState = best.State;
            Summary = $"{best.Name} · {best.StateText}";
        }

        SummaryTooltip = string.Join("\n", Items.Select(i => $"{i.Name}: {i.StateText} — {i.Detail}"));
        OnPropertyChanged(nameof(SummaryInUse));
        OnPropertyChanged(nameof(SummaryUnavailable));
    }

    public void OnLanguageChanged()
    {
        OnPropertyChanged(nameof(ObsSteps));
        Refresh();
    }

    [RelayCommand]
    private async Task CopyStreamUrl()
    {
        if (CopyToClipboard is not null)
            await CopyToClipboard(StreamUrl);
    }

    [RelayCommand]
    private async Task CopySetupCommand()
    {
        if (CopyToClipboard is not null)
            await CopyToClipboard(LinuxSetupCommand);
    }

    /// <summary>Re-reads the settings: starts outputs that were switched on, stops those switched off.</summary>
    [RelayCommand]
    private void Rebuild()
    {
        if (settings.VirtualCameraEnabled)
            _virtualCamera ??= PlatformServices.CreateVirtualCamera();
        else
            DisposeAndClear(ref _virtualCamera);

        // Retry a virtual camera that failed earlier (e.g. after `modprobe v4l2loopback`).
        if (_virtualCamera is { State: OutputState.Unavailable })
        {
            DisposeAndClear(ref _virtualCamera);
            _virtualCamera = PlatformServices.CreateVirtualCamera();
        }

        if (settings.StreamEnabled)
            _stream ??= new MjpegStreamOutput(settings.StreamPort);
        else
            DisposeAndClear(ref _stream);

        var outputs = new List<IVideoOutput>();
        if (_virtualCamera is not null) outputs.Add(_virtualCamera);
        if (_stream is not null) outputs.Add(_stream);
        _active = outputs.ToArray();

        Items.Clear();
        foreach (var output in outputs)
            Items.Add(new OutputItem(output));
        Refresh();
    }

    private void DisposeAndClear<T>(ref T? output) where T : class, IVideoOutput
    {
        var old = output;
        output = null;
        _active = _active.Where(o => o != old).ToArray();
        old?.Dispose();
    }

    public void Dispose()
    {
        var outputs = _active;
        _active = [];
        foreach (var output in outputs)
            output.Dispose();
    }
}
