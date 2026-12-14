using System.ComponentModel;

using Avalonia.Data;
using Avalonia.Markup.Xaml;

using Vision.Core.Localization;

namespace Vision.App.Localization;

/// <summary>Binding source for {loc:T Key}; refreshes every text in the UI when the language changes.</summary>
public sealed class LocSource : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs AllItems = new("Item[]");

    private LocSource() => Loc.LanguageChanged += () => PropertyChanged?.Invoke(this, AllItems);

    public static LocSource Instance { get; } = new();

    public string this[string key] => Loc.T(key);

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>Markup extension: <c>Text="{loc:T Ui.Settings}"</c>.</summary>
public sealed class TExtension : MarkupExtension
{
    public TExtension()
    {
    }

    public TExtension(string key) => Key = key;

    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = LocSource.Instance, Mode = BindingMode.OneWay };
}
