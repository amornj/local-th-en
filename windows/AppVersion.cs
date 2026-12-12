using System.Reflection;

[assembly: AssemblyTitle("Local TH-EN")]
[assembly: AssemblyProduct("Local TH-EN")]
[assembly: AssemblyVersion(LocalThEn.AppVersion.Number + ".0")]
[assembly: AssemblyFileVersion(LocalThEn.AppVersion.Number + ".0")]
[assembly: AssemblyInformationalVersion(LocalThEn.AppVersion.Number)]

namespace LocalThEn {
    internal static class AppVersion {
        public const string Title = "Local TH-EN Advance";
        public const string Number = "2.2.0";
        public const string Display = "v" + Number;
    }
}

