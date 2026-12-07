using CommunityToolkit.Mvvm.ComponentModel;
using NvVibranceGamma.Core.Profiles;

namespace NvVibranceGamma.App.ViewModels;

/// <summary>Bindable row for the game profile list.</summary>
public sealed partial class GameProfileItem : ObservableObject
{
    public GameProfileItem(GameProfile profile)
    {
        Profile = profile;
        IsEnabled = profile.Enabled;
    }

    public GameProfile Profile { get; }

    public string Name => Profile.Name;

    public string PathText => Profile.ExecutablePath;

    public string Summary => Profile.Gamma is null
        ? $"振动 {Profile.VibrancePercent:0}% · 桌面伽马"
        : $"振动 {Profile.VibrancePercent:0}% · γ {Profile.Gamma.Gamma:0.00}";

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }
}
