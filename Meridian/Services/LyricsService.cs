using Meridian.Interfaces;
using Meridian.Model;
using Meridian.Services.VK;
using Meridian.Utils.Helpers;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Meridian.Services
{
    /// <summary>
    /// Fetches synchronized LRC & plain lyrics from LRCLIB with automatic OpenVK lyrics fallback.
    /// </summary>
    public class LyricsService
    {
        private const string LrcLibBaseUrl = "https://lrclib.net/api";

        private static readonly HttpClient HttpClient = CreateHttpClient();
        private static readonly Regex NoiseParensRegex = new Regex(@"\s*[\(\[](?:feat\.?|ft\.?|official\s+.*|audio|video|lyrics?|hd|hq|remaster(?:ed)?|explicit|clean|prod\.?.*|original\s+mix)[^\)\]]*[\)\]]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex FeatSuffixRegex = new Regex(@"\s+(?:feat\.?|ft\.?)\s+.+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex MultiSpaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

        private readonly ConcurrentDictionary<string, LyricsResult> _cache = new ConcurrentDictionary<string, LyricsResult>(StringComparer.OrdinalIgnoreCase);
        private readonly VkTracksService _tracksService;

        public LyricsService(VkTracksService tracksService)
        {
            _tracksService = tracksService;
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(10)
            };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Meridian-OpenVK-UWP/7.2 (https://github.com/LeenzeryDev/meridian-uwp-ovk)");
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return client;
        }

        public async Task<LyricsResult> GetLyricsAsync(IAudio track, CancellationToken token = default(CancellationToken), bool bypassCache = false)
        {
            if (track == null)
                return new LyricsResult();

            var cacheKey = BuildCacheKey(track);
            if (!bypassCache && !string.IsNullOrEmpty(cacheKey) && _cache.TryGetValue(cacheKey, out var cached))
                return CloneForView(cached);

            var artist = (track.Artist ?? string.Empty).Trim();
            var title = (track.Title ?? string.Empty).Trim();
            int durationSec = track.Duration > TimeSpan.Zero ? (int)Math.Round(track.Duration.TotalSeconds) : 0;

            LyricsResult result = null;

            if (!string.IsNullOrEmpty(artist) && !string.IsNullOrEmpty(title))
            {
                result = await TryLrcLibExactAsync(artist, title, durationSec, token);
            }

            if (result == null || !result.IsSynced)
            {
                var cleanArtist = CleanQueryPart(artist);
                var cleanTitle = CleanQueryPart(title);

                if (!string.IsNullOrEmpty(cleanArtist) && !string.IsNullOrEmpty(cleanTitle) &&
                    (!string.Equals(cleanArtist, artist, StringComparison.OrdinalIgnoreCase) ||
                     !string.Equals(cleanTitle, title, StringComparison.OrdinalIgnoreCase)))
                {
                    var cleanExact = await TryLrcLibExactAsync(cleanArtist, cleanTitle, durationSec, token);
                    if (IsBetterCandidate(cleanExact, result))
                        result = cleanExact;
                }

                if (result == null || !result.IsSynced)
                {
                    var searchQuery = (cleanArtist + " " + cleanTitle).Trim();
                    if (!string.IsNullOrEmpty(searchQuery))
                    {
                        var searched = await TryLrcLibSearchAsync(searchQuery, cleanArtist, cleanTitle, durationSec, token);
                        if (IsBetterCandidate(searched, result))
                            result = searched;
                    }
                }
            }

            if ((result == null || (!result.HasLyrics && !result.IsInstrumental)) &&
                track is AudioVk audioVk && audioVk.LyricsId != 0)
            {
                try
                {
                    var ovkLyrics = await _tracksService.GetTrackLyrics(audioVk.LyricsId);
                    if (!string.IsNullOrWhiteSpace(ovkLyrics))
                    {
                        var parsedOvk = LrcParser.Parse(ovkLyrics);
                        result = new LyricsResult
                        {
                            SyncedLines = parsedOvk,
                            PlainLyrics = ovkLyrics.Trim(),
                            SourceName = "OpenVK"
                        };
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "LyricsService OpenVK fallback failed");
                }
            }

            result = result ?? new LyricsResult();

            if (!string.IsNullOrEmpty(cacheKey) && (result.HasLyrics || result.IsInstrumental))
                _cache[cacheKey] = result;

            return CloneForView(result);
        }

        private static async Task<LyricsResult> TryLrcLibExactAsync(string artist, string title, int durationSec, CancellationToken token)
        {
            try
            {
                var url = $"{LrcLibBaseUrl}/get?artist_name={Uri.EscapeDataString(artist)}&track_name={Uri.EscapeDataString(title)}";
                if (durationSec > 0)
                    url += "&duration=" + durationSec;

                using (var response = await HttpClient.GetAsync(url, token))
                {
                    if (response.StatusCode == HttpStatusCode.NotFound || !response.IsSuccessStatusCode)
                        return null;

                    var json = await response.Content.ReadAsStringAsync();
                    var obj = JObject.Parse(json);
                    return ParseLrcLibObject(obj);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return null;
            }
        }

        private static async Task<LyricsResult> TryLrcLibSearchAsync(string query, string targetArtist, string targetTitle, int durationSec, CancellationToken token)
        {
            try
            {
                var url = $"{LrcLibBaseUrl}/search?q={Uri.EscapeDataString(query)}";
                using (var response = await HttpClient.GetAsync(url, token))
                {
                    if (!response.IsSuccessStatusCode)
                        return null;

                    var json = await response.Content.ReadAsStringAsync();
                    var arr = JArray.Parse(json);
                    if (arr.Count == 0)
                        return null;

                    JObject best = null;
                    double bestScore = double.MinValue;

                    foreach (var item in arr.OfType<JObject>())
                    {
                        var synced = item["syncedLyrics"]?.ToString();
                        var plain = item["plainLyrics"]?.ToString();
                        var instrumental = item["instrumental"]?.Value<bool>() ?? false;

                        if (string.IsNullOrWhiteSpace(synced) && string.IsNullOrWhiteSpace(plain) && !instrumental)
                            continue;

                        double score = 0;
                        if (!string.IsNullOrWhiteSpace(synced))
                            score += 100;
                        else if (!string.IsNullOrWhiteSpace(plain))
                            score += 30;

                        var itemTitle = CleanQueryPart(item["trackName"]?.ToString() ?? string.Empty);
                        var itemArtist = CleanQueryPart(item["artistName"]?.ToString() ?? string.Empty);

                        if (string.Equals(itemTitle, targetTitle, StringComparison.OrdinalIgnoreCase))
                            score += 40;
                        else if (itemTitle.IndexOf(targetTitle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 targetTitle.IndexOf(itemTitle, StringComparison.OrdinalIgnoreCase) >= 0)
                            score += 20;

                        if (string.Equals(itemArtist, targetArtist, StringComparison.OrdinalIgnoreCase))
                            score += 35;
                        else if (itemArtist.IndexOf(targetArtist, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 targetArtist.IndexOf(itemArtist, StringComparison.OrdinalIgnoreCase) >= 0)
                            score += 15;

                        if (durationSec > 0 && item["duration"] != null)
                        {
                            var itemDur = item["duration"].Value<double>();
                            var diff = Math.Abs(itemDur - durationSec);
                            if (diff <= 3)
                                score += 30;
                            else if (diff <= 8)
                                score += 15;
                            else if (diff > 25)
                                score -= 40;
                        }

                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = item;
                        }
                    }

                    return best != null ? ParseLrcLibObject(best) : null;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return null;
            }
        }

        private static LyricsResult ParseLrcLibObject(JObject obj)
        {
            if (obj == null)
                return null;

            var syncedRaw = obj["syncedLyrics"]?.ToString();
            var plainRaw = obj["plainLyrics"]?.ToString();
            var instrumental = obj["instrumental"]?.Value<bool>() ?? false;

            var parsedLines = LrcParser.Parse(syncedRaw);
            var plain = !string.IsNullOrWhiteSpace(plainRaw) ? plainRaw.Trim() : null;

            if (parsedLines.Count == 0 && string.IsNullOrWhiteSpace(plain) && !instrumental)
                return null;

            return new LyricsResult
            {
                SyncedLines = parsedLines,
                PlainLyrics = plain,
                IsInstrumental = instrumental && parsedLines.Count == 0 && string.IsNullOrWhiteSpace(plain),
                SourceName = "LRCLIB"
            };
        }

        private static bool IsBetterCandidate(LyricsResult candidate, LyricsResult current)
        {
            if (candidate == null)
                return false;
            if (current == null)
                return candidate.HasLyrics || candidate.IsInstrumental;
            if (candidate.IsSynced && !current.IsSynced)
                return true;
            if (!current.HasLyrics && candidate.HasLyrics)
                return true;
            return false;
        }

        private static LyricsResult CloneForView(LyricsResult source)
        {
            if (source == null)
                return new LyricsResult();

            return new LyricsResult
            {
                PlainLyrics = source.PlainLyrics,
                IsInstrumental = source.IsInstrumental,
                SourceName = source.SourceName,
                SyncedLines = source.SyncedLines != null
                    ? source.SyncedLines.Select(l => new LyricLine
                    {
                        Timestamp = l.Timestamp,
                        Text = l.Text
                    }).ToList()
                    : new List<LyricLine>()
            };
        }

        private static string BuildCacheKey(IAudio track)
        {
            var artist = (track.Artist ?? string.Empty).Trim().ToLowerInvariant();
            var title = (track.Title ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(artist) && string.IsNullOrEmpty(title))
                return null;

            return artist + "|" + title;
        }

        private static string CleanQueryPart(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            var cleaned = NoiseParensRegex.Replace(text, string.Empty);
            cleaned = FeatSuffixRegex.Replace(cleaned, string.Empty);
            cleaned = MultiSpaceRegex.Replace(cleaned, " ").Trim(' ', '-', '–', '—');
            return cleaned;
        }
    }
}
