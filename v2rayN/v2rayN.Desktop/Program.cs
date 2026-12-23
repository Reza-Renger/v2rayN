using v2rayN.Desktop.Common;
using v2rayN.Desktop.Manager;

namespace v2rayN.Desktop;

internal class Program
{
    public static EventWaitHandle ProgramStarted;
    private static Mutex? _instanceMutex;

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == Global.ProxyGuard)
        {
            // A helper copy without a window that only watches over the system proxy.
            SysProxyHandler.RunGuard(args.Length > 1 && int.TryParse(args[1], out var ownerPid) ? ownerPid : 0);
            return;
        }

        try
        {
            if (OnStartup(args) == false)
            {
                Environment.Exit(0);
                return;
            }

            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            // Last line of defense: an unhandled exception raised before the dispatcher
            // unhandled-exception handler is active aborts the process without any trace
            // in the app log (observed on macOS when relaunching right after wake).
            try
            {
                Logging.SaveLog("Unhandled exception during startup or shutdown", ex);
            }
            catch
            {
                // Ignore logging failures
            }
        }
    }

    private static bool OnStartup(string[]? Args)
    {
        if (Utils.IsWindows())
        {
            var exePathKey = Utils.GetMd5(Utils.GetExePath());
            var rebootas = (Args ?? []).Any(t => t == Global.RebootAs);
            ProgramStarted = new EventWaitHandle(false, EventResetMode.AutoReset, exePathKey, out var bCreatedNew);
            if (!rebootas && !bCreatedNew)
            {
                ProgramStarted.Set();
                return false;
            }
            if (rebootas)
            {
                // The previous copy still saves its settings and releases the proxy, ports and adapter.
                var index = Array.IndexOf(Args!, Global.RebootAs);
                if (index + 1 < Args!.Length && int.TryParse(Args[index + 1], out var previousPid))
                {
                    ProcUtils.WaitForExit(previousPid, 20000);
                }
            }
        }
        else
        {
            // Keep the named mutex alive for the process lifetime. Discarding the handle lets
            // the runtime finalize it, so the next launch sees no running instance.
            _instanceMutex = new Mutex(true, Global.AppName, out var bOnlyOneInstance);
            if (!bOnlyOneInstance)
            {
                return false;
            }
        }

        if (!AppManager.Instance.InitApp())
        {
            return false;
        }

        if (Utils.IsWindows())
        {
            var config = ConfigTextHandler.Config;
            if ((Args ?? []).Contains(Global.RebootTun) && Utils.IsAdministrator())
            {
                config.TunModeItem.EnableTun = true;
                config.SystemProxyItem.SysProxyType = ESysProxyType.ForcedClear;
            }
            SysProxyHandler.Recover(config);
            AppDomain.CurrentDomain.ProcessExit += (_, _) => SysProxyHandler.Close();
        }

        AppManager.Instance.WindowDialog = new WindowDialog();
        return true;
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
           .UsePlatformDetect()
           //.WithInterFont()
           .WithFontByDefault()
#if DEBUG
           .WithDeveloperTools()
#endif
           .LogToTrace()
           .UseReactiveUI(_ => { });

        if (OperatingSystem.IsMacOS())
        {
            var showInDock = Design.IsDesignMode || ConfigTextHandler.Config.UiItem.MacOSShowInDock;
            builder = builder.With(new MacOSPlatformOptions { ShowInDock = showInDock });
        }

        return builder;
    }
}
