using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

using Vision.App.Views;
using Vision.Core.Localization;
using Vision.Core.Settings;

namespace Vision.App;

public sealed class App : Application
{
    public override void Initialize()
    {
        Loc.Initialize(AppSettings.Load().Language);
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();

        base.OnFrameworkInitializationCompleted();
    }
}
