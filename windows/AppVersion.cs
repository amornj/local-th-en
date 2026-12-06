using System.Reflection;

[assembly: AssemblyTitle("Local TH-EN")]
[assembly: AssemblyProduct("Local TH-EN")]
[assembly: AssemblyVersion(LocalThEn.AppVersion.Number + ".0")]
[assembly: AssemblyFileVersion(LocalThEn.AppVersion.Number + ".0")]
[assembly: AssemblyInformationalVersion(LocalThEn.AppVersion.Number)]

namespace LocalThEn {
    internal static class AppVersion {
        public const string Title = "Local TH-EN Basic";
        public const string Number = "1.3.1";
        public const string Display = "v" + Number;
    }
}

