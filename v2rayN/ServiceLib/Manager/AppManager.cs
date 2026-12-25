using System.Globalization;

namespace ServiceLib.Manager;

public sealed class AppManager
{
    #region Property

    private static readonly Lazy<AppManager> _instance = new(() => new());
    private static Config CurrentConfig => ConfigState.Instance.Current;
    private int? _statePort;
    private int? _statePort2;
    public static AppManager Instance => _instance.Value;
    public IWindowDialog WindowDialog { get; set; } = null!;

    public int StatePort
    {
        get
        {
            _statePort ??= Utils.GetFreePort(GetLocalPort(EInboundProtocol.api));
            return _statePort.Value;
        }
    }

    public int StatePort2
    {
        get
        {
            _statePort2 ??= Utils.GetFreePort(GetLocalPort(EInboundProtocol.api2));
            return _statePort2.Value + (CurrentConfig.TunModeItem.EnableTun ? 1 : 0);
        }
    }

    public string LinuxSudoPwd { get; set; }

    public bool ShowInTaskbar { get; set; }

    public ECoreType RunningCoreType { get; set; }

    public bool IsRunningCore(ECoreType type)
    {
        switch (type)
        {
            case ECoreType.Xray when RunningCoreType is ECoreType.Xray or ECoreType.v2fly or ECoreType.v2fly_v5:
            case ECoreType.sing_box when RunningCoreType is ECoreType.sing_box or ECoreType.mihomo:
                return true;

            default:
                return false;
        }
    }

    public Dictionary<ECoreType, string> LastCheckUpdateResults { get; set; } = new();

    public void SetLastCheckUpdateResult(ECoreType coreType, string result)
    {
        LastCheckUpdateResults[coreType] = result;
    }

    #endregion Property

    #region App

    public bool InitApp()
    {
        if (Utils.HasWritePermission() == false)
        {
            Environment.SetEnvironmentVariable(Global.LocalAppData, "1", EnvironmentVariableTarget.Process);
        }

        Logging.Setup();
        if (ConfigTextHandler.Init() != true)
        {
            return false;
        }
        Thread.CurrentThread.CurrentUICulture = new(CurrentConfig.UiItem.CurrentLanguage);
        CultureInfo.DefaultThreadCurrentUICulture = Thread.CurrentThread.CurrentUICulture;

        //Under Win10
        if (Utils.IsWindows() && Environment.OSVersion.Version.Major < 10)
        {
            Environment.SetEnvironmentVariable("DOTNET_EnableWriteXorExecute", "0", EnvironmentVariableTarget.User);
        }

        SQLiteHelper.Instance.CreateTable<SubItem>();
        SQLiteHelper.Instance.CreateTable<ProfileItem>();
        SQLiteHelper.Instance.CreateTable<ServerStatItem>();
        SQLiteHelper.Instance.CreateTable<RoutingItem>();
        SQLiteHelper.Instance.CreateTable<ProfileExItem>();
        SQLiteHelper.Instance.CreateTable<DNSItem>();
        SQLiteHelper.Instance.CreateTable<FullConfigTemplateItem>();
#pragma warning disable CS0618
        SQLiteHelper.Instance.CreateTable<ProfileGroupItem>();
#pragma warning restore CS0618
        return true;
    }

    public bool InitComponents()
    {
        Logging.SaveLog($"{Global.AppName} start up | {Utils.GetRuntimeInfo()}");
        Logging.LoggingEnabled(CurrentConfig.GuiItem.EnableLog);

        //First determine the port value
        _ = StatePort;
        _ = StatePort2;

        Task.Run(async () => await ConfigDbHandler.MigrateSubItemTypes()).Wait();

        Task.Run(async () => await ConfigDbHandler.MigrateProfileExtra()).Wait();

        Task.Run(async () => await ConfigDbHandler.MigrateRoutingRuleFinal()).Wait();

        Task.Run(async () => await ConfigDbHandler.MigrateRoutingRuleConditions()).Wait();

        Task.Run(async () => await ConfigTextHandler.MigrateConfigText()).Wait();

        return true;
    }

    public bool Reset()
    {
        _statePort = null;
        _statePort2 = null;
        return true;
    }

    public async Task AppExitAsync(bool needShutdown)
    {
        Logging.SaveLog("AppExitAsync Begin");
        // A connection attempt that is still running must not start another core.
        CoreManager.Instance.UserStopped = true;

        // The network settings come first and one failing step must not skip the others.
        await RunExitStep(() => SysProxyHandler.UpdateSysProxy(CurrentConfig, true));
        await RunExitStep(() =>
        {
            SysProxyHandler.Close();
            return Task.CompletedTask;
        });
        await RunExitStep(async () =>
        {
            AppEvents.AppExitRequested.Publish();
            await Task.Delay(50); //Wait for AppExitRequested to be processed
        });
        await RunExitStep(() => ConfigTextHandler.SaveConfig());
        await RunExitStep(() => CoreManager.Instance.CoreStop());
        await RunExitStep(() =>
        {
            KillSwitchHandler.Release();
            return Task.CompletedTask;
        });
        await RunExitStep(() => ProfileExManager.Instance.SaveTo());
        await RunExitStep(() => StatisticsManager.Instance.SaveTo());
        await RunExitStep(() =>
        {
            StatisticsManager.Instance.Close();
            return Task.CompletedTask;
        });
        Logging.SaveLog("AppExitAsync End");

        if (needShutdown)
        {
            Shutdown(false);
        }
    }

    private static async Task RunExitStep(Func<Task> step)
    {
        try
        {
            await step();
        }
        catch (Exception ex)
        {
            Logging.SaveLog("AppExitAsync", ex);
        }
    }

    public void Shutdown(bool byUser)
    {
        AppEvents.ShutdownRequested.Publish(byUser);
    }

    /// <summary>
    /// Restarts elevated. The app keeps running unchanged when the user declines the Windows prompt.
    /// </summary>
    public async Task<bool> RebootAsAdmin(bool enableTun = false)
    {
        // The call returns only after the prompt is answered.
        if (!await Task.Run(() => ProcUtils.RebootAsAdmin(true, enableTun)))
        {
            NoticeManager.Instance.SendMessageAndEnqueue(ResUI.GbElevationDeclined);
            return false;
        }
        await AppExitAsync(true);
        return true;
    }

    #endregion App

    #region Config

    public int GetLocalPort(EInboundProtocol protocol)
    {
        var localPort = CurrentConfig.Inbound.FirstOrDefault(t => t.Protocol == nameof(EInboundProtocol.socks))?.LocalPort ?? 10808;
        return localPort + (int)protocol;
    }

    #endregion Config

    #region Core Type

    public List<string> GetShadowsocksSecurities(ProfileItem profileItem)
    {
        var coreType = GetCoreType(profileItem, EConfigType.Shadowsocks);
        switch (coreType)
        {
            case ECoreType.v2fly:
                return Global.SsSecurities;

            case ECoreType.Xray:
                return Global.SsSecuritiesInXray;

            case ECoreType.sing_box:
                return Global.SsSecuritiesInSingbox;
        }
        return Global.SsSecuritiesInSingbox;
    }

    public ECoreType GetCoreType(ProfileItem? profileItem, EConfigType eConfigType)
    {
        if (profileItem?.CoreType != null)
        {
            return (ECoreType)profileItem.CoreType;
        }

        var item = CurrentConfig.CoreTypeItem?.FirstOrDefault(it => it.ConfigType == eConfigType);
        return item?.CoreType ?? ECoreType.Xray;
    }

    #endregion Core Type
}
