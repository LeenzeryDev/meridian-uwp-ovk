using DeezerLib;
using DeezerLib.Data;
using Meridian.Interfaces;
using Meridian.Model;
using Meridian.Model.Discovery;
using Meridian.Services.VK;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Meridian.Services.Discovery
{
    public class DiscoveryService
    {
        private const string OpenVkPrefix = "ovk:";
        private readonly Deezer _deezer;
        private readonly VkTracksService _tracksService;

        public DiscoveryService(Deezer deezer, VkTracksService tracksService)
        {
            _deezer = deezer;
            _tracksService = tracksService;
        }

        public async Task<List<DiscoveryArtist>> SearchArtists(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return new List<DiscoveryArtist>();

            try
            {
                var artists = await _deezer.SearchArtists(query);
                if (artists != null && artists.Count > 0)
                {
                    return artists.Select(ToDiscoveryArtist).ToList();
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "DiscoveryService.SearchArtists Deezer lookup failed, falling back to OpenVK");
            }

            // Fallback to OpenVK track search
            var search = await _tracksService.SearchTracks(query, count: 50);
            if (search.Tracks == null || search.Tracks.Count == 0)
                return new List<DiscoveryArtist>();

            return search.Tracks
                .Where(t => !string.IsNullOrWhiteSpace(t.Artist))
                .GroupBy(t => t.Artist.Trim(), StringComparer.OrdinalIgnoreCase)
                .Take(20)
                .Select(g =>
                {
                    var cover = g.Select(x => x.AlbumCover).FirstOrDefault(u => u != null);
                    return new DiscoveryArtist
                    {
                        Id = OpenVkPrefix + g.Key,
                        Name = g.Key,
                        Image = cover,
                        ImageLarge = cover
                    };
                })
                .ToList();
        }

        public async Task<List<DiscoveryAlbum>> SearchAlbums(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return new List<DiscoveryAlbum>();

            try
            {
                var albums = await _deezer.SearchAlbums(query);
                if (albums != null && albums.Count > 0)
                {
                    return albums.Select(ToDiscoveryAlbum).ToList();
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "DiscoveryService.SearchAlbums Deezer lookup failed, falling back to OpenVK");
            }

            // Fallback to OpenVK album search
            var ovkAlbums = await _tracksService.SearchAlbumsAsync(query, limit: 25);
            if (ovkAlbums == null || ovkAlbums.Count == 0)
                return new List<DiscoveryAlbum>();

            return ovkAlbums.OfType<PlaylistVk>().Select(ToDiscoveryAlbum).ToList();
        }

        public async Task<List<DiscoveryTrack>> GetAlbumTracks(string albumId)
        {
            if (string.IsNullOrWhiteSpace(albumId))
                return new List<DiscoveryTrack>();

            if (albumId.StartsWith(OpenVkPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var parts = albumId.Substring(OpenVkPrefix.Length).Split('_');
                if (parts.Length == 2 && long.TryParse(parts[0], out var ownerId) && long.TryParse(parts[1], out var id))
                {
                    var ovkTracks = await _tracksService.GetAllTracksAsync(userId: ownerId, albumId: id);
                    return ovkTracks?.Select(ToDiscoveryTrack).ToList() ?? new List<DiscoveryTrack>();
                }

                return new List<DiscoveryTrack>();
            }

            try
            {
                var tracks = await _deezer.GetAlbumTracks(albumId);
                if (tracks != null)
                {
                    return tracks.Select(ToDiscoveryTrack).ToList();
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "DiscoveryService.GetAlbumTracks failed");
            }

            return new List<DiscoveryTrack>();
        }

        public async Task<List<DiscoveryTrack>> GetArtistTopTracks(string artistId, int count = 0, int offset = 0)
        {
            if (string.IsNullOrWhiteSpace(artistId))
                return new List<DiscoveryTrack>();

            if (artistId.StartsWith(OpenVkPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var artistName = artistId.Substring(OpenVkPrefix.Length);
                var search = await _tracksService.SearchTracks(artistName, count: count > 0 ? count : 50, offset: offset);
                return search.Tracks?.Select(ToDiscoveryTrack).ToList() ?? new List<DiscoveryTrack>();
            }

            try
            {
                var tracks = await _deezer.GetArtistTopTracks(artistId, limit: count, index: offset);
                if (tracks != null)
                {
                    return tracks.Select(ToDiscoveryTrack).ToList();
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "DiscoveryService.GetArtistTopTracks failed");
            }

            return new List<DiscoveryTrack>();
        }

        public async Task<List<DiscoveryAlbum>> GetArtistAlbums(string artistId)
        {
            if (string.IsNullOrWhiteSpace(artistId))
                return new List<DiscoveryAlbum>();

            if (artistId.StartsWith(OpenVkPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var artistName = artistId.Substring(OpenVkPrefix.Length);
                var ovkAlbums = await _tracksService.SearchAlbumsAsync(artistName, limit: 25);
                return ovkAlbums?.OfType<PlaylistVk>().Select(ToDiscoveryAlbum).ToList() ?? new List<DiscoveryAlbum>();
            }

            try
            {
                var albums = await _deezer.GetArtistAlbums(artistId);
                if (albums != null)
                {
                    return albums.Select(ToDiscoveryAlbum).ToList();
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "DiscoveryService.GetArtistAlbums failed");
            }

            return new List<DiscoveryAlbum>();
        }

        public async Task<List<DiscoveryArtist>> GetArtistRelated(string artistId)
        {
            if (string.IsNullOrWhiteSpace(artistId) || artistId.StartsWith(OpenVkPrefix, StringComparison.OrdinalIgnoreCase))
                return new List<DiscoveryArtist>();

            try
            {
                var artists = await _deezer.GetArtistRelated(artistId);
                if (artists != null)
                {
                    return artists.Select(ToDiscoveryArtist).ToList();
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "DiscoveryService.GetArtistRelated failed");
            }

            return new List<DiscoveryArtist>();
        }

        private DiscoveryArtist ToDiscoveryArtist(DeezerArtist artist)
        {
            var discoveryArtist = new DiscoveryArtist
            {
                Id = artist.Id,
                Name = artist.Name
            };

            if (!string.IsNullOrEmpty(artist.PictureMedium) && Uri.TryCreate(artist.PictureMedium, UriKind.Absolute, out var mediumUri))
                discoveryArtist.Image = mediumUri;

            if (!string.IsNullOrEmpty(artist.PictureXl) && Uri.TryCreate(artist.PictureXl, UriKind.Absolute, out var xlUri))
                discoveryArtist.ImageLarge = xlUri;

            return discoveryArtist;
        }

        private DiscoveryAlbum ToDiscoveryAlbum(DeezerAlbum album)
        {
            var discoveryAlbum = new DiscoveryAlbum
            {
                Id = album.Id,
                Title = album.Title,
                ReleaseDate = album.ReleaseDate,
                TracksCount = album.NumberOfTracks
            };

            if (album.Artist != null)
                discoveryAlbum.Artist = ToDiscoveryArtist(album.Artist);

            if (!string.IsNullOrEmpty(album.CoverMedium) && Uri.TryCreate(album.CoverMedium, UriKind.Absolute, out var mediumUri))
                discoveryAlbum.Cover = mediumUri;

            if (!string.IsNullOrEmpty(album.CoverXl) && Uri.TryCreate(album.CoverXl, UriKind.Absolute, out var xlUri))
                discoveryAlbum.CoverLarge = xlUri;

            return discoveryAlbum;
        }

        private DiscoveryAlbum ToDiscoveryAlbum(PlaylistVk playlist)
        {
            var discoveryAlbum = new DiscoveryAlbum
            {
                Id = $"{OpenVkPrefix}{playlist.OwnerId}_{playlist.Id}",
                Title = playlist.Title,
                TracksCount = playlist.TracksCount
            };

            if (!string.IsNullOrWhiteSpace(playlist.Artist))
            {
                discoveryAlbum.Artist = new DiscoveryArtist
                {
                    Id = OpenVkPrefix + playlist.Artist.Trim(),
                    Name = playlist.Artist.Trim()
                };
            }

            if (!string.IsNullOrWhiteSpace(playlist.Image) && Uri.TryCreate(playlist.Image, UriKind.Absolute, out var coverUri))
            {
                discoveryAlbum.Cover = coverUri;
                discoveryAlbum.CoverLarge = coverUri;
            }

            return discoveryAlbum;
        }

        private DiscoveryTrack ToDiscoveryTrack(DeezerTrack track)
        {
            var discoveryTrack = new DiscoveryTrack
            {
                Id = track.Id,
                Title = track.Title,
                Artist = track.Artist?.Name,
                Duration = TimeSpan.FromSeconds(track.Duration)
            };

            var coverUrl = track.Album?.CoverXl ?? track.Album?.CoverBig ?? track.Album?.CoverMedium;
            if (!string.IsNullOrWhiteSpace(coverUrl) && Uri.TryCreate(coverUrl, UriKind.Absolute, out var coverUri))
                discoveryTrack.AlbumCover = coverUri;

            return discoveryTrack;
        }

        private DiscoveryTrack ToDiscoveryTrack(IAudio track)
        {
            return new DiscoveryTrack
            {
                Id = track.Id,
                OwnerId = track.OwnerId,
                InternalId = track.InternalId,
                Title = track.Title,
                Artist = track.Artist,
                PlaylistId = track.PlaylistId,
                Duration = track.Duration,
                Source = track.Source,
                AlbumCover = track.AlbumCover
            };
        }
    }
}
