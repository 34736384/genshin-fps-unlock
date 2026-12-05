using System.Text;
using Microsoft.Win32;
using unlockfps_nc.Model;
using unlockfps_nc.Resources;
using unlockfps_nc.Service;
using unlockfps_nc.Utility;

namespace unlockfps_nc
{
    public partial class SetupForm : Form
    {
        private readonly CancellationTokenSource _cts = new();
        private readonly ConfigService _configService;
        private readonly Config _config;

        public SetupForm(ConfigService configService)
        {
            InitializeComponent();
            Localizer.Apply(this);
            _configService = configService;
            _config = configService.Config;
        }

        private void SetupForm_Load(object sender, EventArgs e)
        {
            LabelCurrentPath.Text = string.Format(Strings.CurrentPathFormat, _config.GamePath);
            LabelResult.Text = Strings.Searching;
            LabelResult.ForeColor = Color.Orange;

            _ = Task.Run(SearchGamePath, _cts.Token);
            _ = Task.Run(PollProcess, _cts.Token);
        }

        private void SetupForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            _cts.Cancel();
            _configService.Save();
        }

        private void SearchGamePath()
        {
            var gamePaths = new List<string>();
            foreach (var (keyPath, exeName) in GameInfo.LauncherKeys) {
                using var key = Registry.CurrentUser.OpenSubKey(keyPath);
                if (key?.GetValue("GameInstallPath") is not string installPath)
                    continue;

                var path = Path.GetFullPath(Path.Combine(installPath, exeName));
                if (File.Exists(path) && !gamePaths.Contains(path, StringComparer.OrdinalIgnoreCase))
                    gamePaths.Add(path);
            }

            if (_cts.IsCancellationRequested)
                return;

            BeginInvoke(() => {
                LabelResult.ForeColor = gamePaths.Count > 0 ? Color.Green : Color.Red;
                LabelResult.Text = string.Format(Strings.FoundInstallationsFormat, gamePaths.Count);
                ComboResult.Items.AddRange(gamePaths.ToArray<object>());
                if (gamePaths.Count > 0)
                    ComboResult.SelectedIndex = 0;
            });
        }

        /// <summary>
        /// Picks up the game path from a running game window. The game is left running: the unlocker attaches to it.
        /// System.Diagnostics.Process can't read the path of the elevated game, so this uses the Win32 API directly.
        /// </summary>
        private async Task PollProcess()
        {
            var token = _cts.Token;
            try {
                while (!token.IsCancellationRequested) {
                    await Task.Delay(1000, token);

                    var processPath = FindRunningGamePath();
                    if (string.IsNullOrEmpty(processPath))
                        continue;

                    _config.GamePath = processPath;
                    BeginInvoke(() => {
                        MessageBox.Show(this, string.Format(Strings.GameFoundFormat, processPath), Strings.Success,
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        Close();
                    });
                    return;
                }
            }
            catch (OperationCanceledException) {
            }
        }

        private static string FindRunningGamePath()
        {
            var result = string.Empty;
            var className = new StringBuilder(256);

            Native.EnumWindows((hWnd, _) =>
            {
                Native.GetClassName(hWnd, className, className.Capacity);
                if (className.ToString() != ProcessUtils.UnityWindowClass)
                    return true;

                Native.GetWindowThreadProcessId(hWnd, out var pid);
                var processHandle = Native.OpenProcess(ProcessAccess.QUERY_LIMITED_INFORMATION, false, pid);
                if (processHandle == IntPtr.Zero)
                    return true;

                try {
                    var path = ProcessUtils.GetProcessPath(processHandle);
                    if (!GameInfo.IsGameExe(path))
                        return true;

                    result = path;
                    return false;
                }
                finally {
                    Native.CloseHandle(processHandle);
                }
            }, IntPtr.Zero);

            return result;
        }

        private void BtnBrowse_Click(object sender, EventArgs e)
        {
            if (BrowseDialog.ShowDialog(this) != DialogResult.OK)
                return;

            var selectedFile = BrowseDialog.FileName;
            if (!GameInfo.IsGameExe(selectedFile)) {
                MessageBox.Show(this, string.Format(Strings.SelectGameExeFormat, string.Join(" / ", GameInfo.ExeNames)),
                    Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (!Directory.Exists(GameInfo.GetDataFolder(selectedFile))) {
                MessageBox.Show(this, Strings.WrongFolder, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _config.GamePath = selectedFile;
            Close();
        }

        private void BtnConfirm_Click(object sender, EventArgs e)
        {
            if (ComboResult.SelectedItem is not string selectedPath || string.IsNullOrEmpty(selectedPath))
                return;

            _config.GamePath = selectedPath;
            Close();
        }
    }
}
