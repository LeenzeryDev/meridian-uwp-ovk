using Jupiter.Utils.Helpers;
using Meridian.Interfaces;
using Meridian.Services.Discovery;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.Core;
using Windows.Storage;
using Windows.Storage.AccessCache;

namespace Meridian.Services
{
    /// <summary>
    /// Manages offline playback index of downloaded tracks using an O(1) append-only NDJSON journal
    /// (offlineDownloads.jsonl) + in-memory O(1) dictionary, plus a small rolling next-track preload cache.
    /// </summary>
    public class OfflineAudioService
    {
        private const string JournalFileName = "offlineDownloads.jsonl";
        private const string LegacyJsonFileName = "offlineDownloads.json";
        private const string PreloadFolderName = "Preload";
        private const int MaxPreloadedFiles = 2;

        private static readonly HttpClient PreloadHttpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(45)
        };

        private readonly SemaphoreSlim _indexLock = new SemaphoreSlim(1, 1);
        private readonly object _preloadLock = new object();

        private Dictionary<string, string> _offlineIndex;
        private int _journalLineCount;
        private readonly Dictionary<string, string> _preloadedFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> _preloadOrder = new Queue<string>();
        private string _activePreloadKey;

        public static string GetTrackKey(IAudio track)
        {
            if (track == null)
                return null;

            if (!string.IsNullOrWhiteSpace(track.OwnerId) && !string.IsNullOrWhiteSpace(track.Id))
                return $"id:{track.OwnerId}_{track.Id}";

            if (!string.IsNullOrWhiteSpace(track.Id))
                return $"id:{track.Id}";

            return GetMetaKey(track);
        }

        public static string GetMetaKey(IAudio track)
        {
            if (track == null)
                return null;

            var artist = (track.Artist ?? string.Empty).Trim().ToLowerInvariant();
            var title = (track.Title ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(artist) && string.IsNullOrEmpty(title))
                return null;

            return $"meta:{artist}|{title}";
        }

