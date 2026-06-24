using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace DisplayRelay.Services;

/// <summary>
/// Registers one system-wide toggle hotkey (Ctrl+Alt+.) on a hidden message window.
/// Fires <see cref="Toggle"/> regardless of focus. Note: the Fn key is handled in keyboard
/// firmware and never reaches RegisterHotKey, so Fn-based combos are not possible.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_OEM_PERIOD = 0xBE; // the '.' key

    private const int IdToggle = 0xA110;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly HwndSource _source;
    private readonly IntPtr _hwnd;

    /// <summary>Toggle between the two machines (Windows &lt;-&gt; Mac).</summary>
    public event Action? Toggle;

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

        RegisterHotKey(_hwnd, IdToggle, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_OEM_PERIOD);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == IdToggle)
        {
            Toggle?.Invoke();
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterHotKey(_hwnd, IdToggle);
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}
