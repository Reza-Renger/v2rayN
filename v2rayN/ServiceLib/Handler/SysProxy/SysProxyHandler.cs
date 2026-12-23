namespace ServiceLib.Handler.SysProxy;

public static class SysProxyHandler
{
    private static readonly string _tag = "SysProxyHandler";
    private static readonly Lazy<PacManager> _pacManager = new(() => new PacManager());

    private static readonly SemaphoreSlim _gate = new(1, 1);
    private static bool _activeElsewhere;

    /// <summary>
    /// True while the system really uses the proxy of this app.
    /// </summary>
    public static bool IsActive => Utils.IsWindows() ? WindowsProxySession.IsActive : _activeElsewhere;

    /// <summary>
    /// Brings the system proxy in line with the settings.
    /// </summary>
    /// <param name="forceDisable">No core is running, so nothing may point at its port.</param>
    /// <param name="userRequest">The user has just chosen the mode, so "clear" also removes a proxy set by others.</param>
    public static async Task<bool> UpdateSysProxy(Config config, bool forceDisable, bool userRequest = false)
    {
        await _gate.WaitAsync();
        try
        {
            return Utils.IsWindows()
                ? await UpdateWindows(config, forceDisable, userRequest)
                : await UpdateOthers(config, forceDisable);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Releases the proxy without waiting; for the last moments of the process.
    /// </summary>
    public static void Close()
    {
        if (Utils.IsWindows())
        {
            WindowsProxySession.Close();
        }
    }

    /// <summary>
    /// Undoes what an earlier run left behind after a crash.
    /// </summary>
    public static void Recover(Config config)
    {
        if (Utils.IsWindows())
        {
            WindowsProxySession.Recover(config.SystemProxyItem.SysProxyType == ESysProxyType.Unchanged
                ? null
                : AppManager.Instance.GetLocalPort(EInboundProtocol.socks));
        }
    }

    /// <summary>
    /// Entry point of the helper process: waits for the app to end and cleans up if it could not.
    /// </summary>
    public static void RunGuard(int ownerPid)
    {
        if (!Utils.IsWindows())
        {
            return;
        }
        if (!Utils.HasWritePermission())
        {
            Environment.SetEnvironmentVariable(Global.LocalAppData, "1", EnvironmentVariableTarget.Process);
        }
        ProcUtils.WaitForExit(ownerPid, Timeout.Infinite);
        WindowsProxySession.Recover();
    }

    [SupportedOSPlatform("windows")]
    private static async Task<bool> UpdateWindows(Config config, bool forceDisable, bool userRequest)
    {
        var type = config.SystemProxyItem.SysProxyType;
        // In TUN mode the proxy would only be a second way into the same core.
        var enable = !forceDisable && !config.TunModeItem.EnableTun;
        var ok = true;
        try
        {
            var port = AppManager.Instance.GetLocalPort(EInboundProtocol.socks);
            switch (type)
            {
                case ESysProxyType.ForcedChange when enable:
                    var (strProxy, strExceptions) = GetWindowsProxyString(config, port);
                    ok = WindowsProxySession.Apply(strProxy, strExceptions, 2);
                    break;

                case ESysProxyType.Pac when enable:
                    ok = await SetWindowsProxyPac(port);
                    break;

                case ESysProxyType.Unchanged when enable:
                    break;

                default:
                    WindowsProxySession.Release(userRequest && type == ESysProxyType.ForcedClear);
                    break;
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            WindowsProxySession.Release();
            ok = false;
        }

        if ((type != ESysProxyType.Pac || !enable) && _pacManager.IsValueCreated)
        {
            _pacManager.Value.Stop();
        }
        if (!ok && enable)
        {
            NoticeManager.Instance.SendMessageAndEnqueue(ResUI.GbSysProxyFailed);
        }
        return ok;
    }

    private static async Task<bool> UpdateOthers(Config config, bool forceDisable)
    {
        var type = config.SystemProxyItem.SysProxyType;
        if (forceDisable && type != ESysProxyType.Unchanged)
        {
            type = ESysProxyType.ForcedClear;
        }

        try
        {
            var port = AppManager.Instance.GetLocalPort(EInboundProtocol.socks);
            switch (type)
            {
                case ESysProxyType.ForcedChange when Utils.IsLinux():
                    await ProxySettingLinux.SetProxy(Global.Loopback, port, SanitizeExceptions(config));
                    break;

                case ESysProxyType.ForcedChange when Utils.IsMacOS():
                    await ProxySettingOSX.SetProxy(Global.Loopback, port, SanitizeExceptions(config));
                    break;

                case ESysProxyType.ForcedClear when Utils.IsLinux():
                    await ProxySettingLinux.UnsetProxy();
                    break;

                case ESysProxyType.ForcedClear when Utils.IsMacOS():
                    await ProxySettingOSX.UnsetProxy();
                    break;
            }
            _activeElsewhere = type == ESysProxyType.ForcedChange;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        return true;
    }

    private static string SanitizeExceptions(Config config)
    {
        var exceptions = config.SystemProxyItem.SystemProxyExceptions;
        if (exceptions.IsNullOrEmpty())
        {
            return string.Empty;
        }

        var items = exceptions
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(item => item.Replace(" ", string.Empty))
            .Where(item => item.Length > 0);

        return string.Join(',', items);
    }

    private static (string strProxy, string strExceptions) GetWindowsProxyString(Config config, int port)
    {
        var strExceptions = (config.SystemProxyItem.SystemProxyExceptions ?? string.Empty).Replace(" ", "");
        if (config.SystemProxyItem.NotProxyLocalAddress)
        {
            strExceptions = $"<local>;{strExceptions}";
        }

        var strProxy = string.Empty;
        if (config.SystemProxyItem.SystemProxyAdvancedProtocol.IsNullOrEmpty())
        {
            strProxy = $"{Global.Loopback}:{port}";
        }
        else
        {
            strProxy = config.SystemProxyItem.SystemProxyAdvancedProtocol
                .Replace("{ip}", Global.Loopback)
                .Replace("{http_port}", port.ToString())
                .Replace("{socks_port}", port.ToString());
        }

        return (strProxy, strExceptions);
    }

    [SupportedOSPlatform("windows")]
    private static async Task<bool> SetWindowsProxyPac(int port)
    {
        var portPac = AppManager.Instance.GetLocalPort(EInboundProtocol.pac);
        await _pacManager.Value.StartAsync(port, portPac);
        var strProxy = $"{Global.HttpProtocol}{Global.Loopback}:{portPac}/pac?t={DateTime.Now.Ticks}";
        return WindowsProxySession.Apply(strProxy, string.Empty, 4);
    }
}
