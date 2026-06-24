using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DisplayRelay.Interop;
using DisplayRelay.Services;
using Point = System.Windows.Point;
using Button = System.Windows.Controls.Button;

namespace DisplayRelay;

public partial class MainWindow : Window
{
    private readonly Switcher _switcher;
    private readonly ScaleTransform _rootScale = new(1, 1);
    private bool _menuOpen;

    public bool StartupEnabled { get; set; }
    public event Action? RedetectRequested;
    public event Action? AboutRequested;
    public event Action<bool>? StartupToggleRequested;
    public event Action? ExitRequested;

    public MainWindow(Switcher switcher)
    {
        InitializeComponent();
        _switcher = switcher;

        // Apply configured labels / ports.
        WinLabel.Text = switcher.Config.WindowsLabel;
        MacLabel.Text = switcher.Config.MacLabel;
        WinPort.Text = AppConfig.PortName(switcher.Config.Windows);
        MacPort.Text = AppConfig.PortName(switcher.Config.Mac);

        Root.RenderTransformOrigin = new Point(0.92, 1.0);
        Root.RenderTransform = _rootScale;

        Deactivated += (_, _) => { if (!_menuOpen) HidePanel(); };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Glass.Apply(this);
    }

    // ---- Public API used by App ----

    public void ApplyState(ActiveMachine machine, string statusText)
    {
        StatusText.Text = statusText;
        StatusGlyph.Text = machine switch
        {
            ActiveMachine.Windows => "💻",
            ActiveMachine.Mac => "🍎",
            ActiveMachine.Other => "🖥",
            _ => "⚠",
        };
        WinGlow.Opacity = machine == ActiveMachine.Windows ? 1 : 0;
        MacGlow.Opacity = machine == ActiveMachine.Mac ? 1 : 0;
    }

    public void ShowPanel()
    {
        Visibility = Visibility.Visible;
        Show();
        UpdateLayout();
        Displays.PositionFlyout(this);
        Activate();

        BeginAnimation(OpacityProperty, null);
        Opacity = 0;
        _rootScale.ScaleX = _rootScale.ScaleY = 0.96;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
        var grow = new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease };
        _rootScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        _rootScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
    }

    public void HidePanel()
    {
        var fade = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(120));
        fade.Completed += (_, _) => { Hide(); Visibility = Visibility.Collapsed; };
        BeginAnimation(OpacityProperty, fade);
    }

    public void TogglePanel()
    {
        if (IsVisible) HidePanel();
        else ShowPanel();
    }

    /// <summary>Shows an in-panel toast describing a switch result.</summary>
    public void ShowResult(SwitchResult result, InputSource target)
    {
        string toMac = target == _switcher.Config.Mac ? _switcher.Config.MacLabel : _switcher.Config.WindowsLabel;
        switch (result)
        {
            case SwitchResult.Success:
                return; // the glow + status update is feedback enough
            case SwitchResult.NoSignalOnTarget:
                ShowToast($"已切到 {toMac}", "对方那一路暂时没有信号，确认线已连好、机器已开机。");
                break;
            case SwitchResult.Blocked:
                ShowToast("切不过去", $"{otherSide(target)} 还在占用显示器。请先拔掉它的线（或让它休眠），再切回来。");
                break;
            case SwitchResult.NoExternalMonitor:
                ShowToast("没找到外接屏", "外接显示器未连接，或不支持 DDC/CI 控制。");
                break;
        }

        string otherSide(InputSource t) =>
            t == _switcher.Config.Windows ? _switcher.Config.MacLabel : _switcher.Config.WindowsLabel;
    }

    private void ShowToast(string title, string body)
    {
        ToastTitle.Text = title;
        ToastBody.Text = body;
        Toast.Visibility = Visibility.Visible;

        var anim = new DoubleAnimationUsingKeyFrames();
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.3))));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.6))));
        anim.Completed += (_, _) => Toast.Visibility = Visibility.Collapsed;
        Toast.BeginAnimation(OpacityProperty, anim);
    }

    // ---- Events ----

    private void BtnWindows_Click(object sender, RoutedEventArgs e) => _switcher.SwitchToWindows();
    private void BtnMac_Click(object sender, RoutedEventArgs e) => _switcher.SwitchToMac();

    private void BtnGear_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b) return;

        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.Top, PlacementTarget = b };

        var startup = new MenuItem { Header = "开机自启", IsCheckable = true, IsChecked = StartupEnabled };
        startup.Click += (_, _) => StartupToggleRequested?.Invoke(startup.IsChecked);

        var redetect = new MenuItem { Header = "重新检测" };
        redetect.Click += (_, _) => RedetectRequested?.Invoke();

        var about = new MenuItem { Header = "关于 Display Relay" };
        about.Click += (_, _) => AboutRequested?.Invoke();

        var quit = new MenuItem { Header = "退出" };
        quit.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(startup);
        menu.Items.Add(redetect);
        menu.Items.Add(new Separator());
        menu.Items.Add(about);
        menu.Items.Add(quit);

        _menuOpen = true;
        menu.Closed += (_, _) => _menuOpen = false;
        menu.IsOpen = true;
    }
}
