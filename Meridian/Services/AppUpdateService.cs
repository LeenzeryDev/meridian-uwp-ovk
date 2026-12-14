using GalaSoft.MvvmLight.Threading;
using Jupiter.Utils.Helpers;
using Meridian.Model;
using Meridian.Utils.Helpers;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Storage;
using Windows.System;

namespace Meridian.Services
{
    /// <summary>
    /// Checks GitHub Releases for LeenzeryDev/meridian-uwp-ovk and downloads the matching .appxbundle
    /// directly inside the app, handing it off to Windows App Installer for a 1-click in-place update.
    /// </summary>
    public class AppUpdateService
    {
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/LeenzeryDev/meridian-uwp-ovk/releases/latest";
        private const string ReleasesPageFallbackUrl = "https://github.com/LeenzeryDev/meridian-uwp-ovk/releases/latest";

        private static readonly HttpClient HttpClient = CreateHttpClient();
        private static readonly Regex AppxVersionRegex = new Regex(@"(\d+\.\d+\.\d+\.\d+)", RegexOptions.Compiled);
        private static readonly Regex CommitHashRegex = new Regex(@"(?:\+|`|\()([0-9a-f]{7})(?:`|,|\))", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private CancellationTokenSource _downloadCts;

        public event EventHandler StateChanged;

        public bool IsChecking { get; private set; }

        public bool IsDownloading { get; private set; }

        public double DownloadProgress { get; private set; }

        public string StatusMessage { get; private set; }

        public AppUpdateInfo LatestRelease { get; private set; }

        public bool IsUpdateAvailable => LatestRelease != null && LatestRelease.IsUpdateAvailable;

        public async Task<AppUpdateInfo> CheckForUpdatesAsync(CancellationToken token = default(CancellationToken))
        {
            if (IsChecking || IsDownloading)
                return LatestRelease;

            IsChecking = true;
            StatusMessage = Resources.GetStringByKey("Update_Checking");
            RaiseStateChanged();

            try
            {
                using (var response = await HttpClient.GetAsync(LatestReleaseApiUrl, token))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        StatusMessage = Resources.GetStringByKey("Update_CheckFailed");
                        return null;
                    }

                    var json = await response.Content.ReadAsStringAsync();
                    var release = JObject.Parse(json);

                    var releaseName = release["name"]?.ToString() ?? string.Empty;
                    var tagName = release["tag_name"]?.ToString() ?? string.Empty;
                    var body = release["body"]?.ToString() ?? string.Empty;
                    var htmlUrl = release["html_url"]?.ToString() ?? ReleasesPageFallbackUrl;
                    var assets = release["assets"] as JArray;

                    var selectedAsset = SelectMatchingBundleAsset(assets);
                    var assetName = selectedAsset?["name"]?.ToString();
                    var assetUrl = selectedAsset?["browser_download_url"]?.ToString();
                    var assetSize = selectedAsset?["size"]?.Value<long>() ?? 0;

                    var releaseVersion = ExtractReleaseVersion(assetName, body, tagName);
                    var releaseCommit = ExtractShortSha(body, releaseName);

                    var currentVersion = GetCurrentPackageVersion();
                    var currentCommit = (BuildInfo.CommitHash ?? string.Empty).Trim();

                    bool hasUpdate = IsNewerRelease(currentVersion, currentCommit, releaseVersion, releaseCommit);
                    string displayVersion = BuildDisplayVersion(releaseVersion, releaseCommit, releaseName);

                    LatestRelease = new AppUpdateInfo
                    {
                        Version = releaseVersion,
                        CommitHash = releaseCommit,
                        DisplayVersion = displayVersion,
                        ReleaseName = releaseName,
                        ReleaseNotes = body.Trim(),
                        ReleasePageUrl = htmlUrl,
                        PackageAssetName = assetName,
                        PackageDownloadUrl = assetUrl,
                        PackageSizeBytes = assetSize,
                        IsUpdateAvailable = hasUpdate
                    };

                    if (hasUpdate)
                    {
                        StatusMessage = string.Format(Resources.GetStringByKey("Update_Available"), displayVersion);
                    }
                    else
                    {
                        StatusMessage = Resources.GetStringByKey("Update_UpToDate");
                    }

                    return LatestRelease;
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "AppUpdateService.CheckForUpdatesAsync failed");
                StatusMessage = Resources.GetStringByKey("Update_CheckFailed");
                return null;
            }
            finally
            {
                IsChecking = false;
                RaiseStateChanged();
            }
        }

