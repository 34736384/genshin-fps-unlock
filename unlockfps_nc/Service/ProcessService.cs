using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using unlockfps_nc.Model;
using unlockfps_nc.Resources;
using unlockfps_nc.Utility;

namespace unlockfps_nc.Service
{
    public sealed class ProcessService : IDisposable
    {
        // Config.Priority index -> priority class (matches the combo box order in SettingsForm)
        private static readonly uint[] PriorityClasses =
        [
            0x00000100, // Realtime
            0x00000080, // High
            0x00008000, // Above normal
            0x00000020, // Normal
            0x00004000, // Below normal
            0x00000040, // Idle
        ];

        private readonly CancellationTokenSource _cts = new();
        private readonly Config _config;
        private readonly IpcService _ipcService;

        private IntPtr _gameHandle = IntPtr.Zero;
        private int _gamePid;

        /// <summary>Raised on a background thread when the game started by the unlocker exits and AutoClose is on.</summary>
        public event Action? AutoCloseRequested;

        public ProcessService(ConfigService configService, IpcService ipcService)
        {
            _config = configService.Config;
            _ipcService = ipcService;

            _ = Task.Run(UnlockerPoll, _cts.Token);
        }

        public bool StartGame()
        {
            if (!File.Exists(_config.GamePath)) {
                ShowError(Strings.GamePathInvalid);
                return false;
            }

            if (IsGameRunning()) {
                ShowError(Strings.GameAlreadyRunning);
                return false;
            }

            if (_gameHandle != IntPtr.Zero) {
                Native.CloseHandle(_gameHandle);
                _gameHandle = IntPtr.Zero;
            }

            if (_config.UseHDR) {
                try {
                    using var key = Registry.CurrentUser.CreateSubKey(GameInfo.GetPlayerPrefsKey(_config.GamePath));
                    key.SetValue("WINDOWS_HDR_ON_h3132281285", 1, RegistryValueKind.DWord);
                }
                catch (Exception e) {
                    ShowError($"Failed to enable HDR: {e.Message}");
                }
            }

            var si = new STARTUPINFO { cb = Marshal.SizeOf<STARTUPINFO>() };
            var creationFlags = _config.SuspendLoad ? Native.CREATE_SUSPENDED : 0u;
            var gameFolder = Path.GetDirectoryName(_config.GamePath);

            if (!Native.CreateProcess(_config.GamePath, BuildCommandLine(), IntPtr.Zero, IntPtr.Zero, false, creationFlags,
                    IntPtr.Zero, gameFolder, ref si, out var pi)) {
                ShowError(string.Format(Strings.CreateProcessFailedFormat, ProcessUtils.LastErrorText()));
                return false;
            }

            if (!Native.SetPriorityClass(pi.hProcess, PriorityClasses[_config.Priority]))
                Debug.WriteLine($"SetPriorityClass failed {ProcessUtils.LastErrorText()}");

#if !RELEASEMIN
            foreach (var dll in _config.DllList) {
                if (!ProcessUtils.InjectDll(pi.hProcess, dll, out var error)) {
                    ShowError(string.Format(Strings.DllInjectionFailedFormat, Path.GetFileName(dll), error));
                    break;
                }
            }
#endif

            if (_config.SuspendLoad)
                Native.ResumeThread(pi.hThread);

            _gamePid = pi.dwProcessId;
            _gameHandle = pi.hProcess;

            Native.CloseHandle(pi.hThread);
            return true;
        }

        private bool IsGameRunning()
        {
            if (_gameHandle != IntPtr.Zero && Native.GetExitCodeProcess(_gameHandle, out var exitCode) && exitCode == Native.STILL_ACTIVE)
                return true;

            // also catch a game started by the launcher or a previous unlocker session
            using var process = FindGameProcess();
            return process != null;
        }

        private static Process? FindGameProcess()
        {
            foreach (var name in GameInfo.ProcessNames) {
                var processes = Process.GetProcessesByName(name);
                for (var i = 1; i < processes.Length; i++)
                    processes[i].Dispose();
                if (processes.Length > 0)
                    return processes[0];
            }
            return null;
        }

        private async Task UnlockerPoll()
        {
            var token = _cts.Token;
            try {
                while (!token.IsCancellationRequested) {
                    await Task.Delay(1000, token);

                    using var process = FindGameProcess();
                    if (process == null)
                        continue;

                    if (await AttachAsync(process, token)) {
                        while (!process.HasExited && !token.IsCancellationRequested) {
                            _ipcService.Update();
                            await Task.Delay(62, token);
                        }
                    }
                    else {
                        // don't retry against the same process, wait for the next one
                        await process.WaitForExitAsync(token);
                    }

                    _ipcService.OnGameExit();

                    if (process.Id == _gamePid && _config.AutoClose) {
                        AutoCloseRequested?.Invoke();
                        return;
                    }

                    await Task.Delay(5000, token);
                }
            }
            catch (OperationCanceledException) {
            }
        }

        /// <summary>Waits for the game window to be drawn, then loads the stub into the game.</summary>
        private async Task<bool> AttachAsync(Process process, CancellationToken token)
        {
            IntPtr window;
            while (!ProcessUtils.IsWindowDrawing(window = ProcessUtils.FindUnityWindow(process.Id))) {
                if (process.HasExited)
                    return false;
                await Task.Delay(1000, token);
            }

            return await Task.Run(() => _ipcService.Attach(window, process), token);
        }

        private string BuildCommandLine()
        {
            var commandLine = new StringBuilder($"\"{_config.GamePath}\" ");
            if (_config.PopupWindow)
                commandLine.Append("-popupwindow ");

            if (_config.UseCustomRes)
                commandLine.Append($"-screen-width {_config.CustomResX} -screen-height {_config.CustomResY} ");

            commandLine.Append($"-screen-fullscreen {(_config.Fullscreen ? 1 : 0)} ");
            if (_config.Fullscreen)
                commandLine.Append($"-window-mode {(_config.IsExclusiveFullscreen ? "exclusive" : "borderless")} ");

            commandLine.Append($"-monitor {_config.MonitorNum} ");
            commandLine.Append(_config.AdditionalCommandLine);
            return commandLine.ToString().TrimEnd();
        }

        private static void ShowError(string message)
            => MessageBox.Show(message, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);

        public void Dispose()
        {
            _cts.Cancel();
            if (_gameHandle != IntPtr.Zero) {
                Native.CloseHandle(_gameHandle);
                _gameHandle = IntPtr.Zero;
            }
        }
    }
}
