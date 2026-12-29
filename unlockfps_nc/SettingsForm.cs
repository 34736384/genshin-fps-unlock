using System.Reflection.PortableExecutable;
using unlockfps_nc.Model;
using unlockfps_nc.Resources;
using unlockfps_nc.Service;
using unlockfps_nc.Utility;

namespace unlockfps_nc
{
    public partial class SettingsForm : Form
    {
        private readonly ConfigService _configService;
        private readonly Config _config;

        public SettingsForm(ConfigService configService)
        {
            InitializeComponent();
            Localizer.Apply(this);
            _configService = configService;
            _config = configService.Config;

            SetupBindings();

#if RELEASEMIN
            TabCtrlSettings.Controls.Remove(TabDlls);
#endif
        }

        private void SetupBindings()
        {
            // General
            CBStartMinimized.DataBindings.Add(nameof(CheckBox.Checked), _config, nameof(Config.StartMinimized), true, DataSourceUpdateMode.OnPropertyChanged);
            CBAutoClose.DataBindings.Add(nameof(CheckBox.Checked), _config, nameof(Config.AutoClose), true, DataSourceUpdateMode.OnPropertyChanged);
            CBPowerSave.DataBindings.Add(nameof(CheckBox.Checked), _config, nameof(Config.UsePowerSave), true, DataSourceUpdateMode.OnPropertyChanged);
            CBEnableBackgroundGamepadInput.DataBindings.Add(nameof(CheckBox.Checked), _config, nameof(Config.EnableBackgroundGamepadInput), true, DataSourceUpdateMode.OnPropertyChanged);
            CBHdr.DataBindings.Add(nameof(CheckBox.Checked), _config, nameof(Config.UseHDR), true, DataSourceUpdateMode.OnPropertyChanged);
            ComboPriority.DataBindings.Add(nameof(ComboBox.SelectedIndex), _config, nameof(Config.Priority), true, DataSourceUpdateMode.OnPropertyChanged);

            // Launch Options
            CBPopup.DataBindings.Add(nameof(CheckBox.Checked), _config, nameof(Config.PopupWindow), true, DataSourceUpdateMode.OnPropertyChanged);
            CBFullscreen.DataBindings.Add(nameof(CheckBox.Checked), _config, nameof(Config.Fullscreen), true, DataSourceUpdateMode.OnPropertyChanged);
            CBCustomRes.DataBindings.Add(nameof(CheckBox.Checked), _config, nameof(Config.UseCustomRes), true, DataSourceUpdateMode.OnPropertyChanged);
            CBUseMobileUI.DataBindings.Add(nameof(CheckBox.Checked), _config, nameof(Config.UseMobileUI), true, DataSourceUpdateMode.OnPropertyChanged);
            InputResX.DataBindings.Add(nameof(NumericUpDown.Value), _config, nameof(Config.CustomResX), true, DataSourceUpdateMode.OnPropertyChanged);
            InputResY.DataBindings.Add(nameof(NumericUpDown.Value), _config, nameof(Config.CustomResY), true, DataSourceUpdateMode.OnPropertyChanged);
            ComboFullscreenMode.DataBindings.Add(nameof(ComboBox.SelectedIndex), _config, nameof(Config.IsExclusiveFullscreen), true, DataSourceUpdateMode.OnPropertyChanged);
            InputMonitorNum.DataBindings.Add(nameof(NumericUpDown.Value), _config, nameof(Config.MonitorNum), true, DataSourceUpdateMode.OnPropertyChanged);

#if !RELEASEMIN
            // DLLs
            RefreshDllList();
            CBSuspendLoad.DataBindings.Add(nameof(CheckBox.Checked), _config, nameof(Config.SuspendLoad), true, DataSourceUpdateMode.OnPropertyChanged);
#endif
        }

        private void UpdateControlState()
        {
            if (_config.PopupWindow) // borderless window and fullscreen are mutually exclusive
                _config.Fullscreen = false;

            CBPopup.Enabled = !_config.Fullscreen;
            CBFullscreen.Enabled = !_config.PopupWindow;
            InputResX.Enabled = _config.UseCustomRes;
            InputResY.Enabled = _config.UseCustomRes;
            ComboFullscreenMode.Enabled = _config is { Fullscreen: true, PopupWindow: false };
        }

        private void LaunchOptionsChanged(object sender, EventArgs e)
        {
            UpdateControlState();
        }

        private void SettingsForm_Load(object sender, EventArgs e)
        {
            UpdateControlState();
        }

        private void SettingsForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            _configService.Save();
        }

        private void RefreshDllList()
        {
            _config.DllList = _config.DllList.Where(VerifyDll).ToList();

            ListBoxDlls.Items.Clear();
            ListBoxDlls.Items.AddRange(_config.DllList.ToArray<object>());
        }

        private void BtnAddDll_Click(object sender, EventArgs e)
        {
            if (DllAddDialog.ShowDialog(this) != DialogResult.OK)
                return;

            foreach (var file in DllAddDialog.FileNames) {
                if (!VerifyDll(file)) {
                    MessageBox.Show(this, string.Format(Strings.InvalidDllFormat, file),
                        Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    continue;
                }

                if (!_config.DllList.Contains(file, StringComparer.OrdinalIgnoreCase))
                    _config.DllList.Add(file);
            }

            RefreshDllList();
        }

        private void BtnRemoveDll_Click(object sender, EventArgs e)
        {
            var selectedIndex = ListBoxDlls.SelectedIndex;
            if (selectedIndex == -1)
                return;

            _config.DllList.RemoveAt(selectedIndex);
            RefreshDllList();
        }

        private static bool VerifyDll(string fullPath)
        {
            if (!File.Exists(fullPath))
                return false;

            try {
                using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var peReader = new PEReader(fs);
                return !peReader.HasMetadata && peReader.PEHeaders.CoffHeader.Machine == Machine.Amd64;
            }
            catch (BadImageFormatException) {
                return false;
            }
            catch (IOException) {
                return false;
            }
        }

        private void ListBoxDlls_Format(object sender, ListControlConvertEventArgs e)
        {
            e.Value = Path.GetFileName(e.Value as string);
        }

        private void ListBoxDlls_MouseMove(object sender, MouseEventArgs e)
        {
            var index = ListBoxDlls.IndexFromPoint(e.Location);
            if (index < 0 || index >= _config.DllList.Count)
                return;

            ToolTipSettings.SetToolTip(ListBoxDlls, _config.DllList[index]);
        }
    }
}
