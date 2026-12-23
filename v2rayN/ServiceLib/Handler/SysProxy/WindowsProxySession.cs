namespace ServiceLib.Handler.SysProxy;

/// <summary>
/// Owns the Windows system proxy while it points at this app and gives the earlier settings back.
/// A small copy of the app waits for this process and cleans up when it was killed; a RunOnce entry
/// does the same after a power loss.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class WindowsProxySession
{
    private const string RunOnceName = "gorbeNG proxy cleanup";
    private static readonly string _tag = "WindowsProxySession";
    private static readonly Lock _lock = new();
    private static string? _applied;
    private static Process? _guard;
    private static bool _closed;

    private static string MarkerPath => Utils.GetConfigPath("sysProxyState.json");

    /// <summary>
    /// Reads the real settings, so it is also right when another program changed them.
    /// </summary>
    public static bool IsActive
    {
        get
        {
            var applied = _applied;
            return applied is not null && ProxySettingWindows.GetCurrent().Uses(applied);
        }
    }

    public static bool Apply(string address, string? exceptions, int type)
    {
        lock (_lock)
        {
            if (_closed)
            {
                return false;
            }

            var current = ProxySettingWindows.GetCurrent();
            var marker = LoadMarker();
            var previous = marker is not null && current.Uses(marker.Applied)
                ? marker.Previous
                : current.WorthRestoring();

            // Written before the change: a crash in between must leave a trace.
            SaveMarker(new SysProxyMarker { OwnerPid = Environment.ProcessId, Applied = address, Previous = previous });
            _applied = address;
            ProxySettingWindows.SetProxy(address, exceptions, type);
            StartGuard();
            return ProxySettingWindows.GetCurrent().Uses(address);
        }
    }

    /// <param name="clearOthers">The user asked for no proxy, so settings of other programs go as well.</param>
    public static void Release(bool clearOthers = false)
    {
        lock (_lock)
        {
            var current = ProxySettingWindows.GetCurrent();
            var marker = LoadMarker();
            if (current.Uses(marker?.Applied ?? _applied))
            {
                Restore(marker?.Previous);
            }
            else if (clearOthers && current.IsSet)
            {
                ProxySettingWindows.UnsetProxy();
            }
            _applied = null;
            DeleteMarker();
            StopGuard();
        }
    }

    /// <summary>
    /// Releases the proxy for good; a connection attempt that is still running cannot set it again.
    /// </summary>
    public static void Close()
    {
        lock (_lock)
        {
            _closed = true;
            if (_applied is not null)
            {
                Release();
            }
        }
    }

    /// <summary>
    /// Undoes a proxy whose owner ended without releasing it.
    /// </summary>
    /// <param name="localPort">When given, a proxy on this port without any marker counts as left over too.</param>
    public static void Recover(int? localPort = null)
    {
        lock (_lock)
        {
            var current = ProxySettingWindows.GetCurrent();
            var marker = LoadMarker();
            if (marker is null)
            {
                if (localPort is { } port && current.Uses($"{Global.Loopback}:{port}") && !IsListening(port))
                {
                    ProxySettingWindows.UnsetProxy();
                }
                return;
            }
            if (marker.OwnerPid != Environment.ProcessId && IsAppRunning(marker.OwnerPid))
            {
                return;
            }
            if (current.Uses(marker.Applied))
            {
                Restore(marker.Previous);
                Logging.SaveLog($"{_tag}: restored the proxy settings after an unexpected exit");
            }
            DeleteMarker();
        }
    }

    private static void Restore(SysProxyState? previous)
    {
        if (previous?.PacUrl.IsNotEmpty() == true)
        {
            ProxySettingWindows.SetProxy(previous.PacUrl, string.Empty, 4);
        }
        else if (previous?.Server.IsNotEmpty() == true)
        {
            ProxySettingWindows.SetProxy(previous.Server, previous.Exceptions, 2);
        }
        else
        {
            ProxySettingWindows.UnsetProxy();
        }
    }

    private static bool IsAppRunning(int pid)
    {
        try
        {
            using var owner = Process.GetProcessById(pid);
            using var self = Process.GetCurrentProcess();
            return !owner.HasExited && owner.ProcessName == self.ProcessName;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Another client may legitimately use the same port right now.
    /// </summary>
    private static bool IsListening(int port)
    {
        try
        {
            return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(t => t.Port == port);
        }
        catch (NetworkInformationException)
        {
            return false;
        }
    }

    private static void StartGuard()
    {
        try
        {
            if (_guard is { HasExited: false })
            {
                return;
            }
            var info = new ProcessStartInfo
            {
                FileName = Utils.GetExePath(),
                WorkingDirectory = Utils.StartupPath(),
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            info.ArgumentList.Add(Global.ProxyGuard);
            info.ArgumentList.Add(Environment.ProcessId.ToString());
            _guard = Process.Start(info);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private static void StopGuard()
    {
        try
        {
            if (_guard is { HasExited: false })
            {
                _guard.Kill();
            }
            _guard?.Dispose();
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        _guard = null;
    }

    private static SysProxyMarker? LoadMarker()
    {
        try
        {
            return File.Exists(MarkerPath)
                ? JsonUtils.Deserialize<SysProxyMarker>(File.ReadAllText(MarkerPath))
                : null;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return null;
        }
    }

    private static void SaveMarker(SysProxyMarker marker)
    {
        try
        {
            File.WriteAllText(MarkerPath, JsonUtils.Serialize(marker));
            WindowsUtils.RegWriteValue(Global.RunOnceRegPath, RunOnceName, $"\"{Utils.GetExePath()}\" {Global.ProxyGuard}");
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private static void DeleteMarker()
    {
        try
        {
            if (File.Exists(MarkerPath))
            {
                File.Delete(MarkerPath);
                WindowsUtils.RegWriteValue(Global.RunOnceRegPath, RunOnceName, string.Empty);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }
}
