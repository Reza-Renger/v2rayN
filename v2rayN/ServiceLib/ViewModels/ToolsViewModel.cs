namespace ServiceLib.ViewModels;

public partial class ToolsViewModel : MyReactiveObject
{
    private const int MaxResults = 100;
    private readonly MainWindowViewModel _main;
    private CancellationTokenSource? _scanCts;

    public ObservableCollection<CdnScanResult> ScanResults { get; } = [];

    [Reactive] public partial string ScanRanges { get; set; }
    [Reactive] public partial string ScanHost { get; set; }
    [Reactive] public partial decimal? ScanCount { get; set; }
    [Reactive] public partial decimal? ScanConcurrency { get; set; }
    [Reactive] public partial string ScanStatus { get; set; }
    [Reactive] public partial bool IsScanning { get; set; }
    [Reactive] public partial CdnScanResult? SelectedResult { get; set; }

    [Reactive] public partial bool FailoverEnabled { get; set; }
    [Reactive] public partial decimal? FailoverInterval { get; set; }
    [Reactive] public partial decimal? FailoverThreshold { get; set; }

    [Reactive] public partial string SpeedStatus { get; set; }
    [Reactive] public partial bool IsSpeedTesting { get; set; }

    public ToolsViewModel(MainWindowViewModel main)
    {
        _config = ConfigTextHandler.Config;
        _main = main;

        ScanRanges = CdnScanService.CloudflareRanges;
        ScanHost = "speed.cloudflare.com";
        ScanCount = 200;
        ScanConcurrency = 32;
        ScanStatus = string.Empty;
        SpeedStatus = string.Empty;

        var failover = _config.FailoverItem ?? new();
        FailoverEnabled = failover.Enabled;
        FailoverInterval = failover.IntervalSeconds;
        FailoverThreshold = failover.FailureThreshold;
    }

    public async Task ToggleScanAsync()
    {
        if (_scanCts != null)
        {
            _scanCts.Cancel();
            return;
        }
        var host = ScanHost?.Trim() ?? string.Empty;
        if (!CdnScanService.IsValidHost(host))
        {
            ScanStatus = ResUI.GbScanInvalidHost;
            return;
        }
        // With TUN on, the probes would leave through the proxy and say nothing about this network.
        if (_config is { TunModeItem.EnableTun: true } && CoreManager.Instance.IsRunning)
        {
            ScanStatus = ResUI.GbScanTunOn;
            return;
        }

        var options = new CdnScanOptions
        {
            Ranges = ScanRanges ?? string.Empty,
            Host = host,
            SampleCount = (int)(ScanCount ?? 200),
            Concurrency = (int)(ScanConcurrency ?? 32),
        };

        using var cts = new CancellationTokenSource();
        _scanCts = cts;
        IsScanning = true;
        ScanResults.Clear();
        try
        {
            await Task.Run(() => CdnScanService.ScanAsync(options, OnScanFound, OnScanProgress, cts.Token), cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Stopped by the user
        }
        catch (Exception ex)
        {
            Logging.SaveLog("ToolsViewModel", ex);
            NoticeManager.Instance.Enqueue(ex.Message);
        }
        finally
        {
            _scanCts = null;
            IsScanning = false;
        }
    }

    /// <summary>
    /// Adds a copy of the active server that connects to the selected address. The original is kept.
    /// </summary>
    public async Task ApplySelectedIpAsync()
    {
        if (SelectedResult is not { } result)
        {
            return;
        }

        var current = await ConfigTextHandler.GetDefaultServer();
        if (current is null
            || current.IsComplex()
            || current.StreamSecurity != Global.StreamSecurity
            || current.GetNetwork() == Global.DefaultNetwork
            || JsonUtils.DeepCopy(current) is not { } copy)
        {
            NoticeManager.Instance.Enqueue(ResUI.GbScanApplyUnsupported);
            return;
        }

        // The edge routes by name, so the names must survive replacing the address.
        var transport = copy.GetTransportExtra();
        if (copy.Sni.IsNullOrEmpty())
        {
            copy.Sni = transport.Host.IsNotEmpty() ? transport.Host : copy.Address;
        }
        if (transport.Host.IsNullOrEmpty())
        {
            copy.SetTransportExtra(transport with { Host = copy.Sni });
        }
        copy.IndexId = string.Empty;
        copy.IsSub = false;
        copy.Address = result.Ip;
        copy.Remarks = $"{current.Remarks} [{result.Colo} {result.Ip}]";

        if (await ConfigDbHandler.AddServerCommon(copy, true) == 0)
        {
            await _main.ProfilesViewModel.RefreshServers();
            NoticeManager.Instance.Enqueue(ResUI.GbScanApplied);
        }
        else
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
        }
    }

    public async Task SaveFailoverAsync()
    {
        if (_config is null)
        {
            return;
        }
        _config.FailoverItem ??= new();
        _config.FailoverItem.Enabled = FailoverEnabled;
        _config.FailoverItem.IntervalSeconds = Math.Clamp((int)(FailoverInterval ?? 30), 10, 600);
        _config.FailoverItem.FailureThreshold = Math.Clamp((int)(FailoverThreshold ?? 3), 1, 10);
        await ConfigTextHandler.SaveConfig();
        NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);
    }

    public async Task TestActiveSpeedAsync()
    {
        if (IsSpeedTesting)
        {
            return;
        }
        if (!CoreManager.Instance.IsRunning)
        {
            SpeedStatus = ResUI.GbDisconnected;
            return;
        }

        IsSpeedTesting = true;
        try
        {
            SpeedStatus = ResUI.Speedtesting;
            var down = await Task.Run(() => ActiveSpeedTestService.DownloadAsync(CancellationToken.None));
            SpeedStatus = $"↓ {FormatMbps(down)}   ↑ …";
            var up = await Task.Run(() => ActiveSpeedTestService.UploadAsync(CancellationToken.None));
            SpeedStatus = $"↓ {FormatMbps(down)}   ↑ {FormatMbps(up)}";
        }
        finally
        {
            IsSpeedTesting = false;
        }
    }

    public async Task TestAllDelayAsync()
    {
        await _main.ProfilesViewModel.ServerSpeedtest(ESpeedActionType.FastRealping);
    }

    public int ServerCount => _main.ProfilesViewModel.ProfileItems.Count;

    /// <summary>The page asks first, because this can use a lot of data.</summary>
    public async Task TestAllSpeedAsync()
    {
        await _main.ProfilesViewModel.ServerSpeedtest(ESpeedActionType.Mixedtest, isConfirmed: true);
    }

    public void StopBulkTest()
    {
        _main.ProfilesViewModel.ServerSpeedtestStop();
    }

    private static string FormatMbps(double? value)
    {
        return value is { } mbps ? $"{mbps:f1} Mbps" : "-";
    }

    private void OnScanFound(CdnScanResult result)
    {
        RxSchedulers.MainThreadScheduler.Schedule(() =>
        {
            var index = 0;
            while (index < ScanResults.Count && ScanResults[index].TotalMs <= result.TotalMs)
            {
                index++;
            }
            ScanResults.Insert(index, result);
            if (ScanResults.Count > MaxResults)
            {
                ScanResults.RemoveAt(ScanResults.Count - 1);
            }
        });
    }

    private void OnScanProgress(int done, int total)
    {
        RxSchedulers.MainThreadScheduler.Schedule(() => ScanStatus = string.Format(ResUI.GbScanProgress, done, total));
    }
}
