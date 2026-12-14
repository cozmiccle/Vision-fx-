using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

using Vision.App.ViewModels;
using Vision.Core.Backgrounds;
using Vision.Core.Localization;

namespace Vision.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;

        // With the client area extended into the title bar, leave room for the native buttons:
        // traffic lights on the left on macOS, minimize/maximize/close on the right on Windows.
        if (OperatingSystem.IsMacOS())
            TitleBarContent.Margin = new Thickness(80, 0, 0, 0);
        else if (OperatingSystem.IsWindows())
            CaptionSpacer.Width = 138;

        if (_viewModel.StartMinimizedSetting)
            WindowState = WindowState.Minimized;

        _viewModel.PreviewUpdated += () => PreviewImage.InvalidateVisual();
        _viewModel.Backgrounds.PickFile = PickBackgroundAsync;
        _viewModel.Outputs.CopyToClipboard = text => Clipboard?.SetTextAsync(text) ?? Task.CompletedTask;

        Opened += (_, _) =>
        {
            _viewModel.Start();
            ApplyCommandLine();
        };
        Closed += (_, _) => _viewModel.Dispose();
    }

    private async Task<string?> PickBackgroundAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T("Backgrounds.PickTitle"),
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(Loc.T("Backgrounds.Filter")) { Patterns = BackgroundLibrary.FilePatterns }],
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    /// <summary>
    /// Developer/demo switches:
    ///   --demo-image &lt;png&gt;   feed a still image instead of a camera
    ///   --panel &lt;name&gt;       open Backgrounds | Teleport | Help | Settings
    ///   --background &lt;name&gt;  select a background by name
    ///   --teleport-style &lt;id&gt;  pick a teleport style (blink, beam, portal...)
    ///   --teleport-after &lt;ms&gt;  trigger the teleport once, after a delay
    /// </summary>
    private void ApplyCommandLine()
    {
        var args = Environment.GetCommandLineArgs();
        string? Value(string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        if (Value("--demo-image") is { } image)
            _viewModel.AddDemoImage(Path.GetFullPath(image));
        if (Value("--panel") is { } panel)
            _viewModel.ActivePanel = panel;
        if (Value("--background") is { } background)
            _viewModel.Backgrounds.SelectedItem = _viewModel.Backgrounds.Items.FirstOrDefault(i => i.Name == background);
        if (Value("--teleport-style") is { } style)
            _viewModel.TeleportStyles.SelectedItem = _viewModel.TeleportStyles.Items.FirstOrDefault(i => i.Id == style);
        if (int.TryParse(Value("--teleport-after"), out var delay))
            Avalonia.Threading.DispatcherTimer.RunOnce(() => _viewModel.TeleportCommand.Execute(null), TimeSpan.FromMilliseconds(delay));
    }
}
