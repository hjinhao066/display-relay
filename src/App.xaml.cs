using System.Windows;
using System.Windows.Threading;
using DisplayRelay.Services;

namespace DisplayRelay;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstance;
    private AppConfig _config = null!;
    private Switcher _switcher = null!;
    private MainWindow _window = null!;
    private TrayIcon _tray = null!;
    private HotkeyService _hotkeys = null!;
    private DispatcherTimer _poll = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(true, "DisplayRelay.SingleInstance.v1", out bool isNew);
        if (!isNew)
        {
            Shutdown();
            return;
        }

        _config = AppConfig.Load();
        _switcher = new Switcher(_config);

        _window = new MainWindow(_switcher) { StartupEnabled = StartupService.IsEnabled() };
        _tray = new TrayIcon(_config.WindowsLabel, _config.MacLabel, StartupService.IsEnabled());
        _hotkeys = new HotkeyService();

        WireUp();

        _poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _poll.Tick += (_, _) => _switcher.Refresh();
        _poll.Start();

        _switcher.Refresh();

        // Auto-start launches stay silent in the tray; a manual launch shows the panel once
        // so the user sees it is running.
        bool autoStarted = e.Args.Any(a => string.Equals(a, "--startup", StringComparison.OrdinalIgnoreCase));
        if (!autoStarted)
            Dispatcher.BeginInvoke(() => _window.ShowPanel(), DispatcherPriority.ApplicationIdle);
    }

    private void WireUp()
    {
        // Hotkeys -> immediate switch.
        _hotkeys.SwitchToWindows += () => _switcher.SwitchToWindows();
        _hotkeys.SwitchToMac += () => _switcher.SwitchToMac();

        // Tray.
        _tray.PanelRequested += () => Dispatcher.Invoke(() => _window.TogglePanel());
        _tray.SwitchWindowsRequested += () => _switcher.SwitchToWindows();
        _tray.SwitchMacRequested += () => _switcher.SwitchToMac();
        _tray.StartupToggled += enabled =>
        {
            StartupService.SetEnabled(enabled);
            Dispatcher.Invoke(() => _window.StartupEnabled = enabled);
        };
        _tray.ExitRequested += () => Dispatcher.Invoke(Shutdown);

        // Panel gear menu.
        _window.StartupToggleRequested += enabled =>
        {
            StartupService.SetEnabled(enabled);
            _window.StartupEnabled = enabled;
            _tray.SetStartupChecked(enabled);
        };
        _window.RedetectRequested += () => _switcher.Refresh();
        _window.AboutRequested += () => System.Windows.MessageBox.Show(
            "Display Relay 1.0\n\n一键切换外接显示器的输入信号（DDC/CI）。\n" +
            "Ctrl+Alt+1 切到 Windows，Ctrl+Alt+2 切到 Mac。\n\n" +
            "提示：Mac 还在占用显示器时无法抢回，先拔掉 Mac 线或让它休眠，再切回。",
            "关于 Display Relay", MessageBoxButton.OK, MessageBoxImage.Information);
        _window.ExitRequested += Shutdown;

        // Status + results (events may arrive on a background thread).
        _switcher.StatusChanged += (machine, text) => Dispatcher.Invoke(() =>
        {
            _window.ApplyState(machine, text);
            _tray.Update(machine, $"Display Relay — 当前：{text}");
        });

        _switcher.SwitchCompleted += (result, target) => Dispatcher.Invoke(() =>
        {
            if (_window.IsVisible)
            {
                _window.ShowResult(result, target);
            }
            else if (result is SwitchResult.Blocked)
            {
                string other = target == _config.Windows ? _config.MacLabel : _config.WindowsLabel;
                _tray.ShowBalloon("切不过去", $"{other} 还在占用显示器，先拔掉它的线或让它休眠再切。");
            }
            else if (result is SwitchResult.NoExternalMonitor)
            {
                _tray.ShowBalloon("没找到外接屏", "外接显示器未连接，或不支持 DDC/CI。");
            }
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _poll?.Stop();
        _hotkeys?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
