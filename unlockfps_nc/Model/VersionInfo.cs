namespace unlockfps_nc.Model
{
    /// <summary>Response of the version check endpoint.</summary>
    public class VersionInfo
    {
        public int Version { get; set; }

        public string Url { get; set; } = string.Empty;
    }
}
