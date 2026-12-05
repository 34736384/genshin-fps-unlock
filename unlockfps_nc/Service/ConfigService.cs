using System.Text;
using System.Text.Json;
using unlockfps_nc.Model;

namespace unlockfps_nc.Service
{
    public class ConfigService
    {
        public const int MinFps = 1;
        public const int MaxFps = 1000;

        private const string ConfigName = "fps_config.json";
        private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };
        private readonly object _lock = new();

        public Config Config { get; private set; } = new();

        public ConfigService()
        {
            Load();
            Sanitize();
        }

        private static string FullPath => Path.Combine(AppContext.BaseDirectory, ConfigName);

        private void Load()
        {
            if (!File.Exists(FullPath))
                return;

            try {
                var config = JsonSerializer.Deserialize<Config>(File.ReadAllText(FullPath));
                if (config != null)
                    Config = config;
            }
            catch (JsonException) {
                // corrupted config, fall back to defaults
            }
        }

        private void Sanitize()
        {
            Config.FPSTarget = Math.Clamp(Config.FPSTarget, MinFps, MaxFps);
            Config.Priority = Math.Clamp(Config.Priority, 0, 5);
            Config.CustomResX = Math.Clamp(Config.CustomResX, 200, 7680);
            Config.CustomResY = Math.Clamp(Config.CustomResY, 200, 4320);
            Config.MonitorNum = Math.Clamp(Config.MonitorNum, 1, 100);
            Config.GamePath ??= "";
            Config.AdditionalCommandLine ??= "";
            Config.DllList ??= new();
        }

        public void Save()
        {
            lock (_lock) {
                var configPath = FullPath;
                var json = JsonSerializer.Serialize(Config, SerializerOptions);

                var wasHidden = false;
                if (File.Exists(configPath)) {
                    var attributes = File.GetAttributes(configPath);
                    if ((attributes & FileAttributes.Hidden) != 0) {
                        wasHidden = true;
                        File.SetAttributes(configPath, attributes & ~FileAttributes.Hidden);
                    }
                }

                try {
                    using var fs = new FileStream(configPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough);
                    using var sw = new StreamWriter(fs, Encoding.UTF8);
                    sw.Write(json);
                }
                finally {
                    if (wasHidden && File.Exists(configPath))
                        File.SetAttributes(configPath, File.GetAttributes(configPath) | FileAttributes.Hidden);
                }
            }
        }
    }
}
