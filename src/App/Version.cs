using System;
using System.IO;
using System.Reflection;

[assembly: AssemblyTitle("Ahenk")]
[assembly: AssemblyProduct("Ahenk")]
[assembly: AssemblyVersion("10.0.0.5")]
[assembly: AssemblyFileVersion("10.0.0.5")]
[assembly: AssemblyInformationalVersion("10.0.0-rc.3")]

namespace Ahenk.App
{
    internal static class AppVersionInfo
    {
        public const string Version = "10.0.0-rc.3";
        public const string PhaseTag = "Phase 10.0 RC3";
        public static readonly string BuildId = ComputeBuildId();

        public static string ExecutablePath
        {
            get
            {
                try { return Assembly.GetExecutingAssembly().Location ?? ""; }
                catch (Exception) { return ""; }
            }
        }

        static string ComputeBuildId()
        {
            try
            {
                string loc = ExecutablePath;
                if (!string.IsNullOrEmpty(loc) && File.Exists(loc))
                    return File.GetLastWriteTime(loc).ToString("yyyyMMdd-HHmmss");
            }
            catch (Exception) { }
            return Version + "-dev";
        }
    }
}
