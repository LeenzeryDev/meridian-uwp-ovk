using GalaSoft.MvvmLight.Threading;
using Jupiter.Utils.Helpers;
using Meridian.Interfaces;
using Meridian.Model;
using Meridian.Services.Discovery;
using Meridian.Services.VK;
using Meridian.Utils.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Meridian.Services
{
    public class DownloadService
    {
        private static readonly HttpClient SharedHttpClient = CreateHttpClient();
        private static readonly string[] KnownAudioExtensions = { ".mp3", ".ogg", ".flac", ".m4a", ".wav", ".aac", ".opus" };

        private readonly VkTracksService _tracksService;
        private readonly MusicResolveService _resolveService;
        private readonly ImageService _imageService;
        private readonly OfflineAudioService _offlineAudioService;
        private CancellationTokenSource _downloadCts;
        private int _statusVersion;

        public event EventHandler StateChanged;

        public bool IsBannerVisible { get; private set; }

        public bool IsDownloading { get; private set; }

        public bool IsIndeterminate { get; private set; }

        public double Progress { get; private set; }

        public string StatusText { get; private set; }

        public DownloadService(
            VkTracksService tracksService,
            MusicResolveService resolveService,
            ImageService imageService,
            OfflineAudioService offlineAudioService)
        {
            _tracksService = tracksService;
            _resolveService = resolveService;
            _imageService = imageService;
            _offlineAudioService = offlineAudioService;
        }

        public void Cancel()
        {
            _downloadCts?.Cancel();
        }

        public async Task<bool> DownloadTrackAsync(IAudio track)
        {
            if (track == null || IsDownloading)
                return false;

            _downloadCts = new CancellationTokenSource();
            var token = _downloadCts.Token;

            try
            {
                var resolved = await EnsureTrackSourceAsync(track, token);
                if (resolved?.Source == null)
                {
                    ShowTransientStatus(Resources.GetStringByKey("Download_Failed"));
                    return false;
                }

                var extension = GetAudioExtension(resolved.Source);
                var baseName = BuildTrackFileName(track);
                var targetFile = await ResolveSingleTargetFileAsync(baseName, extension);
                if (targetFile == null)
                    return false;

                var label = BuildDisplayName(track);
                UpdateState(true, true, false, 0, string.Format(Resources.GetStringByKey("Download_TrackProgress"), label));

                await DownloadFileAsync(resolved.Source, targetFile, token, fraction =>
                {
                    UpdateState(true, true, false, fraction * 100.0, string.Format(Resources.GetStringByKey("Download_TrackProgress"), label));
                });

                var coverBytes = await _imageService.GetTrackCoverBytesAsync(track, token);
                await Id3TagWriter.ApplyTagsAsync(targetFile, track, albumTitle: null, trackNumber: 0, coverBytes: coverBytes, token: token);
                await _offlineAudioService.RegisterDownloadedFileAsync(track, targetFile);

                ShowTransientStatus(string.Format(Resources.GetStringByKey("Download_CompletedSingle"), label));
                return true;
            }
            catch (OperationCanceledException)
            {
                ShowTransientStatus(Resources.GetStringByKey("Download_Cancelled"));
                return false;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "DownloadService.DownloadTrackAsync failed");
                ShowTransientStatus(Resources.GetStringByKey("Download_Failed"));
                return false;
            }
            finally
            {
                CleanupCts();
            }
        }

        public async Task<bool> DownloadPlaylistAsync(PlaylistVk playlist)
        {
            if (playlist == null || IsDownloading)
                return false;

            if (!long.TryParse(playlist.OwnerId, out var ownerId) || !long.TryParse(playlist.Id, out var albumId))
                return false;

            _downloadCts = new CancellationTokenSource();
            var token = _downloadCts.Token;

            UpdateState(true, true, true, 0, Resources.GetStringByKey("Download_LoadingTracks"));

            try
            {
                var tracks = await _tracksService.GetAllTracksAsync(ownerId, albumId, playlist.AccessKey, token);
                if (tracks == null || tracks.Count == 0)
                {
                    ShowTransientStatus(Resources.GetStringByKey("Download_NoTracks"));
                    return false;
                }

                Uri playlistCoverUri = null;
                if (!string.IsNullOrWhiteSpace(playlist.Image) &&
                    Uri.TryCreate(playlist.Image, UriKind.Absolute, out var parsedCover) &&
                    (parsedCover.Scheme == "http" || parsedCover.Scheme == "https"))
                {
                    playlistCoverUri = parsedCover;
                }

                return await DownloadTracksInternalAsync(tracks, playlist.Title, token, playlist.Title, playlistCoverUri);
            }
            catch (OperationCanceledException)
            {
                ShowTransientStatus(Resources.GetStringByKey("Download_Cancelled"));
                return false;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "DownloadService.DownloadPlaylistAsync failed");
                ShowTransientStatus(Resources.GetStringByKey("Download_Failed"));
                return false;
            }
            finally
            {
                CleanupCts();
            }
        }

        public async Task<bool> DownloadAllMyTracksAsync()
        {
            if (IsDownloading)
                return false;

            _downloadCts = new CancellationTokenSource();
            var token = _downloadCts.Token;

            UpdateState(true, true, true, 0, Resources.GetStringByKey("Download_LoadingTracks"));

            try
            {
                var tracks = await _tracksService.GetAllTracksAsync(cancellationToken: token);
                if (tracks == null || tracks.Count == 0)
                {
                    ShowTransientStatus(Resources.GetStringByKey("Download_NoTracks"));
                    return false;
                }

                return await DownloadTracksInternalAsync(tracks, Resources.GetStringByKey("PageHeader_MyMusic"), token);
            }
            catch (OperationCanceledException)
            {
                ShowTransientStatus(Resources.GetStringByKey("Download_Cancelled"));
                return false;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "DownloadService.DownloadAllMyTracksAsync failed");
                ShowTransientStatus(Resources.GetStringByKey("Download_Failed"));
                return false;
            }
            finally
            {
                CleanupCts();
            }
        }

        public async Task<bool> DownloadTracksAsync(IEnumerable<IAudio> tracks, string folderTitle = null)
        {
            if (IsDownloading)
                return false;

            var list = tracks?.Where(t => t != null).ToList();
            if (list == null || list.Count == 0)
            {
                ShowTransientStatus(Resources.GetStringByKey("Download_NoTracks"));
                return false;
            }

            _downloadCts = new CancellationTokenSource();
            var token = _downloadCts.Token;

            try
            {
                return await DownloadTracksInternalAsync(list, folderTitle, token);
            }
            catch (OperationCanceledException)
            {
                ShowTransientStatus(Resources.GetStringByKey("Download_Cancelled"));
                return false;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "DownloadService.DownloadTracksAsync failed");
                ShowTransientStatus(Resources.GetStringByKey("Download_Failed"));
                return false;
            }
            finally
            {
                CleanupCts();
            }
        }

        private async Task<bool> DownloadTracksInternalAsync(List<IAudio> tracks, string folderTitle, CancellationToken token, string albumTag = null, Uri albumCoverUri = null)
        {
            var pickedFolder = await ResolveBatchTargetFolderAsync();
            if (pickedFolder == null)
            {
                UpdateState(false, false, false, 0, null);
                return false;
            }

            StorageFolder targetFolder = pickedFolder;
            if (!string.IsNullOrWhiteSpace(folderTitle))
            {
                var safeFolderName = SanitizeFileName(folderTitle, 80);
                if (!string.IsNullOrWhiteSpace(safeFolderName))
                {
                    targetFolder = await pickedFolder.CreateFolderAsync(safeFolderName, CreationCollisionOption.OpenIfExists);
                }
            }

            var batchFolderToken = _offlineAudioService.RegisterFolderForBatch(targetFolder);

            byte[] sharedAlbumCoverBytes = null;
            if (albumCoverUri != null)
            {
                sharedAlbumCoverBytes = await _imageService.DownloadCoverBytesAsync(albumCoverUri, token);
            }
            else if (!string.IsNullOrWhiteSpace(albumTag))
            {
                var firstCover = tracks.FirstOrDefault(t => t.AlbumCover != null)?.AlbumCover;
                if (firstCover != null)
                    sharedAlbumCoverBytes = await _imageService.DownloadCoverBytesAsync(firstCover, token);
            }

            int total = tracks.Count;
            int downloaded = 0;
            int skipped = 0;
            int failed = 0;
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < total; i++)
            {
                token.ThrowIfCancellationRequested();

                var track = tracks[i];
                var display = BuildDisplayName(track);
                var baseProgress = (i * 100.0) / total;
                UpdateState(true, true, false, baseProgress, string.Format(Resources.GetStringByKey("Download_BatchProgress"), i + 1, total, display));

                try
                {
                    var resolved = await EnsureTrackSourceAsync(track, token);
                    if (resolved?.Source == null)
                    {
                        failed++;
                        continue;
                    }

                    var extension = GetAudioExtension(resolved.Source);
                    var baseName = BuildTrackFileName(track);
                    var fileName = MakeUniqueFileName(baseName, extension, usedNames);

                    var existingItem = await targetFolder.TryGetItemAsync(fileName) as StorageFile;
                    if (existingItem != null)
                    {
                        var props = await existingItem.GetBasicPropertiesAsync();
                        if (props.Size > 0)
                        {
                            await _offlineAudioService.RegisterDownloadedFileAsync(track, existingItem, batchFolderToken);
                            skipped++;
                            continue;
                        }
                    }

                    var file = await targetFolder.CreateFileAsync(fileName, CreationCollisionOption.ReplaceExisting);
                    int indexSnapshot = i;

                    await DownloadFileAsync(resolved.Source, file, token, fraction =>
                    {
                        var pct = ((indexSnapshot + fraction) * 100.0) / total;
                        UpdateState(true, true, false, pct, string.Format(Resources.GetStringByKey("Download_BatchProgress"), indexSnapshot + 1, total, display));
                    });

                    var coverBytes = sharedAlbumCoverBytes ?? await _imageService.GetTrackCoverBytesAsync(track, token);
                    uint trackNumber = !string.IsNullOrWhiteSpace(albumTag) ? (uint)(i + 1) : 0;
                    await Id3TagWriter.ApplyTagsAsync(file, track, albumTag, trackNumber, coverBytes, token);
                    await _offlineAudioService.RegisterDownloadedFileAsync(track, file, batchFolderToken);

                    downloaded++;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, $"Failed to download track '{display}'");
                    failed++;
                }
            }

            ShowTransientStatus(string.Format(Resources.GetStringByKey("Download_CompletedBatch"), downloaded, skipped, failed));
            return downloaded > 0 || skipped > 0;
        }

        private static async Task<StorageFile> ResolveSingleTargetFileAsync(string baseName, string extension)
        {
            if (DeviceHelper.IsMobile())
            {
                return await CreateMobileTrackFileAsync(baseName, extension);
            }

            try
            {
                var picker = new FileSavePicker
                {
                    SuggestedStartLocation = PickerLocationId.MusicLibrary,
                    SuggestedFileName = baseName
                };
                picker.FileTypeChoices.Add("Audio file", new List<string> { extension });
                if (!string.Equals(extension, ".mp3", StringComparison.OrdinalIgnoreCase))
                    picker.FileTypeChoices.Add("MP3", new List<string> { ".mp3" });

                return await picker.PickSaveFileAsync();
            }
            catch (NotImplementedException)
            {
                return await CreateMobileTrackFileAsync(baseName, extension);
            }
        }

        private static async Task<StorageFolder> ResolveBatchTargetFolderAsync()
        {
            if (DeviceHelper.IsMobile())
            {
                return await GetOrCreateMobileRootFolderAsync();
            }

            try
            {
                var picker = new FolderPicker
                {
                    SuggestedStartLocation = PickerLocationId.MusicLibrary
                };
                picker.FileTypeFilter.Add("*");

                return await picker.PickSingleFolderAsync();
            }
            catch (NotImplementedException)
            {
                return await GetOrCreateMobileRootFolderAsync();
            }
        }

        private static async Task<StorageFile> CreateMobileTrackFileAsync(string baseName, string extension)
        {
            var fileName = baseName + extension;

            try
            {
                var rootFolder = await GetOrCreateMobileRootFolderAsync();
                if (rootFolder != null)
                {
                    return await rootFolder.CreateFileAsync(fileName, CreationCollisionOption.GenerateUniqueName);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to create file in MusicLibrary, falling back to DownloadsFolder");
            }

            return await DownloadsFolder.CreateFileAsync(fileName, CreationCollisionOption.GenerateUniqueName);
        }

        private static async Task<StorageFolder> GetOrCreateMobileRootFolderAsync()
        {
            try
            {
                var musicLibrary = KnownFolders.MusicLibrary;
                if (musicLibrary != null)
                {
                    return await musicLibrary.CreateFolderAsync("Meridian", CreationCollisionOption.OpenIfExists);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "MusicLibrary is unavailable, falling back to DownloadsFolder");
            }

            return await DownloadsFolder.CreateFolderAsync("Meridian", CreationCollisionOption.GenerateUniqueName);
        }

        private async Task<IAudio> EnsureTrackSourceAsync(IAudio track, CancellationToken token)
        {
            if (track.Source != null)
                return track;

            var resolved = await _resolveService.ResolveTrack(track.Title, track.Artist, track.Duration, token);
            if (resolved?.Source != null)
            {
                track.Source = resolved.Source;
                if (string.IsNullOrEmpty(track.Id))
                    track.Id = resolved.Id;
                if (string.IsNullOrEmpty(track.OwnerId))
                    track.OwnerId = resolved.OwnerId;
                return track;
            }

            return null;
        }

        private static async Task DownloadFileAsync(Uri source, StorageFile targetFile, CancellationToken token, Action<double> progressCallback)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, source))
            using (var response = await SharedHttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
            {
                response.EnsureSuccessStatusCode();

                var totalBytes = response.Content.Headers.ContentLength;
                using (var httpStream = await response.Content.ReadAsStreamAsync())
                using (var fileStream = await targetFile.OpenStreamForWriteAsync())
                {
                    fileStream.SetLength(0);
                    var buffer = new byte[81920];
                    long downloaded = 0;
                    int bytesRead;

                    while ((bytesRead = await httpStream.ReadAsync(buffer, 0, buffer.Length, token)) > 0)
                    {
                        await fileStream.WriteAsync(buffer, 0, bytesRead, token);
                        downloaded += bytesRead;

                        if (totalBytes.HasValue && totalBytes.Value > 0)
                        {
                            progressCallback?.Invoke(Math.Min(1.0, (double)downloaded / totalBytes.Value));
                        }
                    }

                    await fileStream.FlushAsync(token);
                }
            }
        }

        private static string GetAudioExtension(Uri source)
        {
            try
            {
                var ext = Path.GetExtension(source.AbsolutePath);
                if (!string.IsNullOrWhiteSpace(ext) && KnownAudioExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                    return ext.ToLowerInvariant();
            }
            catch
            {
            }

            return ".mp3";
        }

        private static string BuildDisplayName(IAudio track)
        {
            var artist = track.Artist?.Trim();
            var title = track.Title?.Trim();

            if (!string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(title))
                return $"{artist} - {title}";

            return !string.IsNullOrWhiteSpace(title) ? title : (!string.IsNullOrWhiteSpace(artist) ? artist : "Audio");
        }

        private static string BuildTrackFileName(IAudio track)
        {
            return SanitizeFileName(BuildDisplayName(track), 140);
        }

        private static string MakeUniqueFileName(string baseName, string extension, HashSet<string> usedNames)
        {
            var candidate = baseName + extension;
            int suffix = 2;

            while (!usedNames.Add(candidate))
            {
                candidate = $"{baseName} ({suffix}){extension}";
                suffix++;
            }

            return candidate;
        }

        private static string SanitizeFileName(string name, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Audio";

            var invalid = Path.GetInvalidFileNameChars();
            var chars = name.Trim().Select(c => invalid.Contains(c) || c == '/' || c == '\\' ? '_' : c).ToArray();
            var cleaned = new string(chars).Trim().TrimEnd('.');

            if (string.IsNullOrWhiteSpace(cleaned))
                return "Audio";

            if (cleaned.Length > maxLength)
                cleaned = cleaned.Substring(0, maxLength).Trim().TrimEnd('.');

            return string.IsNullOrWhiteSpace(cleaned) ? "Audio" : cleaned;
        }

        private void UpdateState(bool bannerVisible, bool downloading, bool indeterminate, double progress, string statusText)
        {
            Interlocked.Increment(ref _statusVersion);

            IsBannerVisible = bannerVisible;
            IsDownloading = downloading;
            IsIndeterminate = indeterminate;
            Progress = Math.Max(0, Math.Min(100, progress));
            StatusText = statusText;

            DispatcherHelper.CheckBeginInvokeOnUI(() => StateChanged?.Invoke(this, EventArgs.Empty));
        }

        private void ShowTransientStatus(string statusText)
        {
            var version = Interlocked.Increment(ref _statusVersion);

            IsBannerVisible = true;
            IsDownloading = false;
            IsIndeterminate = false;
            Progress = 100;
            StatusText = statusText;

            DispatcherHelper.CheckBeginInvokeOnUI(() => StateChanged?.Invoke(this, EventArgs.Empty));

            _ = Task.Run(async () =>
            {
                await Task.Delay(3500);
                if (Volatile.Read(ref _statusVersion) == version)
                {
                    IsBannerVisible = false;
                    StatusText = null;
                    Progress = 0;
                    DispatcherHelper.CheckBeginInvokeOnUI(() => StateChanged?.Invoke(this, EventArgs.Empty));
                }
            });
        }

        private void CleanupCts()
        {
            if (_downloadCts != null)
            {
                _downloadCts.Dispose();
                _downloadCts = null;
            }
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(10)
            };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Meridian-OpenVK/7.1");
            return client;
        }
    }
}
