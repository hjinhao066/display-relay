using System.Threading.Tasks;

namespace DisplayRelay.Services;

/// <summary>
/// Coordinates input switching and current-state reporting. Used by the tray, the hotkeys and the
/// panel so they all share one source of truth. Switch operations run off the UI thread; events may
/// fire on a background thread, so subscribers must marshal to their dispatcher.
/// </summary>
public sealed class Switcher
{
    public AppConfig Config { get; }

    /// <summary>(machine, human-readable status text)</summary>
    public event Action<ActiveMachine, string>? StatusChanged;
    /// <summary>(result, target) raised after a switch attempt completes.</summary>
    public event Action<SwitchResult, InputSource>? SwitchCompleted;

    private int _busy;

    public Switcher(AppConfig config) => Config = config;

    public ActiveMachine Classify(InputSource s, bool readable)
    {
        if (!readable) return ActiveMachine.Disconnected;
        if (s == Config.Windows) return ActiveMachine.Windows;
        if (s == Config.Mac) return ActiveMachine.Mac;
        return ActiveMachine.Other;
    }

    public void Refresh()
    {
        bool ok = Ddc.TryReadCurrent(out var cur);
        var machine = Classify(cur, ok);
        string text = !ok
            ? "未检测到外接屏"
            : machine switch
            {
                ActiveMachine.Windows => Config.WindowsLabel,
                ActiveMachine.Mac => Config.MacLabel,
                _ => $"其他输入 ({AppConfig.PortName(cur)})",
            };
        StatusChanged?.Invoke(machine, text);
    }

    public void SwitchToWindows() => SwitchTo(Config.Windows);
    public void SwitchToMac() => SwitchTo(Config.Mac);

    /// <summary>If the monitor is on Windows, switch to Mac; otherwise switch to Windows.</summary>
    public void Toggle()
    {
        bool ok = Ddc.TryReadCurrent(out var cur);
        var target = (ok && cur == Config.Windows) ? Config.Mac : Config.Windows;
        SwitchTo(target);
    }

    public void SwitchTo(InputSource target)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
            return; // a switch is already running

        Task.Run(() =>
        {
            try
            {
                var result = Ddc.SwitchTo(target);
                SwitchCompleted?.Invoke(result, target);
                Refresh();
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        });
    }
}
