using System;
using System.IO;
using System.Reflection;

[assembly: AssemblyTitle("Ahenk")]
[assembly: AssemblyProduct("Ahenk")]
[assembly: AssemblyVersion("0.5.0.0")]
[assembly: AssemblyFileVersion("0.5.0.0")]

namespace Ahenk.App
{
    internal static class AppVersionInfo
    {
        public const string Version = "0.5.0";
        public const string PhaseTag = "Phase 5.0";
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
            return "0.5.0-dev";
        }
    }
}
