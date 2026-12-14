using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Core.Localization;
using Vision.Core.Platform;
using Vision.Core.Settings;

namespace Vision.App.ViewModels;

/// <summary>The camera picker in the top bar.</summary>
public sealed partial class SourcesViewModel(AppSettings settings, ICameraProvider cameras) : ObservableObject
{
    private CameraInfo? _selected;
    private bool _refreshing;

    public ObservableCollection<CameraInfo> Items { get; } = [];

    public event Action<CameraInfo>? SourceChanged;
    public event Action<string>? StatusChanged;

    public CameraInfo? SelectedItem
    {
        get => _selected;
        set
        {
            if (_refreshing || value is null || value == _selected) return;

            _selected = value;
            OnPropertyChanged();
            settings.LastSource = value.Id;
            settings.Save();
            SourceChanged?.Invoke(value);
        }
    }

    private readonly List<CameraInfo> _extras = [];

    public bool HasCameras => Items.Count > 0;

    /// <summary>Adds a non-camera source (demo image) that survives refreshes, and selects it.</summary>
    public void AddExtra(CameraInfo source)
    {
        _extras.Add(source);
        Items.Add(source);
        OnPropertyChanged(nameof(HasCameras));
        SelectedItem = source;
    }

    public async Task LoadAsync()
    {
        await RefreshAsync();
        SelectedItem = Items.FirstOrDefault(i => i.Id == settings.LastSource) ?? Items.FirstOrDefault();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IReadOnlyList<CameraInfo> found;
        try
        {
            found = await cameras.FindAllAsync();
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(Loc.T("Sources.SearchFailed", ex.Message));
            return;
        }

        var selectedId = _selected?.Id;
        _refreshing = true;
        try
        {
            // Update in place rather than Clear()+Add(): clearing makes the ComboBox drop its selection.
            var wanted = found.Concat(_extras).ToList();
            foreach (var stale in Items.Where(i => !wanted.Contains(i)).ToList())
                Items.Remove(stale);
            for (int i = 0; i < wanted.Count; i++)
            {
                int at = Items.IndexOf(wanted[i]);
                if (at < 0) Items.Insert(i, wanted[i]);
                else if (at != i) Items.Move(at, i);
            }
        }
        finally
        {
            _refreshing = false;
        }
        OnPropertyChanged(nameof(HasCameras));

        if (selectedId is not null)
        {
            var match = Items.FirstOrDefault(i => i.Id == selectedId);
            if (match is not null)
            {
                _selected = match;
                OnPropertyChanged(nameof(SelectedItem));
            }
            else
            {
                _selected = null;
                SelectedItem = Items.FirstOrDefault();
            }
        }

        StatusChanged?.Invoke(found.Count switch
        {
            0 => Loc.T("Sources.None"),
            1 => Loc.T("Sources.One"),
            _ => Loc.T("Sources.Many", found.Count),
        });
    }
}
