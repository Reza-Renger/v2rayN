namespace ServiceLib.Models.Dto;

public sealed record AvailabilityCheckResult(int Time, string Ip, IpInfoResult? Info = null)
{
    public string? GetValidIp() => Ip == Global.None ? null : Ip;
}