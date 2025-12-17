using System;
using System.IO;

namespace WorldOfGooLite.Game
{
    internal static class SaveSystem
    {
        private static string SaveDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WorldOfGooLite");

        private static string SavePath => Path.Combine(SaveDir, "save.txt");

        public static int LoadHighestUnlocked(int maxLevels)
        {
            try
            {
                if (!File.Exists(SavePath)) return 1;
                string t = File.ReadAllText(SavePath).Trim();
                if (int.TryParse(t, out int v))
                    return Math.Max(1, Math.Min(maxLevels, v));
            }
            catch { }
            return 1;
        }

        public static void SaveHighestUnlocked(int levelIndex)
        {
            try
            {
                Directory.CreateDirectory(SaveDir);
                File.WriteAllText(SavePath, levelIndex.ToString());
            }
            catch { }
        }
    }
}
