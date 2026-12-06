using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace TaskbarSnow
{
    internal enum EffectMode
    {
        Snow = 0,       // Falling snow & tiny snowdrifts
        Lights = 1,     // Festive Christmas lights garland on the taskbar
        Both = 2        // Snow + Christmas lights together
    }

    internal enum LightsPalette
    {
        Classic = 0,    // Warm classic multi-color (red, gold, green, blue, pink)
        WarmWhite = 1,  // Cozy warm incandescent golden fairy lights
        Icy = 2,        // Arctic ice-blue, cyan, frost-white, soft violet
        Neon = 3        // Vivid electric cyan, magenta, lime, amber
    }

    internal enum LightsAnimation
    {
        Twinkle = 0,    // Breathing glow + periodic bright star-flashes
        Wave = 1,       // Smooth glowing wave sweeping across the taskbar
        Alternate = 2,  // Classic alternating even/odd warm holiday fade
        Steady = 3      // Warm steady ambient glow with rare gentle sparkles
    }

    internal enum SnowStyle
    {
        Soft = 0,       // Smooth anti-aliased fluffy flakes
        Pixel = 1,      // Crisp retro square pixel snow & stepped drifts
        Crystal = 2,    // Tiny sparkling star/cross crystals
        Powder = 3      // Fine dense drifting snow dust
    }

    internal enum SnowPlacement
    {
        InTaskbar = 0,  // Snow falls INSIDE the taskbar and piles on its bottom edge
        OnTaskbar = 1   // Snow falls ONTO the taskbar from above and piles on its TOP edge
    }

    internal enum SnowIntensity
    {
        Light = 0,
        Normal = 1,
        Heavy = 2,
        Blizzard = 3
    }

    /// <summary>
    /// Lightweight INI-based configuration persistence and Windows Startup registry toggle.
    /// Zero external serialization libraries required.
    /// </summary>
    internal sealed class AppConfig
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "TaskbarSnow";

        public AppLanguage Language = Localization.DetectSystemLanguage();
        public EffectMode Mode = EffectMode.Snow;
        public SnowStyle Style = SnowStyle.Soft;
        public SnowPlacement Placement = SnowPlacement.InTaskbar;
        public SnowIntensity Intensity = SnowIntensity.Normal;
        public int DriftThickness = 45;     // 0..100 % (1% precision)
        public int FallHeightPercent = 0;   // 0 = Auto/Taskbar compact, 1..100 % (1% precision)
        public int FrostLevel = 0;          // 0..100 % frozen-glass frost edge effect (0 = off)
        public LightsPalette LightsPalette = LightsPalette.Classic;
        public LightsAnimation LightsAnimation = LightsAnimation.Twinkle;
        public int LightsDensity = 50;      // 10..100 % bulb density
        public int LightsGlow = 75;         // 10..100 % emitted light intensity & spill radius
        public int LightsSpeed = 45;        // 10..100 % animation & sparkle speed
        public int TargetFps = 30;          // 10..120 FPS (1 FPS precision)
        public bool EcoOnBattery = true;
        public bool MouseBreeze = true;
        public bool PauseOnFullscreen = true;
        public bool MultiMonitor = true;

        private static string GetConfigPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(Path.Combine(appData, AppName), "config.ini");
        }

        public static AppConfig Load()
        {
            AppConfig cfg = new AppConfig();
            try
            {
                string path = GetConfigPath();
                if (!File.Exists(path))
                    return cfg;

                // Guard against corrupted or unexpectedly huge config files
                FileInfo fi = new FileInfo(path);
                if (fi.Length > 65536)
                    return cfg;

                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';')
                        continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                        continue;

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();

                    if (string.Equals(key, "Language", StringComparison.OrdinalIgnoreCase))
                    {
                        cfg.Language = Localization.ParseCode(val, cfg.Language);
                    }
                    else if (string.Equals(key, "Mode", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(val, "Lights", StringComparison.OrdinalIgnoreCase)) cfg.Mode = EffectMode.Lights;
                        else if (string.Equals(val, "Both", StringComparison.OrdinalIgnoreCase)) cfg.Mode = EffectMode.Both;
                        else cfg.Mode = EffectMode.Snow;
                    }
                    else if (string.Equals(key, "Style", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(val, "Pixel", StringComparison.OrdinalIgnoreCase)) cfg.Style = SnowStyle.Pixel;
                        else if (string.Equals(val, "Crystal", StringComparison.OrdinalIgnoreCase)) cfg.Style = SnowStyle.Crystal;
                        else if (string.Equals(val, "Powder", StringComparison.OrdinalIgnoreCase)) cfg.Style = SnowStyle.Powder;
                        else cfg.Style = SnowStyle.Soft;
                    }
                    else if (string.Equals(key, "Placement", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(val, "OnTaskbar", StringComparison.OrdinalIgnoreCase)) cfg.Placement = SnowPlacement.OnTaskbar;
                        else cfg.Placement = SnowPlacement.InTaskbar;
                    }
                    else if (string.Equals(key, "Intensity", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(val, "Light", StringComparison.OrdinalIgnoreCase)) cfg.Intensity = SnowIntensity.Light;
                        else if (string.Equals(val, "Heavy", StringComparison.OrdinalIgnoreCase)) cfg.Intensity = SnowIntensity.Heavy;
                        else if (string.Equals(val, "Blizzard", StringComparison.OrdinalIgnoreCase)) cfg.Intensity = SnowIntensity.Blizzard;
                        else cfg.Intensity = SnowIntensity.Normal;
                    }
                    else if (string.Equals(key, "DriftThickness", StringComparison.OrdinalIgnoreCase))
                    {
                        int thick;
                        if (int.TryParse(val, out thick))
                            cfg.DriftThickness = ClampInt(thick, 0, 100);
                    }
                    else if (string.Equals(key, "FallHeightPercent", StringComparison.OrdinalIgnoreCase))
                    {
                        int fh;
                        if (int.TryParse(val, out fh))
                            cfg.FallHeightPercent = ClampInt(fh, 0, 100);
                    }
                    else if (string.Equals(key, "FrostLevel", StringComparison.OrdinalIgnoreCase))
                    {
                        int fl;
                        if (int.TryParse(val, out fl))
                            cfg.FrostLevel = ClampInt(fl, 0, 100);
                    }
                    else if (string.Equals(key, "LightsPalette", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(val, "WarmWhite", StringComparison.OrdinalIgnoreCase)) cfg.LightsPalette = LightsPalette.WarmWhite;
                        else if (string.Equals(val, "Icy", StringComparison.OrdinalIgnoreCase)) cfg.LightsPalette = LightsPalette.Icy;
                        else if (string.Equals(val, "Neon", StringComparison.OrdinalIgnoreCase)) cfg.LightsPalette = LightsPalette.Neon;
                        else cfg.LightsPalette = LightsPalette.Classic;
                    }
                    else if (string.Equals(key, "LightsAnimation", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(val, "Wave", StringComparison.OrdinalIgnoreCase)) cfg.LightsAnimation = LightsAnimation.Wave;
                        else if (string.Equals(val, "Alternate", StringComparison.OrdinalIgnoreCase)) cfg.LightsAnimation = LightsAnimation.Alternate;
                        else if (string.Equals(val, "Steady", StringComparison.OrdinalIgnoreCase)) cfg.LightsAnimation = LightsAnimation.Steady;
                        else cfg.LightsAnimation = LightsAnimation.Twinkle;
                    }
                    else if (string.Equals(key, "LightsDensity", StringComparison.OrdinalIgnoreCase))
                    {
                        int ld;
                        if (int.TryParse(val, out ld))
                            cfg.LightsDensity = ClampInt(ld, 10, 100);
                    }
                    else if (string.Equals(key, "LightsGlow", StringComparison.OrdinalIgnoreCase))
                    {
                        int lg;
                        if (int.TryParse(val, out lg))
                            cfg.LightsGlow = ClampInt(lg, 10, 100);
                    }
                    else if (string.Equals(key, "LightsSpeed", StringComparison.OrdinalIgnoreCase))
                    {
                        int ls;
                        if (int.TryParse(val, out ls))
                            cfg.LightsSpeed = ClampInt(ls, 10, 100);
                    }
                    else if (string.Equals(key, "DriftSize", StringComparison.OrdinalIgnoreCase))
                    {
                        // Backward compatibility with v1.0.0 config.ini
                        if (string.Equals(val, "Tiny", StringComparison.OrdinalIgnoreCase)) cfg.DriftThickness = 25;
                        else if (string.Equals(val, "Medium", StringComparison.OrdinalIgnoreCase)) cfg.DriftThickness = 75;
                        else cfg.DriftThickness = 45;
                    }
                    else if (string.Equals(key, "TargetFps", StringComparison.OrdinalIgnoreCase))
                    {
                        int fps;
                        if (int.TryParse(val, out fps))
                            cfg.TargetFps = ClampInt(fps, 10, 120);
                    }
                    else if (string.Equals(key, "EcoOnBattery", StringComparison.OrdinalIgnoreCase))
                    {
                        cfg.EcoOnBattery = ParseBool(val, true);
                    }
                    else if (string.Equals(key, "MouseBreeze", StringComparison.OrdinalIgnoreCase))
                    {
                        cfg.MouseBreeze = ParseBool(val, true);
                    }
                    else if (string.Equals(key, "PauseOnFullscreen", StringComparison.OrdinalIgnoreCase))
                    {
                        cfg.PauseOnFullscreen = ParseBool(val, true);
                    }
                    else if (string.Equals(key, "MultiMonitor", StringComparison.OrdinalIgnoreCase))
                    {
                        cfg.MultiMonitor = ParseBool(val, true);
                    }
                }
            }
            catch
            {
                // Ignore malformed config and fall back to defaults
            }
            return cfg;
        }

        public void Save()
        {
            try
            {
                string path = GetConfigPath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string content =
                    "# TaskbarSnow Configuration\r\n" +
                    "Language=" + Localization.ToConfigCode(Language) + "\r\n" +
                    "Mode=" + Mode.ToString() + "\r\n" +
                    "Style=" + Style.ToString() + "\r\n" +
                    "Placement=" + Placement.ToString() + "\r\n" +
                    "Intensity=" + Intensity.ToString() + "\r\n" +
                    "DriftThickness=" + DriftThickness.ToString() + "\r\n" +
                    "FallHeightPercent=" + FallHeightPercent.ToString() + "\r\n" +
                    "FrostLevel=" + FrostLevel.ToString() + "\r\n" +
                    "LightsPalette=" + LightsPalette.ToString() + "\r\n" +
                    "LightsAnimation=" + LightsAnimation.ToString() + "\r\n" +
                    "LightsDensity=" + LightsDensity.ToString() + "\r\n" +
                    "LightsGlow=" + LightsGlow.ToString() + "\r\n" +
                    "LightsSpeed=" + LightsSpeed.ToString() + "\r\n" +
                    "TargetFps=" + TargetFps.ToString() + "\r\n" +
                    "EcoOnBattery=" + (EcoOnBattery ? "1" : "0") + "\r\n" +
                    "MouseBreeze=" + (MouseBreeze ? "1" : "0") + "\r\n" +
                    "PauseOnFullscreen=" + (PauseOnFullscreen ? "1" : "0") + "\r\n" +
                    "MultiMonitor=" + (MultiMonitor ? "1" : "0") + "\r\n";

                File.WriteAllText(path, content);
            }
            catch
            {
                // Non-fatal if user profile folder is read-only
            }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetStartupEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        if (string.IsNullOrEmpty(exePath))
                        {
                            string[] cmdArgs = Environment.GetCommandLineArgs();
                            if (cmdArgs != null && cmdArgs.Length > 0)
                                exePath = Path.GetFullPath(cmdArgs[0]);
                        }
                        if (!string.IsNullOrEmpty(exePath) &&
                            exePath.IndexOf('"') < 0 &&
                            exePath.IndexOf('\r') < 0 &&
                            exePath.IndexOf('\n') < 0 &&
                            File.Exists(exePath))
                            key.SetValue(AppName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        if (key.GetValue(AppName) != null)
                            key.DeleteValue(AppName, false);
                    }
                }
            }
            catch
            {
                // Ignore permission errors
            }
        }

        private static int ClampInt(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private static bool ParseBool(string val, bool defaultValue)
        {
            if (val == "1" || string.Equals(val, "true", StringComparison.OrdinalIgnoreCase)) return true;
            if (val == "0" || string.Equals(val, "false", StringComparison.OrdinalIgnoreCase)) return false;
            return defaultValue;
        }
    }
}
