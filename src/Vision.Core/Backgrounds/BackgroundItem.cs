using Vision.Core.Localization;

namespace Vision.Core.Backgrounds;

public sealed class BackgroundItem
{
    public static BackgroundItem None { get; } = new() { Name = Loc.T("Backgrounds.None") };

    public required string Name { get; init; }
    public string? FilePath { get; init; }
    public bool IsVideo { get; init; }
    public bool IsUserAdded { get; init; }
    /// <summary>Small PNG preview (about 192 px wide) for the UI to decode.</summary>
    public byte[]? Thumbnail { get; init; }
    public bool IsNone => FilePath is null;
}