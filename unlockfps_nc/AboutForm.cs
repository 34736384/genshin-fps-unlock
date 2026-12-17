using System.Diagnostics;
using unlockfps_nc.Utility;

namespace unlockfps_nc
{
    public partial class AboutForm : Form
    {
        private const string RepoUrl = "https://github.com/34736384/genshin-fps-unlock";
        private const string IssuesUrl = RepoUrl + "/issues";

        public AboutForm()
        {
            InitializeComponent();
            Localizer.Apply(this);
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
            var text = label.Text;
            var index = text.IndexOf(url, StringComparison.Ordinal);
            if (index < 0) {
                label.LinkArea = new LinkArea(0, text.Length);
                return;
            }

            // with compatible text rendering the link area does not count the CR of line breaks
            label.LinkArea = new LinkArea(index - text.AsSpan(0, index).Count('\r'), url.Length);
        }

        private void LinkLabelSource_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) => OpenLink(RepoUrl);

        private void LinkLabelIssues_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) => OpenLink(IssuesUrl);

        private static void OpenLink(string url)
            => Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });

        private static string GetVersionText(int versionNumber)
        {
            var version = versionNumber.ToString();
            var build = int.Parse(version[2..]);

            return $"{version[0]}.{version[1]}.{build}";
        }
    }
}
