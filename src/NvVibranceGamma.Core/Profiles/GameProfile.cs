using NvVibranceGamma.Core.Gamma;

namespace NvVibranceGamma.Core.Profiles;

/// <summary>A game executable with the levels applied while it owns the foreground window.</summary>
public sealed class GameProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    /// <summary>Full path to the game executable. Preferred match key.</summary>
    public string ExecutablePath { get; set; } = string.Empty;

    /// <summary>Process name without extension; fallback when the path is unavailable.</summary>
    public string ProcessName { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    /// <summary>In-game vibrance in percent (50 = driver default, 100 = maximum).</summary>
    public double VibrancePercent { get; set; } = 100;

    /// <summary>Optional gamma override; null means "use the desktop gamma".</summary>
    public GammaSettings? Gamma { get; set; }

    public DateTimeOffset? LastUsedUtc { get; set; }

    public GameProfile Clone() => new()
    {
        Id = Id,
        Name = Name,
        ExecutablePath = ExecutablePath,
        ProcessName = ProcessName,
        Enabled = Enabled,
        VibrancePercent = VibrancePercent,
        Gamma = Gamma is null ? null : Gamma with { },
        LastUsedUtc = LastUsedUtc,
    };
}