        public async Task<bool> DownloadAndInstallUpdateAsync()
        {
            if (IsDownloading)
                return false;

            if (LatestRelease == null || string.IsNullOrWhiteSpace(LatestRelease.PackageDownloadUrl))
            {
                var info = await CheckForUpdatesAsync();
                if (info == null || !info.IsUpdateAvailable || string.IsNullOrWhiteSpace(info.PackageDownloadUrl))
                    return false;
            }

            _downloadCts = new CancellationTokenSource();
            var token = _downloadCts.Token;

            IsDownloading = true;
            DownloadProgress = 0;
            StatusMessage = string.Format(Resources.GetStringByKey("Update_Downloading"), LatestRelease.DisplayVersion);
            RaiseStateChanged();

            try
            {
                var fileName = !string.IsNullOrWhiteSpace(LatestRelease.PackageAssetName)
                    ? LatestRelease.PackageAssetName
                    : "Meridian_Update.appxbundle";

                StorageFile packageFile = await CreateUpdatePackageFileAsync(fileName);

                using (var request = new HttpRequestMessage(HttpMethod.Get, LatestRelease.PackageDownloadUrl))
                using (var response = await HttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
                {
                    response.EnsureSuccessStatusCode();

                    var totalBytes = response.Content.Headers.ContentLength ?? LatestRelease.PackageSizeBytes;
                    using (var httpStream = await response.Content.ReadAsStreamAsync())
                    using (var fileStream = await packageFile.OpenStreamForWriteAsync())
                    {
                        fileStream.SetLength(0);
                        var buffer = new byte[81920];
                        long totalRead = 0;
                        int lastPercent = -1;
                        int bytesRead;

                        while ((bytesRead = await httpStream.ReadAsync(buffer, 0, buffer.Length, token)) > 0)
                        {
                            await fileStream.WriteAsync(buffer, 0, bytesRead, token);
                            totalRead += bytesRead;

                            if (totalBytes > 0)
                            {
                                int percent = (int)Math.Min(100, (totalRead * 100L) / totalBytes);
                                if (percent != lastPercent)
                                {
                                    lastPercent = percent;
                                    DownloadProgress = percent;
                                    RaiseStateChanged();
                                }
                            }
                        }

                        await fileStream.FlushAsync(token);
                    }
                }

                DownloadProgress = 100;
                StatusMessage = Resources.GetStringByKey("Update_LaunchingInstaller");
                RaiseStateChanged();

                bool launched = false;
                await DispatcherHelper.UIDispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, async () =>
                {
                    try
                    {
                        launched = await Launcher.LaunchFileAsync(packageFile);
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex, "Launcher.LaunchFileAsync failed for update package");
                        launched = false;
                    }

                    if (!launched)
                    {
                        StatusMessage = Resources.GetStringByKey("Update_OpenGitHubFallback");
                        RaiseStateChanged();
                        await OpenReleasePageAsync();
                    }
                });

                return true;
            }
            catch (OperationCanceledException)
            {
                StatusMessage = Resources.GetStringByKey("Download_Cancelled");
                return false;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "AppUpdateService.DownloadAndInstallUpdateAsync failed");
                StatusMessage = Resources.GetStringByKey("Update_DownloadFailed");
                return false;
            }
            finally
            {
                IsDownloading = false;
                if (_downloadCts != null)
                {
                    _downloadCts.Dispose();
                    _downloadCts = null;
                }
                RaiseStateChanged();
            }
        }

        public void CancelDownload()
        {
            _downloadCts?.Cancel();
        }

        public async Task OpenReleasePageAsync()
        {
            var url = LatestRelease?.ReleasePageUrl;
            if (string.IsNullOrWhiteSpace(url))
                url = ReleasesPageFallbackUrl;

            try
            {
                await Launcher.LaunchUriAsync(new Uri(url));
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Unable to open release page");
            }
        }

        private static async Task<StorageFile> CreateUpdatePackageFileAsync(string fileName)
        {
            if (DeviceHelper.IsMobile())
            {
                // On Windows 10 Mobile, DownloadsFolder lets the OS hand off .appxbundle to the built-in app installer
                return await DownloadsFolder.CreateFileAsync(fileName, CreationCollisionOption.GenerateUniqueName);
            }

            var updatesFolder = await ApplicationData.Current.TemporaryFolder.CreateFolderAsync("Updates", CreationCollisionOption.OpenIfExists);
            return await updatesFolder.CreateFileAsync(fileName, CreationCollisionOption.ReplaceExisting);
        }

        private static JObject SelectMatchingBundleAsset(JArray assets)
        {
            if (assets == null || assets.Count == 0)
                return null;

            var list = assets.OfType<JObject>().ToList();
            if (list.Count == 0)
                return null;

            bool isArm64 = false;
            try
            {
                isArm64 = Package.Current.Id.Architecture == ProcessorArchitecture.Arm64;
            }
            catch
            {
                isArm64 = false;
            }

            if (isArm64)
            {
                return list.FirstOrDefault(a => IsPackageAsset(a) && NameContains(a, "ARM64"))
                    ?? list.FirstOrDefault(a => IsPackageAsset(a));
            }

            return list.FirstOrDefault(a => IsPackageAsset(a) && !NameContains(a, "ARM64"))
                ?? list.FirstOrDefault(a => IsPackageAsset(a));
        }

        private static bool IsPackageAsset(JObject asset)
        {
            var name = asset["name"]?.ToString();
            if (string.IsNullOrEmpty(name))
                return false;

            return name.EndsWith(".appxbundle", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".msixbundle", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".appx", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".msix", StringComparison.OrdinalIgnoreCase);
        }

        private static bool NameContains(JObject asset, string token)
        {
            var name = asset["name"]?.ToString();
            return !string.IsNullOrEmpty(name) && name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Version GetCurrentPackageVersion()
        {
            try
            {
                var v = Package.Current.Id.Version;
                return new Version(v.Major, v.Minor, v.Build, v.Revision);
            }
            catch
            {
                return new Version(7, 2, 0, 0);
            }
        }

        private static Version ExtractReleaseVersion(string assetName, string body, string tagName)
        {
            foreach (var source in new[] { assetName, body, tagName })
            {
                if (string.IsNullOrWhiteSpace(source))
                    continue;

                var match = AppxVersionRegex.Match(source);
                if (match.Success && Version.TryParse(match.Groups[1].Value, out var parsed))
                    return parsed;
            }

            return null;
        }

        private static string ExtractShortSha(string body, string releaseName)
        {
            foreach (var source in new[] { body, releaseName })
            {
                if (string.IsNullOrWhiteSpace(source))
                    continue;

                var match = CommitHashRegex.Match(source);
                if (match.Success)
                    return match.Groups[1].Value.ToLowerInvariant();
            }

            return null;
        }

        private static bool IsNewerRelease(Version currentVersion, string currentSha, Version releaseVersion, string releaseSha)
        {
            if (!string.IsNullOrEmpty(currentSha) && !string.IsNullOrEmpty(releaseSha) &&
                string.Equals(currentSha, releaseSha, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (releaseVersion != null && currentVersion != null)
            {
                int cmp = releaseVersion.CompareTo(currentVersion);
                if (cmp > 0)
                    return true;
                if (cmp < 0)
                    return false;
            }

            return !string.IsNullOrEmpty(releaseSha) &&
                   !string.Equals(currentSha, releaseSha, StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildDisplayVersion(Version releaseVersion, string releaseSha, string fallbackName)
        {
            if (releaseVersion != null && !string.IsNullOrEmpty(releaseSha))
                return $"{releaseVersion}+{releaseSha}";

            if (releaseVersion != null)
                return releaseVersion.ToString();

            if (!string.IsNullOrEmpty(releaseSha))
                return releaseSha;

            return string.IsNullOrWhiteSpace(fallbackName) ? "latest" : fallbackName;
        }

        private void RaiseStateChanged()
        {
            DispatcherHelper.CheckBeginInvokeOnUI(() => StateChanged?.Invoke(this, EventArgs.Empty));
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(10)
            };
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Meridian-OpenVK-UWP", "7.2"));
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            return client;
        }
    }
}
