using System.Globalization;

using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace Vision.App.Converters;

/// <summary>Encoded image bytes (PNG/JPEG thumbnail from Vision.Core) → Avalonia bitmap.</summary>
public sealed class BytesToBitmapConverter : IValueConverter
{
    public static BytesToBitmapConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is byte[] { Length: > 0 } bytes ? new Bitmap(new MemoryStream(bytes)) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
