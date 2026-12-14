using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Core;
using Vision.Core.Backgrounds;
using Vision.Core.Effects.Concealment;
using Vision.Core.Localization;
using Vision.Core.Segmentation;
using Vision.Core.Settings;
using Vision.Core.Video;

namespace Vision.App.ViewModels;

public sealed partial class BackgroundsViewModel(FramePipeline pipeline, AppSettings settings) : ObservableObject, IDisposable
{
    private readonly SemaphoreSlim _applyLock = new(1, 1);
    private BackgroundCompositor? _compositor;
    private bool _suppressApply;

    public event Action<string>? StatusChanged;

    /// <summary>Set by the window: shows an "open file" dialog and returns the chosen path.</summary>
    public Func<Task<string?>>? PickFile { get; set; }

    public ObservableCollection<BackgroundItem> Items { get; } = [];

    public BackgroundItem? SelectedItem
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && !_suppressApply)
                _ = ApplyAsync(value ?? BackgroundItem.None);
        }
    }

    public bool IsActive => _compositor is not null && SelectedItem is { IsNone: false };

    public void Load()
    {
        foreach (var item in BackgroundLibrary.Load())
            Items.Add(item);

        var last = Items.FirstOrDefault(i =>
            string.Equals(i.FilePath, settings.LastBackground, StringComparison.OrdinalIgnoreCase));

        if (last is { IsNone: false })
            SelectedItem = last;
        else
            SelectWithoutApplying(BackgroundItem.None);
    }

    public void Reset()
    {
        SelectWithoutApplying(BackgroundItem.None);
        OnPropertyChanged(nameof(IsActive));
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var path = PickFile is null ? null : await PickFile();
        if (path is null) return;

        try
        {
            var item = BackgroundLibrary.Import(path);
            Items.Add(item);
            SelectedItem = item;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            StatusChanged?.Invoke(Loc.T("Backgrounds.AddFailed", ex.Message));
        }
    }

    private async Task ApplyAsync(BackgroundItem item)
    {
        await _applyLock.WaitAsync();
        try
        {
            if (item.IsNone)
            {
                pipeline.SetBackgroundCompositor(null);
                _compositor?.ReplaceBackground(null)?.Dispose();
                Save(null);
                StatusChanged?.Invoke(Loc.T("Backgrounds.Off"));
                return;
            }

            await EnsureCompositorAsync();

            IBackgroundSource source = await Task.Run<IBackgroundSource>(() => item.IsVideo
                ? new VideoBackground(item.FilePath!)
                : new StaticBackground(item.FilePath!));

            _compositor!.ReplaceBackground(source)?.Dispose();
            pipeline.SetBackgroundCompositor(_compositor);

            Save(item.FilePath);
            StatusChanged?.Invoke(Loc.T("Backgrounds.Active", item.Name, _compositor!.Provider));
        }
        catch (Exception ex)
        {
            pipeline.SetBackgroundCompositor(null);
            SelectWithoutApplying(BackgroundItem.None);
            StatusChanged?.Invoke(Loc.T("Backgrounds.SetFailed", ex.Message));
        }
        finally
        {
            OnPropertyChanged(nameof(IsActive));
            _applyLock.Release();
        }
    }

    public async Task ReloadModelAsync()
    {
        await _applyLock.WaitAsync();
        try
        {
            pipeline.SetBackgroundCompositor(null);
            _compositor?.Dispose();
            _compositor = null;
        }
        finally
        {
            _applyLock.Release();
        }

        OnPropertyChanged(nameof(IsActive));
        if (SelectedItem is { IsNone: false } item)
            await ApplyAsync(item);
    }

    private async Task EnsureCompositorAsync()
    {
        if (_compositor is not null) return;

        StatusChanged?.Invoke(Loc.T("Backgrounds.LoadingModel"));
        var matter = await Task.Run(() => new BackgroundMatter(AppPaths.MattingModel, settings.UseGpu));
        _compositor = new BackgroundCompositor(matter, new InpaintConcealment());
        StatusChanged?.Invoke(Loc.T("Backgrounds.ModelReady", _compositor.Provider));
    }

    private void SelectWithoutApplying(BackgroundItem item)
    {
        _suppressApply = true;
        SelectedItem = item;
        _suppressApply = false;
    }

    private void Save(string? path)
    {
        settings.LastBackground = path;
        settings.Save();
    }

    public void Dispose()
    {
        pipeline.SetBackgroundCompositor(null);
        _compositor?.Dispose();
        _applyLock.Dispose();
    }
}
