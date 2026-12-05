using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using unlockfps_nc.Model;

namespace unlockfps_nc.Service
{
    /// <summary>
    /// Keeps the game's HDR setting on while <see cref="Config.UseHDR"/> is set.
    /// The game stores it in its Unity PlayerPrefs (HKCU) and writes it back as off when it runs, so a single write before
    /// the launch doesn't last: this watches the value for as long as the unlocker runs and turns it back on whenever it
    /// changes, which also covers a game started from the launcher.
    /// </summary>
    public sealed class HdrService : IDisposable
    {
        // PlayerPrefs value name: key + "_h" + Unity's hash of the key (REG_DWORD)
        private const string HdrValueName = "WINDOWS_HDR_ON_h3132281285";

        private const uint REG_NOTIFY_CHANGE_LAST_SET = 0x4;

        private readonly Config _config;
        private readonly CancellationTokenSource _cts = new();
        private readonly AutoResetEvent _refresh = new(false);
        private readonly Thread _thread;

        public HdrService(ConfigService configService)
        {
            _config = configService.Config;
            _thread = new Thread(WatchLoop) { IsBackground = true, Name = "HDR watcher" };
            _thread.Start();
        }

        /// <summary>Re-reads <see cref="Config.UseHDR"/> and the game path, e.g. after the settings changed.</summary>
        public void Refresh() => _refresh.Set();

        /// <summary>Writes the setting once, right away (before the unlocker starts the game).</summary>
        public void Apply()
        {
            if (!_config.UseHDR || string.IsNullOrEmpty(_config.GamePath))
                return;

            try {
                using var key = Registry.CurrentUser.CreateSubKey(GameInfo.GetPlayerPrefsKey(_config.GamePath));
                EnsureEnabled(key);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) {
            }

            Refresh();
        }

        private static void EnsureEnabled(RegistryKey key)
        {
            if (key.GetValue(HdrValueName) is not int value || value != 1)
                key.SetValue(HdrValueName, 1, RegistryValueKind.DWord);
        }

        private void WatchLoop()
        {
            var token = _cts.Token;
            while (!token.IsCancellationRequested) {
                var keyPath = _config.UseHDR && !string.IsNullOrEmpty(_config.GamePath) ? GameInfo.GetPlayerPrefsKey(_config.GamePath) : null;
                if (keyPath == null) {
                    WaitHandle.WaitAny([token.WaitHandle, _refresh]);
                    continue;
                }

                try {
                    Watch(keyPath, token);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) {
                    // try again later (or after the settings changed)
                    WaitHandle.WaitAny([token.WaitHandle, _refresh], TimeSpan.FromSeconds(30));
                }
            }
        }

        /// <summary>Holds the value on until the settings change or the unlocker exits.</summary>
        private void Watch(string keyPath, CancellationToken token)
        {
            using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
            using var changed = new AutoResetEvent(false);

            while (!token.IsCancellationRequested) {
                // arm the notification first, so a change made between the check and the wait is not missed
                var error = RegNotifyChangeKeyValue(key.Handle, false, REG_NOTIFY_CHANGE_LAST_SET, changed.SafeWaitHandle, true);
                if (error != 0)
                    throw new IOException($"RegNotifyChangeKeyValue failed ({error})");

                EnsureEnabled(key);

                if (WaitHandle.WaitAny([token.WaitHandle, _refresh, changed]) != 2)
                    return; // cancelled, or the settings changed: start over with the current settings
            }
        }

        [DllImport("advapi32.dll")]
        private static extern int RegNotifyChangeKeyValue(SafeRegistryHandle hKey, bool bWatchSubtree, uint dwNotifyFilter,
            SafeWaitHandle hEvent, bool fAsynchronous);

        public void Dispose()
        {
            _cts.Cancel();
            if (!_thread.Join(TimeSpan.FromSeconds(1)))
                return; // still running (e.g. stuck in the registry): leave the handles to the process exit

            _refresh.Dispose();
            _cts.Dispose();
        }
    }
}
