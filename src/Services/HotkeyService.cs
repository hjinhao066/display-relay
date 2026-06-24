using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace DisplayRelay.Services;

/// <summary>
/// Registers two system-wide hotkeys (Ctrl+Alt+1 / Ctrl+Alt+2) on a hidden message window.
/// Fires <see cref="SwitchToWindows"/> / <see cref="SwitchToMac"/> regardless of focus.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_1 = 0x31;
    private const uint VK_2 = 0x32;

    private const int IdWindows = 0xA101;
    private const int IdMac = 0xA102;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly HwndSource _source;
    private readonly IntPtr _hwnd;

    public event Action? SwitchToWindows;
    public event Action? SwitchToMac;

    public HotkeyService()
    {
        var parameters = new HwndSourceParameters("DisplayRelayHotkeys")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ParentWindow = new IntPtr(-3), // HWND_MESSAGE: message-only window
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
        _hwnd = _source.Handle;

        RegisterHotKey(_hwnd, IdWindows, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_1);
        RegisterHotKey(_hwnd, IdMac, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_2);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == IdWindows) { SwitchToWindows?.Invoke(); handled = true; }
            else if (id == IdMac) { SwitchToMac?.Invoke(); handled = true; }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterHotKey(_hwnd, IdWindows);
        UnregisterHotKey(_hwnd, IdMac);
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}
