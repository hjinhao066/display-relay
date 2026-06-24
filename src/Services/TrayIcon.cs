using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace DisplayRelay.Services;

public enum ActiveMachine { Windows, Mac, Other, Disconnected }

/// <summary>System-tray presence: a live-drawn icon reflecting the current input, plus a context menu.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _startupItem;
    private Icon? _current;

    public event Action? PanelRequested;
    public event Action? SwitchWindowsRequested;
    public event Action? SwitchMacRequested;
    public event Action<bool>? StartupToggled;
    public event Action? ExitRequested;

    public TrayIcon(string windowsLabel, string macLabel, bool startupEnabled)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };

        var show = new ToolStripMenuItem("打开面板") { Font = new Font(menu.Font, System.Drawing.FontStyle.Bold) };
        show.Click += (_, _) => PanelRequested?.Invoke();

        var toWin = new ToolStripMenuItem($"切到 {windowsLabel}  (Ctrl+Alt+1)");
        toWin.Click += (_, _) => SwitchWindowsRequested?.Invoke();

        var toMac = new ToolStripMenuItem($"切到 {macLabel}  (Ctrl+Alt+2)");
        toMac.Click += (_, _) => SwitchMacRequested?.Invoke();

        _startupItem = new ToolStripMenuItem("开机自启") { Checked = startupEnabled, CheckOnClick = true };
        _startupItem.CheckedChanged += (_, _) => StartupToggled?.Invoke(_startupItem.Checked);

        var exit = new ToolStripMenuItem("退出");
        exit.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(show);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(toWin);
        menu.Items.Add(toMac);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_startupItem);
        menu.Items.Add(exit);

        _icon = new NotifyIcon
        {
            Visible = true,
            Text = "Display Relay",
            ContextMenuStrip = menu,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) PanelRequested?.Invoke();
        };

        Update(ActiveMachine.Disconnected, "Display Relay");
    }

    public void SetStartupChecked(bool value) => _startupItem.Checked = value;

    public void ShowBalloon(string title, string text)
    {
        _icon.BalloonTipTitle = title;
        _icon.BalloonTipText = text;
        _icon.ShowBalloonTip(3000);
    }

    /// <summary>Redraws the tray glyph to match the active machine and updates the tooltip.</summary>
    public void Update(ActiveMachine machine, string tooltip)
    {
        _icon.Text = tooltip.Length > 127 ? tooltip[..127] : tooltip;

        (Color a, Color b, string glyph) = machine switch
        {
            ActiveMachine.Windows => (Color.FromArgb(0x4C, 0x8D, 0xFF), Color.FromArgb(0x2E, 0x6B, 0xE0), "W"),
            ActiveMachine.Mac => (Color.FromArgb(0xD7, 0xDA, 0xE2), Color.FromArgb(0xA9, 0xAE, 0xBC), "M"),
            ActiveMachine.Other => (Color.FromArgb(0xF5, 0xA6, 0x23), Color.FromArgb(0xCE, 0x86, 0x12), "?"),
            _ => (Color.FromArgb(0x6B, 0x70, 0x80), Color.FromArgb(0x44, 0x48, 0x52), "–"),
        };

        var newIcon = BuildIcon(a, b, glyph);
        _icon.Icon = newIcon;
        _current?.Dispose();
        _current = newIcon;
    }

    private static Icon BuildIcon(Color top, Color bottom, string glyph)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            g.Clear(Color.Transparent);

            var rect = new Rectangle(2, 2, size - 4, size - 4);
            using var path = RoundedRect(rect, 8);
            using var fill = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical);
            g.FillPath(fill, path);

            using var pen = new Pen(Color.FromArgb(60, 255, 255, 255), 1f);
            g.DrawPath(pen, path);

            using var font = new Font("Segoe UI", 15f, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var text = new SolidBrush(Color.FromArgb(235, 12, 14, 20));
            g.DrawString(glyph, font, text, rect, sf);
        }

        IntPtr hIcon = bmp.GetHicon();
        using var tmp = Icon.FromHandle(hIcon);
        return (Icon)tmp.Clone();
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _current?.Dispose();
    }
}
