using DeezerLib;
using GalaSoft.MvvmLight.Ioc;
using Meridian.Utils.Helpers;
using OpenVkNetApi;
using OpenVkNetApi.Models.RequestParameters.Audio;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;

namespace Meridian.Services.Images
{
    public class OpenVkImageResolver : IImageResolver
    {
        private readonly Deezer _deezer;
        private readonly ConcurrentDictionary<string, Uri> _artistCache = new ConcurrentDictionary<string, Uri>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, Uri> _albumCoverCache = new ConcurrentDictionary<string, Uri>(StringComparer.OrdinalIgnoreCase);

        private OpenVkApi OpenVkApi => SimpleIoc.Default.IsRegistered<OpenVkApi>()
            ? SimpleIoc.Default.GetInstance<OpenVkApi>()
            : null;

        public OpenVkImageResolver()
        {
            _deezer = Ioc.Resolve<Deezer>();
        }

        public async Task<Uri> GetAlbumCover(string artist, string title)
        {
            if (string.IsNullOrWhiteSpace(artist) && string.IsNullOrWhiteSpace(title))
                return null;

            var cacheKey = $"{artist?.Trim()}|{title?.Trim()}";
            if (_albumCoverCache.TryGetValue(cacheKey, out var cached))
                return cached;

            Uri resolved = null;

            // 1. Try Deezer public API (free, fast, HD cover art)
            try
            {
                var query = string.IsNullOrWhiteSpace(artist)
                    ? title.Trim()
                    : $"{artist.Trim()} {title?.Trim()}".Trim();

                var deezerTracks = await _deezer.SearchTracks(query, limit: 8).ConfigureAwait(false);
                var best = deezerTracks?.FirstOrDefault(t =>
                    t?.Album != null &&
                    !string.IsNullOrWhiteSpace(t.Album.CoverXl ?? t.Album.CoverBig ?? t.Album.CoverMedium ?? t.Album.Cover) &&
                    (string.IsNullOrWhiteSpace(artist) || (t.Artist?.Name != null && t.Artist.Name.IndexOf(artist.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)))
                    ?? deezerTracks?.FirstOrDefault(t =>
                        t?.Album != null &&
                        !string.IsNullOrWhiteSpace(t.Album.CoverXl ?? t.Album.CoverBig ?? t.Album.CoverMedium ?? t.Album.Cover));

                var deezerUrl = best?.Album?.CoverXl
                    ?? best?.Album?.CoverBig
                    ?? best?.Album?.CoverMedium
                    ?? best?.Album?.Cover;

                if (!string.IsNullOrWhiteSpace(deezerUrl) && Uri.TryCreate(deezerUrl, UriKind.Absolute, out var deezerUri))
                    resolved = deezerUri;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "OpenVkImageResolver Deezer track cover lookup failed");
            }

            // 2. Fallback to OpenVK audio/album search
            if (resolved == null && OpenVkApi != null)
            {
                try
                {
                    var query = $"{artist} {title}".Trim();
                    var search = await OpenVkApi.Audio.SearchAsync(new AudioSearchParams
                    {
                        Query = query,
                        Count = 10
                    }).ConfigureAwait(false);

                    var cover = search?.Items?
                        .Select(a => a.Album?.Thumb?.Photo600 ?? a.Album?.Thumb?.Photo300 ?? a.Album?.Thumb?.Photo135 ?? a.Album?.CoverUrl)
                        .FirstOrDefault(u => !string.IsNullOrWhiteSpace(u));

                    resolved = OpenVkUrlHelper.ResolveAbsoluteUri(OpenVkApi, cover);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "OpenVkImageResolver OpenVK track cover lookup failed");
                }
            }

            _albumCoverCache[cacheKey] = resolved;
            return resolved;
        }

        public async Task<Uri> GetArtistImageUri(string artist, bool big = true)
        {
            if (string.IsNullOrWhiteSpace(artist))
                return null;

            var cleanArtist = artist.Trim();
            var cacheKey = $"{cleanArtist}|{(big ? "big" : "small")}";
            if (_artistCache.TryGetValue(cacheKey, out var cached))
                return cached;

            Uri resolved = null;

            // 1. Try Deezer public API
            try
            {
                var artists = await _deezer.SearchArtists(cleanArtist, limit: 5).ConfigureAwait(false);
                var match = artists?.FirstOrDefault(a =>
                    string.Equals(a?.Name?.Trim(), cleanArtist, StringComparison.OrdinalIgnoreCase))
                    ?? artists?.FirstOrDefault();

                var url = big
                    ? (match?.PictureXl ?? match?.PictureBig ?? match?.PictureMedium ?? match?.Picture)
                    : (match?.PictureBig ?? match?.PictureMedium ?? match?.PictureXl ?? match?.Picture);

                if (!string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url, UriKind.Absolute, out var uri))
                    resolved = uri;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "OpenVkImageResolver Deezer artist image lookup failed");
            }

            // 2. Fallback to OpenVK album search artwork
            if (resolved == null && OpenVkApi != null)
            {
                try
                {
                    var albums = await OpenVkApi.Audio.SearchAlbumsAsync(new AlbumSearchParams
                    {
                        Query = cleanArtist,
                        Limit = 5
                    }).ConfigureAwait(false);

                    var cover = albums?.Items?
                        .Select(a => a.Thumb?.Photo600 ?? a.Thumb?.Photo300 ?? a.Thumb?.Photo135 ?? a.CoverUrl)
                        .FirstOrDefault(u => !string.IsNullOrWhiteSpace(u));

                    resolved = OpenVkUrlHelper.ResolveAbsoluteUri(OpenVkApi, cover);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "OpenVkImageResolver OpenVK artist image lookup failed");
                }
            }

            _artistCache[cacheKey] = resolved;
            return resolved;
        }
    }
}
