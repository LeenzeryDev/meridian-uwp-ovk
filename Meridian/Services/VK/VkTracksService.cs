using GalaSoft.MvvmLight.Ioc;
using GalaSoft.MvvmLight.Messaging;
using Jupiter.Utils.Extensions;
using Meridian.Interfaces;
using Meridian.Model;
using Meridian.Utils.Extensions;
using Meridian.Utils.Helpers;
using Meridian.Utils.Messaging;
using OpenVkNetApi;
using OpenVkNetApi.Utils;
using OpenVkNetApi.Models.Attachments;
using OpenVkNetApi.Models.RequestParameters.Audio;
using OpenVkNetApi.Models.RequestParameters.Newsfeed;
using OpenVkNetApi.Models.RequestParameters.Wall;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Meridian.Services.VK
{
    public class VkTracksService
    {
        private OpenVkApi _openVkApi => SimpleIoc.Default.GetInstance<OpenVkApi>();

        public VkTracksService()
        {
        }

        public async Task<List<IAudio>> GetTracks(long userId = 0, long albumId = 0, int count = 0, string accessKey = null, int offset = 0)
        {
            List<IAudio> result = null;

            try
            {
                var targetUserId = userId != 0 ? userId : AppState.UserId;
                var response = await _openVkApi.Audio.GetAsync(new AudioGetParams
                {
                    OwnerId = (int)targetUserId,
                    AlbumId = (int)albumId,
                    Count = count > 0 ? count : 500,
                    Offset = Math.Max(0, offset)
                });

                if (response?.Items.IsNullOrEmpty() == false)
                {
                    result = ProcessTracks(response.Items);
                }
            }
            catch (OvkApiException ex) when (OpenVkUrlHelper.IsInvalidTokenError(ex))
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.GetTracks failed");
            }

            return result;
        }

        public async Task<List<IAudio>> GetAllTracksAsync(
            long userId = 0,
            long albumId = 0,
            string accessKey = null,
            CancellationToken cancellationToken = default(CancellationToken),
            Action<List<IAudio>> onPageLoaded = null)
        {
            var result = new List<IAudio>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var targetUserId = userId != 0 ? userId : AppState.UserId;
                const int batchSize = 500;
                int offset = 0;
                bool serverReportedTotal = false;
                int requestCount = 0;

                while (!cancellationToken.IsCancellationRequested)
                {
                    var response = await _openVkApi.Audio.GetAsync(new AudioGetParams
                    {
                        OwnerId = (int)targetUserId,
                        AlbumId = albumId > 0 ? (int)albumId : 0,
                        Count = batchSize,
                        Offset = offset
                    });

                    var rawItems = response?.Items;
                    if (rawItems == null || rawItems.Count == 0)
                        break;

                    if (response.Count > rawItems.Count)
                        serverReportedTotal = true;

                    var processed = ProcessTracks(rawItems);
                    var pageAdded = new List<IAudio>(processed.Count);

                    foreach (var track in processed)
                    {
                        var key = $"{track.OwnerId}_{track.Id}_{track.Source}";
                        if (!string.IsNullOrEmpty(track.Id) && !seen.Add(key))
                            continue;

                        result.Add(track);
                        pageAdded.Add(track);
                    }

                    if (pageAdded.Count > 0 && !cancellationToken.IsCancellationRequested)
                        onPageLoaded?.Invoke(pageAdded);

                    offset += rawItems.Count;

                    if (pageAdded.Count == 0)
                        break;

                    if (serverReportedTotal && response.Count > 0 && offset >= response.Count)
                        break;

                    if (response.Count > 0 && response.Count < 50 && offset >= response.Count)
                        break;

                    requestCount++;
                    if (requestCount % 3 == 0)
                        await Task.Delay(150, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (OvkApiException ex) when (OpenVkUrlHelper.IsInvalidTokenError(ex))
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.GetAllTracksAsync failed");
            }

            return result;
        }

        public async Task<List<IAudio>> GetAllPopularTracksAsync(
            bool foreignOnly = false,
            int genreId = 0,
            CancellationToken cancellationToken = default(CancellationToken),
            Action<List<IAudio>> onPageLoaded = null)
        {
            var result = new List<IAudio>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                const int batchSize = 200;
                int offset = 0;
                bool serverReportedTotal = false;
                int requestCount = 0;

                while (!cancellationToken.IsCancellationRequested)
                {
                    var response = await _openVkApi.Audio.GetPopularAsync(new AudioListRequestParams
                    {
                        GenreId = genreId > 0 ? (int?)genreId : null,
                        Count = batchSize,
                        Offset = offset
                    });

                    var rawItems = response?.Items;
                    if (rawItems == null || rawItems.Count == 0)
                        break;

                    if (response.Count > rawItems.Count)
                        serverReportedTotal = true;

                    var processed = ProcessTracks(rawItems);
                    var pageAdded = new List<IAudio>(processed.Count);

                    foreach (var track in processed)
                    {
                        var key = $"{track.OwnerId}_{track.Id}_{track.Source}";
                        if (!string.IsNullOrEmpty(track.Id) && !seen.Add(key))
                            continue;

                        result.Add(track);
                        pageAdded.Add(track);
                    }

                    if (pageAdded.Count > 0 && !cancellationToken.IsCancellationRequested)
                        onPageLoaded?.Invoke(pageAdded);

                    offset += rawItems.Count;

                    if (pageAdded.Count == 0)
                        break;

                    if (serverReportedTotal && response.Count > 0 && offset >= response.Count)
                        break;

                    if (response.Count > 0 && response.Count < 50 && offset >= response.Count)
                        break;

                    requestCount++;
                    if (requestCount % 3 == 0)
                        await Task.Delay(150, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (OvkApiException ex) when (OpenVkUrlHelper.IsInvalidTokenError(ex))
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.GetAllPopularTracksAsync failed");
            }

            return result;
        }

        public async Task<List<IPlaylist>> SearchAlbumsAsync(string query, int limit = 20, int offset = 0)
        {
            if (string.IsNullOrWhiteSpace(query))
                return new List<IPlaylist>();

            try
            {
                var response = await _openVkApi.Audio.SearchAlbumsAsync(new AlbumSearchParams
                {
                    Query = query,
                    Limit = limit > 0 ? limit : 20,
                    Offset = Math.Max(0, offset)
                });

                if (response?.Items.IsNullOrEmpty() == false)
                {
                    return ProcessPlaylists(response.Items);
                }
            }
            catch (OvkApiException ex) when (OpenVkUrlHelper.IsInvalidTokenError(ex))
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.SearchAlbumsAsync failed");
            }

            return new List<IPlaylist>();
        }

        public async Task<(List<IPlaylist> Playlists, int TotalCount)> GetPlaylists(long userId = 0, int count = 0, int offset = 0, IList<IAudio> tracks = null)
        {
            (List<IPlaylist> Playlists, int TotalCount) result = (null, 0);

            try
            {
                var targetUserId = userId != 0 ? userId : AppState.UserId;
                var response = await _openVkApi.Audio.GetAlbumsAsync(new AudioGetAlbumsParams
                {
                    OwnerId = (int)targetUserId,
                    Count = count > 0 ? count : 50,
                    Offset = offset
                });

                if (response?.Items.IsNullOrEmpty() == false)
                {
                    var playlists = ProcessPlaylists(response.Items);
                    result = (playlists, response.Count);
                }
            }
            catch (OvkApiException ex) when (ex.ErrorCode == 5)
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.GetPlaylists failed");
            }

            return result;
        }

        public async Task<bool> FollowPlaylist(PlaylistVk playlist)
        {
            try
            {
                if (int.TryParse(playlist.Id, out var id))
                {
                    var response = await _openVkApi.Audio.BookmarkAlbumAsync(id);
                    return response != 0;
                }
            }
            catch (OvkApiException ex) when (ex.ErrorCode == 5)
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.FollowPlaylist failed");
            }

            return false;
        }

        public async Task<bool> DeletePlaylist(PlaylistVk playlist)
        {
            try
            {
                if (int.TryParse(playlist.Id, out var id))
                {
                    var response = await _openVkApi.Audio.DeleteAlbumAsync(id);
                    return response != 0;
                }
            }
            catch (OvkApiException ex) when (ex.ErrorCode == 5)
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.DeletePlaylist failed");
            }

            return false;
        }

        public async Task<(List<AudioPost> Posts, string NextFrom)> GetNews(int count = 50, string nextFrom = null)
        {
            (List<AudioPost> Posts, string NextFrom) result = (null, null);

            try
            {
                var response = await _openVkApi.Newsfeed.GetAsync(new NewsfeedGetParams
                {
                    Count = count,
                    StartFrom = nextFrom
                });

                if (response?.Items.IsNullOrEmpty() == false)
                {
                    var posts = new List<AudioPost>();

                    foreach (var newsEntry in response.Items)
                    {
                        var attachments = newsEntry.Attachments;

                        if (attachments.IsNullOrEmpty() && !newsEntry.CopyHistory.IsNullOrEmpty())
                            attachments = newsEntry.CopyHistory.Last().Attachments;

                        if (attachments.IsNullOrEmpty())
                            continue;

                        var audioAttachments = attachments.OfType<AudioAttachment>().Select(a => a.Audio).Where(a => a != null).ToList();
                        if (audioAttachments.Count == 0)
                            continue;

                        var baseUrl = OpenVkUrlHelper.NormalizeInstanceUrl(AppState.InstanceUrl);
                        var post = new AudioPost
                        {
                            Id = newsEntry.Id.ToString(),
                            Text = newsEntry.Text,
                            PostUri = new Uri($"{baseUrl}/wall{newsEntry.SourceId ?? newsEntry.OwnerId}_{newsEntry.Id}"),
                            AuthorUri = new Uri($"{baseUrl}/id{newsEntry.FromId}"),
                            Date = DateTimeOffset.FromUnixTimeSeconds(newsEntry.Date).LocalDateTime,
                            Tracks = ProcessTracks(audioAttachments),
                            Author = new PostAuthor
                            {
                                Id = newsEntry.FromId,
                                Name = $"User {newsEntry.FromId}",
                                PhotoMedium = null
                            }
                        };

                        posts.Add(post);
                    }

                    result.Posts = posts;
                    result.NextFrom = response.NextFrom;
                }
            }
            catch (OvkApiException ex) when (ex.ErrorCode == 5)
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.GetNews failed");
            }

            return result;
        }

        public async Task<(List<AudioPost> Posts, int TotalCount)> GetWallPosts(int count = 300, int offset = 0, long ownerId = 0)
        {
            (List<AudioPost> Posts, int TotalCount) result = (null, 0);

            try
            {
                var targetOwnerId = ownerId != 0 ? ownerId : AppState.UserId;
                var response = await _openVkApi.Wall.GetAsync(new WallGetParams
                {
                    OwnerId = (int)targetOwnerId,
                    Filter = "all",
                    Count = count,
                    Offset = offset,
                    Extended = true
                });

                if (response?.Items.IsNullOrEmpty() == false)
                {
                    var posts = new List<AudioPost>();

                    foreach (var newsEntry in response.Items)
                    {
                        var attachments = newsEntry.Attachments;

                        if (attachments.IsNullOrEmpty() && !newsEntry.CopyHistory.IsNullOrEmpty())
                            attachments = newsEntry.CopyHistory.Last().Attachments;

                        if (attachments.IsNullOrEmpty())
                            continue;

                        var audioAttachments = attachments.OfType<AudioAttachment>().Select(a => a.Audio).Where(a => a != null).ToList();
                        if (audioAttachments.Count == 0)
                            continue;

                        var authorName = $"User {newsEntry.FromId}";
                        string authorPhoto = null;

                        if (newsEntry.FromId > 0 && response.Profiles != null)
                        {
                            var profile = response.Profiles.FirstOrDefault(p => p.Id == newsEntry.FromId);
                            if (profile != null)
                            {
                                authorName = $"{profile.FirstName} {profile.LastName}".Trim();
                                authorPhoto = profile.Photo100 ?? profile.Photo50;
                            }
                        }
                        else if (newsEntry.FromId < 0 && response.Groups != null)
                        {
                            var group = response.Groups.FirstOrDefault(g => g.Id == -newsEntry.FromId);
                            if (group != null)
                            {
                                authorName = group.Name;
                                authorPhoto = group.Photo100 ?? group.Photo50;
                            }
                        }

                        var baseUrl = OpenVkUrlHelper.NormalizeInstanceUrl(AppState.InstanceUrl);
                        authorPhoto = OpenVkUrlHelper.ResolveAbsoluteUrl(_openVkApi, authorPhoto);

                        var post = new AudioPost
                        {
                            Id = newsEntry.Id.ToString(),
                            Text = newsEntry.Text,
                            PostUri = new Uri($"{baseUrl}/wall{newsEntry.OwnerId}_{newsEntry.Id}"),
                            AuthorUri = new Uri($"{baseUrl}/id{newsEntry.FromId}"),
                            Date = DateTimeOffset.FromUnixTimeSeconds(newsEntry.Date).LocalDateTime,
                            Tracks = ProcessTracks(audioAttachments),
                            Author = new PostAuthor
                            {
                                Id = newsEntry.FromId,
                                Name = authorName,
                                PhotoMedium = authorPhoto
                            }
                        };

                        posts.Add(post);
                    }

                    result.Posts = posts;
                    result.TotalCount = response.Count;
                }
            }
            catch (OvkApiException ex) when (ex.ErrorCode == 5)
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.GetWallPosts failed");
            }

            return result;
        }

        public async Task<bool> ReorderTracks(IAudio track, string beforeTrackId, string afterTrackId)
        {
            await Task.CompletedTask;
            return false;
        }

        public async Task<List<IAudio>> GetPopularTracks(bool foreignOnly = false, int count = 0, int offset = 0, int genreId = 0)
        {
            List<IAudio> result = null;

            try
            {
                var response = await _openVkApi.Audio.GetPopularAsync(new AudioListRequestParams
                {
                    Count = count > 0 ? count : 30,
                    Offset = offset
                });

                if (response?.Items.IsNullOrEmpty() == false)
                {
                    result = ProcessTracks(response.Items);
                }
            }
            catch (OvkApiException ex) when (ex.ErrorCode == 5)
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.GetPopularTracks failed");
            }

            return result;
        }

        public async Task<(List<IAudio> Tracks, int TotalCount)> SearchTracks(string query, int count = 0, int offset = 0)
        {
            (List<IAudio> Tracks, int TotalCount) result = (null, 0);

            try
            {
                var response = await _openVkApi.Audio.SearchAsync(new AudioSearchParams
                {
                    Query = query,
                    Count = count > 0 ? count : 30,
                    Offset = offset
                });

                if (response?.Items.IsNullOrEmpty() == false)
                {
                    var tracks = ProcessTracks(response.Items);
                    result = (tracks, response.Count);
                }
            }
            catch (OvkApiException ex) when (ex.ErrorCode == 5)
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.SearchTracks failed");
            }

            return result;
        }

        public List<object> GetGenres()
        {
            return new List<object>();
        }

        public async Task<bool> AddTrack(AudioVk track)
        {
            try
            {
                if (int.TryParse(track.Id, out var audioId) && int.TryParse(track.OwnerId, out var ownerId))
                {
                    var newId = await _openVkApi.Audio.AddAsync(new AudioAddParams
                    {
                        AudioId = audioId,
                        OwnerId = ownerId
                    });

                    if (!string.IsNullOrEmpty(newId))
                    {
                        track.Id = newId;
                        track.OwnerId = AppState.UserId.ToString();
                        track.IsAddedByCurrentUser = true;
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.AddTrack failed");
            }

            return false;
        }

        public async Task<bool> RemoveTrack(AudioVk track)
        {
            try
            {
                if (int.TryParse(track.Id, out var audioId) && int.TryParse(track.OwnerId, out var ownerId))
                {
                    var response = await _openVkApi.Audio.DeleteAsync(audioId, ownerId);
                    if (response != 0)
                    {
                        track.IsAddedByCurrentUser = false;
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.RemoveTrack failed");
            }

            return false;
        }

        public async Task<string> GetTrackLyrics(long lyricsId)
        {
            try
            {
                var lyrics = await _openVkApi.Audio.GetLyricsAsync((int)lyricsId);
                return lyrics?.Text;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.GetTrackLyrics failed");
            }

            return null;
        }

        public async Task<long> EditTrack(AudioVk track, string title, string artist, string lyrics = null)
        {
            try
            {
                if (int.TryParse(track.Id, out var audioId) && int.TryParse(track.OwnerId, out var ownerId))
                {
                    var response = await _openVkApi.Audio.EditAsync(new AudioEditParams
                    {
                        AudioId = audioId,
                        OwnerId = ownerId,
                        Title = title,
                        Artist = artist,
                        Text = lyrics
                    });

                    return response;
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.EditTrack failed");
            }

            return 0;
        }

        public async Task<bool> EditPlaylist(PlaylistVk playlist, string title)
        {
            try
            {
                if (int.TryParse(playlist.Id, out var albumId))
                {
                    var response = await _openVkApi.Audio.EditAlbumAsync(albumId, title);
                    return response != 0;
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.EditPlaylist failed");
            }

            return false;
        }

        public async Task<long> AddPlaylist(string title)
        {
            try
            {
                return await _openVkApi.Audio.AddAlbumAsync(title);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.AddPlaylist failed");
            }

            return 0;
        }

        public async Task<bool> AddTracksToPlaylist(List<AudioVk> tracks, string playlistId)
        {
            try
            {
                if (int.TryParse(playlistId, out var albumId) && tracks != null && tracks.Count > 0)
                {
                    var ids = string.Join(",", tracks.Select(t => t.Id));
                    var response = await _openVkApi.Audio.MoveToAlbumAsync(albumId, ids);
                    return response != 0;
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.AddTracksToPlaylist failed");
            }

            return false;
        }

        public async Task<List<CatalogBlock>> GetPersonalRecommendations()
        {
            var blocks = new List<CatalogBlock>();

            try
            {
                var recentTask = GetTracks(count: 30);
                var playlistsTask = GetPlaylists(count: 20);
                var popularTask = GetPopularTracks(count: 30);

                await Task.WhenAll(recentTask, playlistsTask, popularTask);

                if (recentTask.Result?.Count > 0)
                {
                    blocks.Add(new CatalogBlock
                    {
                        Id = "recent",
                        Title = Resources.GetStringByKey("PageHeader_MyMusic"),
                        Source = "recoms_recent_audios",
                        Tracks = recentTask.Result
                    });
                }

                if (playlistsTask.Result.Playlists?.Count > 0)
                {
                    blocks.Add(new CatalogBlock
                    {
                        Id = "playlists",
                        Title = Resources.GetStringByKey("PageHeader_Playlists"),
                        Source = "recoms_playlists",
                        Playlists = playlistsTask.Result.Playlists
                    });
                }

                if (popularTask.Result?.Count > 0)
                {
                    blocks.Add(new CatalogBlock
                    {
                        Id = "popular",
                        Title = Resources.GetStringByKey("PageHeader_Popular"),
                        Source = "recoms_top_audios_global",
                        Tracks = popularTask.Result
                    });
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkTracksService.GetPersonalRecommendations failed");
            }

            return blocks;
        }

        private List<IAudio> ProcessTracks(List<OpenVkNetApi.Models.Audio.Audio> tracks)
        {
            var result = new List<IAudio>();
            foreach (var vkTrack in tracks)
            {
                var track = new AudioVk(vkTrack);
                track.IsAddedByCurrentUser = track.OwnerId == AppState.UserId.ToString();
                result.Add(track);
            }

            return result;
        }

        private List<IPlaylist> ProcessPlaylists(List<OpenVkNetApi.Models.Audio.Album> playlists)
        {
            return playlists.Select(a => new PlaylistVk(a)
            {
                IsAddedByCurrentUser = a.OwnerId == AppState.UserId
            }).OfType<IPlaylist>().ToList();
        }
    }
}