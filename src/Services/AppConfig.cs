using System.IO;
using System.Text.Json;

namespace DisplayRelay.Services;

/// <summary>
/// User-editable mapping of the two machines to monitor input ports, plus labels.
/// Stored next to the exe as config.json so inputs can be remapped without rebuilding.
/// Defaults match the probed setup: Windows = HDMI-1 (0x11), Mac = DP-2 (0x10).
/// </summary>
public sealed class AppConfig
{
    public uint WindowsInput { get; set; } = (uint)InputSource.Hdmi1;
    public uint MacInput { get; set; } = (uint)InputSource.DisplayPort2;
    public string WindowsLabel { get; set; } = "Windows";
    public string MacLabel { get; set; } = "Mac";

    public InputSource Windows => (InputSource)WindowsInput;
    public InputSource Mac => (InputSource)MacInput;

    public static string PortName(InputSource s) => s switch
    {
        InputSource.DisplayPort1 => "DP-1",
        InputSource.DisplayPort2 => "DP-2",
        InputSource.Hdmi1 => "HDMI-1",
        InputSource.Hdmi2 => "HDMI-2",
        _ => "—",
    };

    private static string ConfigPath =>
        Path.Combine(AppContext.BaseDirectory, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<AppConfig>(json);
                if (cfg is not null) return cfg;
            }
        }
        catch { /* fall through to defaults */ }
        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigPath, json);
        }
        catch { /* non-fatal */ }
    }
}
