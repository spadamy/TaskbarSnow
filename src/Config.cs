using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace TaskbarSnow
{
    /// <summary>
    /// Lightweight INI-based configuration persistence and Windows Startup registry toggle.
    /// Zero external serialization libraries required.
    /// </summary>
    internal sealed class AppConfig
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "TaskbarSnow";

        public SnowIntensity Intensity = SnowIntensity.Normal;
        public DriftSize DriftSize = DriftSize.Small;
        public int TargetFps = 30; // 20 = Ultra-Eco, 30 = Balanced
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

                    if (string.Equals(key, "Intensity", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(val, "Light", StringComparison.OrdinalIgnoreCase)) cfg.Intensity = SnowIntensity.Light;
                        else if (string.Equals(val, "Blizzard", StringComparison.OrdinalIgnoreCase)) cfg.Intensity = SnowIntensity.Blizzard;
                        else cfg.Intensity = SnowIntensity.Normal;
                    }
                    else if (string.Equals(key, "DriftSize", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(val, "Tiny", StringComparison.OrdinalIgnoreCase)) cfg.DriftSize = DriftSize.Tiny;
                        else if (string.Equals(val, "Medium", StringComparison.OrdinalIgnoreCase)) cfg.DriftSize = DriftSize.Medium;
                        else cfg.DriftSize = DriftSize.Small;
                    }
                    else if (string.Equals(key, "TargetFps", StringComparison.OrdinalIgnoreCase))
                    {
                        int fps;
                        if (int.TryParse(val, out fps) && (fps == 20 || fps == 30))
                            cfg.TargetFps = fps;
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
                    "Intensity=" + Intensity.ToString() + "\r\n" +
                    "DriftSize=" + DriftSize.ToString() + "\r\n" +
                    "TargetFps=" + TargetFps.ToString() + "\r\n" +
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
                        if (!string.IsNullOrEmpty(exePath))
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

        private static bool ParseBool(string val, bool defaultValue)
        {
            if (val == "1" || string.Equals(val, "true", StringComparison.OrdinalIgnoreCase)) return true;
            if (val == "0" || string.Equals(val, "false", StringComparison.OrdinalIgnoreCase)) return false;
            return defaultValue;
        }
    }
}
