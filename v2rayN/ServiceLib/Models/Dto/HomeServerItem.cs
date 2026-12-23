namespace ServiceLib.Models.Dto;

public sealed class HomeServerItem(ProfileItemModel profile, bool isFavorite)
{
    public ProfileItemModel Profile { get; } = profile;
    public bool IsFavorite { get; } = isFavorite;
    public string? CountryCode { get; } = CountryDetector.Detect(profile.Remarks, profile.IpInfo);
}
