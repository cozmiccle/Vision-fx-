namespace Vision.Core.Platform;

/// <summary>"Start at login" for the current OS.</summary>
public interface IStartupService
{
    bool IsSupported { get; }

    bool IsEnabled { get; }

    void SetEnabled(bool enabled);
}
