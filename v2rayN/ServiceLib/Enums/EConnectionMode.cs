namespace ServiceLib.Enums;

/// <summary>
/// How the traffic of this computer reaches the core. Exactly one mode is chosen at a time.
/// </summary>
public enum EConnectionMode
{
    SystemProxy = 0,
    Tun = 1,
    LocalOnly = 2
}
