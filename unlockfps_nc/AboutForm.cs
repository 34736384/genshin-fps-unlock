using System.Diagnostics;

namespace unlockfps_nc
{
    public partial class AboutForm : Form
    {
        private const string RepoUrl = "https://github.com/34736384/genshin-fps-unlock";
        private const string IssuesUrl = RepoUrl + "/issues";

        public AboutForm()
        {
            InitializeComponent();
        }

        private void AboutForm_Load(object sender, EventArgs e)
        {
            LabelTitle.Text += GetVersionText(Program.Version);
            SetLinkArea(LinkLabelSource, RepoUrl);
            SetLinkArea(LinkLabelIssues, IssuesUrl);
        }

        // only the url is clickable, wherever it ends up in the (translated) text
        private static void SetLinkArea(LinkLabel label, string url)
        {
            var index = label.Text.IndexOf(url, StringComparison.Ordinal);
            label.LinkArea = index >= 0 ? new LinkArea(index, url.Length) : new LinkArea(0, label.Text.Length);
        }

        private void LinkLabelSource_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) => OpenLink(RepoUrl);

        private void LinkLabelIssues_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) => OpenLink(IssuesUrl);

        private static void OpenLink(string url)
            => Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });

        /// <summary>3500 -> 3.5.0, 3510 -> 3.5.10, 3501 -> 3.5.01 (digits: major, minor, build)</summary>
        private static string GetVersionText(int versionNumber)
        {
            var version = versionNumber.ToString();
            var build = version[2..];
            if (build.Length <= 1 || build.EndsWith('0'))
                build = int.Parse(build).ToString();

            return $"{version[0]}.{version[1]}.{build}";
        }
    }
}
