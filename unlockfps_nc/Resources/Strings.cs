using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace unlockfps_nc.Resources
{
    /// <summary>
    /// Message strings for <see cref="CultureInfo.CurrentUICulture"/>, from Strings.resx and its translations (Strings.zh-Hans.resx, ...).
    /// The property name is the resource key.
    /// </summary>
    internal static class Strings
    {
        private static readonly ResourceManager ResourceManager = new(typeof(Strings).FullName!, typeof(Strings).Assembly);

        private static string Get([CallerMemberName] string key = "")
            => ResourceManager.GetString(key, CultureInfo.CurrentUICulture) ?? key;

        public static string AppName => Get();
        public static string Error => Get();
        public static string Success => Get();

        /// <summary>{0}: fps</summary>
        public static string TrayTextFormat => Get();

        /// <summary>{0}: current version, {1}: latest version</summary>
        public static string NewVersionFormat => Get();

        /// <summary>{0}: dll path</summary>
        public static string InvalidDllFormat => Get();

        /// <summary>{0}: game path</summary>
        public static string CurrentPathFormat => Get();
        public static string Searching => Get();

        /// <summary>{0}: count</summary>
        public static string FoundInstallationsFormat => Get();

        /// <summary>{0}: game path</summary>
        public static string GameFoundFormat => Get();

        /// <summary>{0}: game exe names</summary>
        public static string SelectGameExeFormat => Get();
        public static string WrongFolder => Get();

        public static string UnlockerInGameFolder => Get();
        public static string GamePathInvalid => Get();
        public static string GameAlreadyRunning => Get();

        /// <summary>{0}: win32 error</summary>
        public static string CreateProcessFailedFormat => Get();

        /// <summary>{0}: dll name, {1}: error</summary>
        public static string DllInjectionFailedFormat => Get();

        /// <summary>{0}: win32 error</summary>
        public static string StubLoadFailedFormat => Get();
        public static string StubHookResolveFailed => Get();

        /// <summary>{0}: win32 error</summary>
        public static string WindowHookFailedFormat => Get();

        /// <summary>{0}: win32 error</summary>
        public static string PostMessageFailedFormat => Get();
        public static string StubNoResponse => Get();
    }
}
