using System.Runtime.InteropServices;
using System.Threading;

namespace DisplayRelay.Services;

/// <summary>Standard VCP 0x60 input-source codes (MCCS spec).</summary>
public enum InputSource : uint
{
    Unknown = 0,
    DisplayPort1 = 0x0F,
    DisplayPort2 = 0x10,
    Hdmi1 = 0x11,
    Hdmi2 = 0x12,
}

public enum SwitchResult
{
    /// <summary>Monitor confirmed it moved to the requested input.</summary>
    Success,
    /// <summary>Command accepted but the target input has no signal (e.g. the other machine is off / unplugged). The monitor left the current input anyway.</summary>
    NoSignalOnTarget,
    /// <summary>The monitor refused to leave the input it is currently locked on. Happens when the other machine is still actively driving its input. Solution: drop that machine's signal first (unplug / sleep).</summary>
    Blocked,
    /// <summary>No DDC/CI-capable external monitor was found.</summary>
    NoExternalMonitor,
}

/// <summary>
/// Talks to the external monitor over DDC/CI (dxva2.dll) to read and switch the active input source.
///
/// Physical-monitor handles are re-acquired on every call because they are invalidated whenever the
/// monitor changes input or loses signal. The internal laptop panel (BOE) does not answer DDC, so the
/// external monitor is simply "the one whose VCP 0x60 read succeeds".
/// </summary>
public static class Ddc
{
    private const byte VcpInputSource = 0x60;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szPhysicalMonitorDescription;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr lprc, IntPtr data);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

    [DllImport("dxva2.dll")]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);

    [DllImport("dxva2.dll")]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count, [Out] PHYSICAL_MONITOR[] arr);

    [DllImport("dxva2.dll")]
    private static extern bool DestroyPhysicalMonitors(uint count, [In] PHYSICAL_MONITOR[] arr);

    [DllImport("dxva2.dll")]
    private static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, out uint type, out uint current, out uint max);

    [DllImport("dxva2.dll")]
    private static extern bool SetVCPFeature(IntPtr h, byte code, uint value);

    private static readonly object Gate = new();

    /// <summary>Runs <paramref name="fn"/> against the DDC-capable external monitor handle, then cleans up all handles.</summary>
    private static T UseExternal<T>(Func<IntPtr, T> fn, T fallback)
    {
        lock (Gate)
        {
            var arrays = new List<PHYSICAL_MONITOR[]>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (hMon, _, _, _) =>
            {
                if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out uint n) && n > 0)
                {
                    var arr = new PHYSICAL_MONITOR[n];
                    if (GetPhysicalMonitorsFromHMONITOR(hMon, n, arr))
                        arrays.Add(arr);
                }
                return true;
            }, IntPtr.Zero);

            try
            {
                foreach (var arr in arrays)
                    foreach (var pm in arr)
                        if (GetVCPFeatureAndVCPFeatureReply(pm.hPhysicalMonitor, VcpInputSource, out _, out _, out _))
                            return fn(pm.hPhysicalMonitor);
                return fallback;
            }
            finally
            {
                foreach (var arr in arrays)
                    DestroyPhysicalMonitors((uint)arr.Length, arr);
            }
        }
    }

    /// <summary>Reads the input the external monitor is currently showing.</summary>
    public static bool TryReadCurrent(out InputSource current)
    {
        uint value = UseExternal(h =>
            GetVCPFeatureAndVCPFeatureReply(h, VcpInputSource, out _, out uint cur, out _) ? cur : 0u, 0u);
        current = (InputSource)value;
        return value != 0;
    }

    /// <summary>True if a DDC/CI-capable external monitor is present.</summary>
    public static bool HasExternalMonitor()
        => UseExternal(_ => true, false);

    private static bool SetRaw(InputSource target)
        => UseExternal(h => SetVCPFeature(h, VcpInputSource, (uint)target), false);

    /// <summary>
    /// Switches the external monitor to <paramref name="target"/> and verifies the result.
    /// Retries a few times because the monitor may take a moment to relock; distinguishes a genuine
    /// "blocked" (other machine holding the screen) from "switched but target has no signal".
    /// </summary>
    public static SwitchResult SwitchTo(InputSource target)
    {
        if (!HasExternalMonitor())
            return SwitchResult.NoExternalMonitor;

        if (TryReadCurrent(out var now) && now == target)
            return SwitchResult.Success;

        bool everReadable = false;

        for (int attempt = 0; attempt < 6; attempt++)
        {
            SetRaw(target);
            Thread.Sleep(350);

            if (TryReadCurrent(out var cur))
            {
                everReadable = true;
                if (cur == target)
                    return SwitchResult.Success;
                // cur is some other input and it is readable -> monitor is still locked elsewhere.
            }
            else
            {
                // Read failed: the monitor left for an input with no signal. If that is our target,
                // the switch effectively happened (the other box just isn't outputting anything).
                if (attempt >= 2)
                    return SwitchResult.NoSignalOnTarget;
            }
        }

        return everReadable ? SwitchResult.Blocked : SwitchResult.NoSignalOnTarget;
    }
}
