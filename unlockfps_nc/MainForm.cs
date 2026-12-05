using System.Diagnostics;
using System.Net.Http.Json;
using unlockfps_nc.Model;
using unlockfps_nc.Resources;
using unlockfps_nc.Service;
using unlockfps_nc.Utility;

namespace unlockfps_nc
{
    public partial class MainForm : Form
    {
        private const string VersionUrl = "https://ys.ex-m.net/fps-unlock/version";
        private static readonly TimeSpan VersionNotifyInterval = TimeSpan.FromDays(7);

        private readonly ConfigService _configService;
        private readonly Config _config;
        private readonly ProcessService _processService;
        private readonly HdrService _hdrService;

        private Point _windowLocation;
        private Size _windowSize;
        private bool _notifyOnce;

        public MainForm(ConfigService configService, ProcessService processService, HdrService hdrService)
        {
            InitializeComponent();
            Localizer.Apply(this);
            _configService = configService;
            _config = configService.Config;
            _processService = processService;
            _hdrService = hdrService;
            _processService.AutoCloseRequested += () => BeginInvoke(Application.Exit);

            SetupBindings();
        }

        private void SetupBindings()
        {
            InputFPS.DataBindings.Add(nameof(InputFPS.Value), _config, nameof(Config.FPSTarget), true, DataSourceUpdateMode.OnPropertyChanged);
            SliderFPS.DataBindings.Add(nameof(SliderFPS.Value), _config, nameof(Config.FPSTarget), true, DataSourceUpdateMode.OnPropertyChanged);
            CBAutoStart.DataBindings.Add(nameof(CBAutoStart.Checked), _config, nameof(Config.AutoStart), true, DataSourceUpdateMode.OnPropertyChanged);
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            _ = Task.Run(CheckVersion);

            CaptionFit.Apply(this);
            _windowLocation = Location;
            _windowSize = Size;

            if (_config.AutoStart)
                StartGame();
            else if (_config.StartMinimized)
                WindowState = FormWindowState.Minimized;
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            _configService.Save();
            NotifyIconMain.Visible = false;
        }

        private void MainForm_Resize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized)
                NotifyAndHide();
        }

        private void BtnStartGame_Click(object sender, EventArgs e) => StartGame();

        private void StartGameMenuItem_Click(object sender, EventArgs e) => StartGame();

        private void StartGame()
        {
            if (!File.Exists(_config.GamePath))
                ShowSetupForm();

            if (_processService.StartGame())
                WindowState = FormWindowState.Minimized;
        }

        private void SettingsMenuItem_Click(object sender, EventArgs e)
        {
            using var settingsForm = new SettingsForm(_configService);
            settingsForm.ShowDialog(this);
            _hdrService.Refresh();
        }

        private void SetupMenuItem_Click(object sender, EventArgs e) => ShowSetupForm();

        private void ShowSetupForm()
        {
            using var setupForm = new SetupForm(_configService);
            setupForm.ShowDialog(this);
            _hdrService.Refresh();
        }

        private void AboutMenuItem_Click(object sender, EventArgs e)
        {
            using var aboutForm = new AboutForm();
            aboutForm.ShowDialog(this);
        }

        private void ExitMenuItem_Click(object sender, EventArgs e) => Application.Exit();

        private void NotifyIconMain_DoubleClick(object sender, EventArgs e) => RestoreFromTray();

        private void NotifyAndHide()
        {
            NotifyIconMain.Visible = true;
            NotifyIconMain.Text = string.Format(Strings.TrayTextFormat, _config.FPSTarget);
            if (!_notifyOnce) {
                NotifyIconMain.ShowBalloonTip(500);
                _notifyOnce = true;
            }

            ShowInTaskbar = false;
            Hide();
        }

        public void RestoreFromTray()
        {
            if (InvokeRequired) {
                Invoke(RestoreFromTray);
                return;
            }

            WindowState = FormWindowState.Normal;
            ShowInTaskbar = true;
            TopMost = true;
            Show();
            Activate();
            TopMost = false;

            Location = _windowLocation;
            Size = _windowSize;
        }

        private async Task CheckVersion()
        {
            try {
                using var client = new HttpClient();
                var remoteVersion = await client.GetFromJsonAsync<VersionInfo>(VersionUrl);
                if (remoteVersion == null || remoteVersion.Version <= Program.Version)
                    return;

                var utcNow = DateTimeOffset.UtcNow;
                if (utcNow - DateTimeOffset.FromUnixTimeSeconds(_config.LastVersionNotify) < VersionNotifyInterval)
                    return;

                var message = string.Format(Strings.NewVersionFormat, Program.Version, remoteVersion.Version);
                var result = MessageBox.Show(message, Strings.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                    MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);

                if (result == DialogResult.Yes) {
                    Process.Start(new ProcessStartInfo { FileName = remoteVersion.Url, UseShellExecute = true });
                }
                else {
                    _config.LastVersionNotify = utcNow.ToUnixTimeSeconds();
                    _configService.Save();
                }
            }
            catch {
                // offline or unexpected response: ignored
            }
        }
    }
}
