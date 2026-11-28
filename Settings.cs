using System;
using System.IO;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;

namespace MPSpecCamLocker
{
    public static class Settings
    {
        public static InputKey MenuKey { get; set; } = InputKey.M;
        public static InputKey CamLockKey { get; set; } = InputKey.F8;

        private static string ConfigPath => Path.Combine(BasePath.Name, "Modules", "MPSpecCamLocker", "hotkeys.txt");

        public static void Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string[] lines = File.ReadAllLines(ConfigPath);
                    if (lines.Length >= 2 &&
                        Enum.TryParse(lines[0], out InputKey mKey) &&
                        Enum.TryParse(lines[1], out InputKey lockKey))
                    {
                        MenuKey = mKey;
                        CamLockKey = lockKey;
                        return;
                    }
                }
            }
            catch { }

            // Fallback to defaults
            MenuKey = InputKey.M;
            CamLockKey = InputKey.F8;
        }

        public static void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(ConfigPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllLines(ConfigPath, new string[] { MenuKey.ToString(), CamLockKey.ToString() });
            }
            catch { }
        }
    }
}