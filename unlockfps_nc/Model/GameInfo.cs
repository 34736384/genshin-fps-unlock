namespace unlockfps_nc.Model
{
    /// <summary>Names and registry locations of the two game clients (global: GenshinImpact.exe, CN: YuanShen.exe).</summary>
    internal static class GameInfo
    {
        public const string GlobalExeName = "GenshinImpact.exe";
        public const string ChinaExeName = "YuanShen.exe";

        public static readonly string[] ExeNames = [GlobalExeName, ChinaExeName];
        public static readonly string[] ProcessNames = ExeNames.Select(Path.GetFileNameWithoutExtension).ToArray()!;

        /// <summary>HoYoPlay launcher install entries (HKCU) and the exe they install.</summary>
        public static readonly (string KeyPath, string ExeName)[] LauncherKeys =
        [
            (@"Software\Cognosphere\HYP\1_1\hk4e_global", GlobalExeName),
            (@"Software\miHoYo\HYP\1_1\hk4e_cn", ChinaExeName),
        ];

        public static bool IsGameExe(string path)
            => ExeNames.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);

        public static bool IsChinaClient(string path)
            => string.Equals(Path.GetFileName(path), ChinaExeName, StringComparison.OrdinalIgnoreCase);

        /// <summary>The Unity data folder next to the exe (GenshinImpact_Data, YuanShen_Data).</summary>
        public static string GetDataFolder(string exePath)
            => Path.Combine(Path.GetDirectoryName(exePath) ?? "", Path.GetFileNameWithoutExtension(exePath) + "_Data");

        /// <summary>The game's Unity PlayerPrefs key (HKCU), named after the product name of the client.</summary>
        public static string GetPlayerPrefsKey(string exePath)
            => IsChinaClient(exePath) ? @"Software\miHoYo\原神" : @"Software\miHoYo\Genshin Impact";
    }
}