        public string RegisterFolderForBatch(StorageFolder folder)
        {
            if (folder == null)
                return null;

            try
            {
                return StorageApplicationPermissions.FutureAccessList.Add(folder);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "OfflineAudioService.RegisterFolderForBatch failed");
                return null;
            }
        }

        public async Task RegisterDownloadedFileAsync(IAudio track, StorageFile file, string folderToken = null)
        {
            if (track == null || file == null)
                return;

            try
            {
                string descriptor;
                if (!string.IsNullOrEmpty(folderToken))
                {
                    descriptor = $"folder:{folderToken}|{file.Name}";
                }
                else
                {
                    var fal = StorageApplicationPermissions.FutureAccessList;
                    if (fal.Entries.Count >= 900)
                    {
                        try
                        {
                            fal.Remove(fal.Entries[0].Token);
                        }
                        catch
                        {
                        }
                    }

                    var token = fal.Add(file);
                    descriptor = $"file:{token}";
                }

                await _indexLock.WaitAsync();
                try
                {
                    await EnsureIndexLoadedLockedAsync();

                    var idKey = GetTrackKey(track);
                    var metaKey = GetMetaKey(track);

                    if (!string.IsNullOrEmpty(idKey))
                        _offlineIndex[idKey] = descriptor;
                    if (!string.IsNullOrEmpty(metaKey))
                        _offlineIndex[metaKey] = descriptor;

                    // O(1) single-line append — avoids rewriting the entire index during 1000+ track batch downloads
                    await AppendJournalEntryLockedAsync(idKey, metaKey, descriptor);

                    if (NeedsCompactionLocked())
                        await CompactJournalLockedAsync();
                }
                finally
                {
                    _indexLock.Release();
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "OfflineAudioService.RegisterDownloadedFileAsync failed");
            }
        }

        public async Task<StorageFile> TryGetOfflineFileAsync(IAudio track)
        {
            if (track == null)
                return null;

            var candidateKeys = new List<string>();
            var idKey = GetTrackKey(track);
            var metaKey = GetMetaKey(track);
            if (!string.IsNullOrEmpty(idKey))
                candidateKeys.Add(idKey);
            if (!string.IsNullOrEmpty(metaKey))
                candidateKeys.Add(metaKey);

            if (candidateKeys.Count == 0)
                return null;

            string descriptor = null;
            string matchedKey = null;

            await _indexLock.WaitAsync();
            try
            {
                await EnsureIndexLoadedLockedAsync();

                foreach (var key in candidateKeys)
                {
                    if (_offlineIndex.TryGetValue(key, out descriptor) && !string.IsNullOrWhiteSpace(descriptor))
                    {
                        matchedKey = key;
                        break;
                    }
                }
            }
            finally
            {
                _indexLock.Release();
            }

            if (string.IsNullOrWhiteSpace(descriptor))
                return null;

            var file = await ResolveDescriptorToFileAsync(descriptor);
            if (file != null)
            {
                try
                {
                    var props = await file.GetBasicPropertiesAsync();
                    if (props.Size > 0)
                        return file;
                }
                catch
                {
                }
            }

            // Append tombstone entry for deleted/moved file (O(1))
            if (!string.IsNullOrEmpty(matchedKey))
            {
                await _indexLock.WaitAsync();
                try
                {
                    if (_offlineIndex != null && _offlineIndex.Remove(matchedKey))
                    {
                        await AppendJournalEntryLockedAsync(matchedKey, null, null);
                        if (NeedsCompactionLocked())
                            await CompactJournalLockedAsync();
                    }
                }
                finally
                {
                    _indexLock.Release();
                }
            }

            return null;
        }

        public async Task<StorageFile> TryGetPreloadedFileAsync(IAudio track)
        {
            if (track == null)
                return null;

            string fileName = null;
            var idKey = GetTrackKey(track);
            var metaKey = GetMetaKey(track);

            lock (_preloadLock)
            {
                if (!string.IsNullOrEmpty(idKey) && _preloadedFiles.TryGetValue(idKey, out fileName))
                {
                }
                else if (!string.IsNullOrEmpty(metaKey) && _preloadedFiles.TryGetValue(metaKey, out fileName))
                {
                }
            }

            if (string.IsNullOrWhiteSpace(fileName))
                return null;

            try
            {
                var folder = await ApplicationData.Current.TemporaryFolder.TryGetItemAsync(PreloadFolderName) as StorageFolder;
                if (folder == null)
                    return null;

                var file = await folder.TryGetItemAsync(fileName) as StorageFile;
                if (file != null)
                {
                    var props = await file.GetBasicPropertiesAsync();
                    if (props.Size > 0)
                        return file;
                }
            }
            catch
            {
            }

            return null;
        }

        public async Task PreloadTrackAsync(IAudio track, CancellationToken token)
        {
            if (track == null)
                return;

            var offline = await TryGetOfflineFileAsync(track);
            if (offline != null)
                return;

            var existingPreload = await TryGetPreloadedFileAsync(track);
            if (existingPreload != null)
                return;

            var key = GetTrackKey(track);
            if (string.IsNullOrEmpty(key))
                return;

            lock (_preloadLock)
            {
                if (string.Equals(_activePreloadKey, key, StringComparison.OrdinalIgnoreCase))
                    return;
                _activePreloadKey = key;
            }

            try
            {
                if (track.Source == null)
                {
                    var resolved = await Ioc.Resolve<MusicResolveService>().ResolveTrack(track.Title, track.Artist, track.Duration, token);
                    if (resolved?.Source != null)
                    {
                        track.Source = resolved.Source;
                        if (string.IsNullOrEmpty(track.Id))
                            track.Id = resolved.Id;
                        if (string.IsNullOrEmpty(track.OwnerId))
                            track.OwnerId = resolved.OwnerId;
                        if (track.AlbumCover == null)
                            track.AlbumCover = resolved.AlbumCover;
                    }
                }

                // Warm artwork cache in background (non-UI thread safe)
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Ioc.Resolve<ImageService>().WarmTrackCoverCacheAsync(track, token);
                    }
                    catch
                    {
                    }
                });

                if (track.Source == null || token.IsCancellationRequested)
                    return;

                if (track.Source.Scheme != "http" && track.Source.Scheme != "https")
                    return;

                var preloadFolder = await ApplicationData.Current.TemporaryFolder.CreateFolderAsync(PreloadFolderName, CreationCollisionOption.OpenIfExists);
                var ext = GetSafeExtension(track.Source);
                var targetFileName = ComputeMd5Hex(key) + ext;
                var partFileName = targetFileName + ".part";

                var partFile = await preloadFolder.CreateFileAsync(partFileName, CreationCollisionOption.ReplaceExisting);

                using (var request = new HttpRequestMessage(HttpMethod.Get, track.Source))
                using (var response = await PreloadHttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        await TryDeleteFileAsync(partFile);
                        return;
                    }

                    using (var input = await response.Content.ReadAsStreamAsync())
                    using (var output = await partFile.OpenStreamForWriteAsync())
                    {
                        output.SetLength(0);
                        var buffer = new byte[65536];
                        int read;
                        while ((read = await input.ReadAsync(buffer, 0, buffer.Length, token)) > 0)
                        {
                            await output.WriteAsync(buffer, 0, read, token);
                        }

                        await output.FlushAsync(token);
                    }
                }

                if (token.IsCancellationRequested)
                {
                    await TryDeleteFileAsync(partFile);
                    return;
                }

                await partFile.RenameAsync(targetFileName, NameCollisionOption.ReplaceExisting);

                var filesToDelete = new List<string>();
                var metaKey = GetMetaKey(track);

                lock (_preloadLock)
                {
                    _preloadedFiles[key] = targetFileName;
                    if (!string.IsNullOrEmpty(metaKey))
                        _preloadedFiles[metaKey] = targetFileName;

                    _preloadOrder.Enqueue(key);
                    while (_preloadOrder.Count > MaxPreloadedFiles)
                    {
                        var oldestKey = _preloadOrder.Dequeue();
                        if (_preloadedFiles.TryGetValue(oldestKey, out var oldFileName))
                        {
                            _preloadedFiles.Remove(oldestKey);
                            var aliases = _preloadedFiles
                                .Where(kv => string.Equals(kv.Value, oldFileName, StringComparison.OrdinalIgnoreCase))
                                .Select(kv => kv.Key)
                                .ToList();
                            foreach (var alias in aliases)
                                _preloadedFiles.Remove(alias);

                            if (!string.Equals(oldFileName, targetFileName, StringComparison.OrdinalIgnoreCase))
                                filesToDelete.Add(oldFileName);
                        }
                    }
                }

                foreach (var oldName in filesToDelete)
                {
                    try
                    {
                        var oldItem = await preloadFolder.TryGetItemAsync(oldName) as StorageFile;
                        if (oldItem != null)
                            await oldItem.DeleteAsync();
                    }
                    catch
                    {
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "OfflineAudioService.PreloadTrackAsync failed");
            }
            finally
            {
                lock (_preloadLock)
                {
                    if (string.Equals(_activePreloadKey, key, StringComparison.OrdinalIgnoreCase))
                        _activePreloadKey = null;
                }
            }
        }

        private static async Task<StorageFile> ResolveDescriptorToFileAsync(string descriptor)
        {
            try
            {
                if (descriptor.StartsWith("file:", StringComparison.Ordinal))
                {
                    var token = descriptor.Substring("file:".Length);
                    if (StorageApplicationPermissions.FutureAccessList.ContainsItem(token))
                        return await StorageApplicationPermissions.FutureAccessList.GetFileAsync(token);
                }
                else if (descriptor.StartsWith("folder:", StringComparison.Ordinal))
                {
                    var rest = descriptor.Substring("folder:".Length);
                    var sep = rest.IndexOf('|');
                    if (sep > 0 && sep + 1 < rest.Length)
                    {
                        var folderToken = rest.Substring(0, sep);
                        var fileName = rest.Substring(sep + 1);
                        if (StorageApplicationPermissions.FutureAccessList.ContainsItem(folderToken))
                        {
                            var folder = await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(folderToken);
                            return await folder.TryGetItemAsync(fileName) as StorageFile;
                        }
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private async Task EnsureIndexLoadedLockedAsync()
        {
            if (_offlineIndex != null)
                return;

            _offlineIndex = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _journalLineCount = 0;

            try
            {
                var localFolder = ApplicationData.Current.LocalFolder;

                // One-time migration from legacy JSON map if present
                var legacyFile = await localFolder.TryGetItemAsync(LegacyJsonFileName) as StorageFile;
                if (legacyFile != null)
                {
                    try
                    {
                        var legacyJson = await FileIO.ReadTextAsync(legacyFile);
                        if (!string.IsNullOrWhiteSpace(legacyJson))
                        {
                            var parsed = JsonConvert.DeserializeObject<Dictionary<string, string>>(legacyJson);
                            if (parsed != null)
                            {
                                foreach (var kv in parsed)
                                {
                                    if (!string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
                                        _offlineIndex[kv.Key] = kv.Value;
                                }
                            }
                        }

                        await CompactJournalLockedAsync();
                        await legacyFile.DeleteAsync();
                        return;
                    }
                    catch
                    {
                    }
                }

                var journalFile = await localFolder.TryGetItemAsync(JournalFileName) as StorageFile;
                if (journalFile == null)
                    return;

                using (var stream = await journalFile.OpenStreamForReadAsync())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string line;
                    while ((line = await reader.ReadLineAsync()) != null)
                    {
                        if (string.IsNullOrWhiteSpace(line))
                            continue;

                        _journalLineCount++;
                        try
                        {
                            var obj = JObject.Parse(line);
                            var k = obj["k"]?.ToString();
                            var m = obj["m"]?.ToString();
                            var d = obj["d"]?.ToString();

                            if (string.IsNullOrEmpty(d))
                            {
                                if (!string.IsNullOrEmpty(k))
                                    _offlineIndex.Remove(k);
                                if (!string.IsNullOrEmpty(m))
                                    _offlineIndex.Remove(m);
                            }
                            else
                            {
                                if (!string.IsNullOrEmpty(k))
                                    _offlineIndex[k] = d;
                                if (!string.IsNullOrEmpty(m))
                                    _offlineIndex[m] = d;
                            }
                        }
                        catch
                        {
                            // Skip any corrupted trailing line safely
                        }
                    }
                }

                if (NeedsCompactionLocked())
                    await CompactJournalLockedAsync();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "OfflineAudioService failed to load journal");
            }
        }

        private async Task AppendJournalEntryLockedAsync(string idKey, string metaKey, string descriptor)
        {
            try
            {
                var entry = new JObject();
                if (!string.IsNullOrEmpty(idKey))
                    entry["k"] = idKey;
                if (!string.IsNullOrEmpty(metaKey))
                    entry["m"] = metaKey;
                if (!string.IsNullOrEmpty(descriptor))
                    entry["d"] = descriptor;

                var line = entry.ToString(Formatting.None) + "\n";
                var journalFile = await ApplicationData.Current.LocalFolder.CreateFileAsync(JournalFileName, CreationCollisionOption.OpenIfExists);
                await FileIO.AppendTextAsync(journalFile, line);
                _journalLineCount++;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "OfflineAudioService failed to append journal entry");
            }
        }

        private bool NeedsCompactionLocked()
        {
            // Compact only when journal has >200 lines AND >35% redundant/deleted entries
            return _journalLineCount > 200 && _journalLineCount > (int)(_offlineIndex.Count * 1.35);
        }

        private async Task CompactJournalLockedAsync()
        {
            try
            {
                var sb = new StringBuilder(_offlineIndex.Count * 96);
                foreach (var kv in _offlineIndex)
                {
                    var obj = new JObject
                    {
                        ["k"] = kv.Key,
                        ["d"] = kv.Value
                    };
                    sb.AppendLine(obj.ToString(Formatting.None));
                }

                var tempFile = await ApplicationData.Current.LocalFolder.CreateFileAsync(JournalFileName + ".tmp", CreationCollisionOption.ReplaceExisting);
                await FileIO.WriteTextAsync(tempFile, sb.ToString());
                await tempFile.RenameAsync(JournalFileName, NameCollisionOption.ReplaceExisting);
                _journalLineCount = _offlineIndex.Count;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "OfflineAudioService failed to compact journal");
            }
        }

        private static string GetSafeExtension(Uri uri)
        {
            try
            {
                var ext = Path.GetExtension(uri.AbsolutePath);
                if (!string.IsNullOrWhiteSpace(ext) &&
                    (ext.Equals(".mp3", StringComparison.OrdinalIgnoreCase) ||
                     ext.Equals(".m4a", StringComparison.OrdinalIgnoreCase) ||
                     ext.Equals(".ogg", StringComparison.OrdinalIgnoreCase) ||
                     ext.Equals(".flac", StringComparison.OrdinalIgnoreCase) ||
                     ext.Equals(".wav", StringComparison.OrdinalIgnoreCase)))
                {
                    return ext.ToLowerInvariant();
                }
            }
            catch
            {
            }

            return ".mp3";
        }

        private static string ComputeMd5Hex(string input)
        {
            var alg = HashAlgorithmProvider.OpenAlgorithm(HashAlgorithmNames.Md5);
            var buff = CryptographicBuffer.ConvertStringToBinary(input, BinaryStringEncoding.Utf8);
            var hashed = alg.HashData(buff);
            return CryptographicBuffer.EncodeToHexString(hashed);
        }

        private static async Task TryDeleteFileAsync(StorageFile file)
        {
            if (file == null)
                return;

            try
            {
                await file.DeleteAsync();
            }
            catch
            {
            }
        }
    }
}
