using System;
using Meridian.Interfaces;
using OpenVkNetApi.Models.Audio;
using Jupiter.Mvvm;

namespace Meridian.Model
{
    /// <summary>
    /// OpenVK audio track model
    /// </summary>
    public class AudioVk : BindableBase, IAudio
    {
        private bool _isAddedByCurrentUser;
        private string _title;
        private string _artist;

        public string Id { get; set; }

        public string OwnerId { get; set; }

        public string InternalId { get; set; }

        public string Artist
        {
            get { return _artist; }
            set { Set(ref _artist, value); }
        }

        public TimeSpan Duration { get; set; }

        public Uri Source { get; set; }

        public string Title
        {
            get { return _title; }
            set { Set(ref _title, value); }
        }

        public long PlaylistId { get; set; }

        public long LyricsId { get; set; }

        public bool IsAddedByCurrentUser
        {
            get { return _isAddedByCurrentUser; }
            set { Set(ref _isAddedByCurrentUser, value); }
        }

        public bool HasLyrics
        {
            get { return LyricsId != 0; }
        }

        public Uri AlbumCover { get; set; }

        public AudioVk()
        {

        }

        public AudioVk(Audio audio)
        {
            if (audio == null) return;

            Id = (audio.Id ?? audio.AudioId ?? 0).ToString();
            OwnerId = audio.OwnerId.ToString();
            Title = audio.Title;
            Artist = audio.Artist;
            Duration = TimeSpan.FromSeconds(audio.Duration ?? 0);
            if (long.TryParse(audio.AlbumId, out var pid))
                PlaylistId = pid;
            else if (audio.Album != null)
                PlaylistId = audio.Album.Id;

            LyricsId = audio.LyricsId ?? 0;
            IsAddedByCurrentUser = audio.Added;

            if (!string.IsNullOrWhiteSpace(audio.Url))
            {
                if (Uri.TryCreate(audio.Url, UriKind.Absolute, out var sourceUri))
                {
                    Source = sourceUri;
                }
                else if (audio.Url.StartsWith("/"))
                {
                    var baseUri = AppState.InstanceUrl ?? "https://openvk.org";
                    if (Uri.TryCreate(new Uri(baseUri), audio.Url, out var fullUri))
                        Source = fullUri;
                }
            }

            var coverUrl = audio.Album?.Thumb?.Photo300 ?? audio.Album?.CoverUrl;
            if (!string.IsNullOrWhiteSpace(coverUrl))
            {
                if (Uri.TryCreate(coverUrl, UriKind.Absolute, out var coverUri))
                {
                    AlbumCover = coverUri;
                }
                else if (coverUrl.StartsWith("/"))
                {
                    var baseUri = AppState.InstanceUrl ?? "https://openvk.org";
                    if (Uri.TryCreate(new Uri(baseUri), coverUrl, out var fullCoverUri))
                        AlbumCover = fullCoverUri;
                }
            }

            if (AlbumCover == null)
            {
                AlbumCover = new Uri("ms-appx:///Resources/Images/Player/DefaultCover-Light.png");
            }
        }
    }
}
