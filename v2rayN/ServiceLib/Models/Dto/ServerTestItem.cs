namespace ServiceLib.Models.Dto;

public class ServerTestItem
{
    public string? IndexId { get; set; }
    public string? Address { get; set; }
    public int Port { get; set; }
    public EConfigType ConfigType { get; set; }
    public bool AllowTest { get; set; }
    public int QueueNum { get; set; }
    public ProfileItem Profile { get; set; }
    public ECoreType CoreType { get; set; }

    /// <summary>Also ask for the exit IP. Only for a single server, because it doubles the data of a ping.</summary>
    public bool LookUpIp { get; set; }
}
