using System;

namespace Meridian.Model
{
    public class AppUpdateInfo
    {
        public Version Version { get; set; }

        public string CommitHash { get; set; }

        public string DisplayVersion { get; set; }

        public string ReleaseName { get; set; }

        public string ReleaseNotes { get; set; }

        public string ReleasePageUrl { get; set; }

        public string PackageAssetName { get; set; }

        public string PackageDownloadUrl { get; set; }

        public long PackageSizeBytes { get; set; }

        public bool IsUpdateAvailable { get; set; }
    }
}
