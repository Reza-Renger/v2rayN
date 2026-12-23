namespace ServiceLib.Models.Dto;

public sealed record CdnScanOptions
{
    public string Ranges { get; init; } = string.Empty;
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; } = 443;
    public int SampleCount { get; init; } = 200;
    public int Concurrency { get; init; } = 32;
    public int TimeoutMs { get; init; } = 3000;
}

public sealed record CdnScanResult(string Ip, int TcpMs, int TotalMs, string Colo)
{
    public string TcpText => $"{TcpMs} ms";
    public string TotalText => $"{TotalMs} ms";
}
