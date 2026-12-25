namespace ServiceLib.Handler;

/// <summary>
/// Keeps traffic from leaving without the VPN while a connection is wanted but not there.
/// TUN mode: the Windows firewall blocks every program. System proxy: the proxy keeps pointing at the
/// closed port, which stops the programs that use it.
/// </summary>
public static class KillSwitchHandler
{
    private static readonly string _tag = "KillSwitchHandler";
    private static readonly object _lock = new();
    private static WindowsKillSwitch? _firewall;
    private static int _dnsUsers;

    public static bool IsEnabled(Config? config)
    {
        return Utils.IsWindows() && config?.KillSwitchItem?.Enabled == true;
    }

    /// <summary>
    /// True while traffic is held back because there is no connection.
    /// </summary>
    public static bool IsHolding(Config? config)
    {
        return IsEnabled(config)
            && !CoreManager.Instance.UserStopped
            && !CoreManager.Instance.IsRunning
            && (config!.TunModeItem.EnableTun ? _firewall is not null : SysProxyHandler.IsActive);
    }

    /// <summary>
    /// Closes the firewall in TUN mode. Called before the old connection is taken down, so that nothing slips out in between.
    /// </summary>
    public static void BeginAttempt(Config config)
    {
        if (!IsEnabled(config) || !config.TunModeItem.EnableTun)
        {
            Release();
            return;
        }
        Run(() =>
        {
            _firewall ??= WindowsKillSwitch.Open(GetPrograms());
            _firewall.AllowDns(_dnsUsers > 0);
        });
    }

    /// <summary>
    /// The address of a server has to be found while everything else is blocked. Every call needs a <see cref="CloseDns"/>.
    /// </summary>
    public static void OpenDns()
    {
        Run(() =>
        {
            _dnsUsers++;
            _firewall?.AllowDns(true);
        });
    }

    public static void CloseDns()
    {
        Run(() =>
        {
            _dnsUsers--;
            _firewall?.AllowDns(_dnsUsers > 0);
        });
    }

    /// <summary>
    /// Opens the way into the TUN adapter that has just come up.
    /// </summary>
    public static void AllowTunnel()
    {
        if (_firewall is not null)
        {
            Run(() => _firewall?.AllowAdapters(NetworkInterface.GetAllNetworkInterfaces()
                .Select(t => t.Name)
                .Where(CoreManager.IsOwnTun)));
        }
    }

    public static void Release()
    {
        if (!Utils.IsWindows())
        {
            return;
        }
        lock (_lock)
        {
            _firewall?.Dispose();
            _firewall = null;
        }
    }

    private static void Run(Action action)
    {
        if (!Utils.IsWindows())
        {
            return;
        }
        try
        {
            lock (_lock)
            {
                action();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            NoticeManager.Instance.SendMessageAndEnqueue($"{ResUI.GbKillSwitchFailed} {ex.Message}");
        }
    }

    private static List<string> GetPrograms()
    {
        var programs = CoreInfoManager.Instance.GetCoreInfo()
            .Where(t => t.CoreType != ECoreType.v2rayN)
            .SelectMany(t => (t.CoreExes ?? []).Select(name => Utils.GetBinPath(Utils.GetExeName(name), t.CoreType.ToString())))
            .ToList();
        // The app itself fetches subscriptions and looks for a working server.
        if (Environment.ProcessPath is { } self)
        {
            programs.Add(self);
        }
        return programs;
    }
}
