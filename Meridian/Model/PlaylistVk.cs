using GalaSoft.MvvmLight.Ioc;
using Jupiter.Mvvm;
using Meridian.Interfaces;
using Meridian.Utils.Helpers;
using OpenVkNetApi;
using OpenVkNetApi.Models.Audio;

namespace Meridian.Model
{
    public class PlaylistVk : BindableBase, IPlaylist
    {
        private string _title;

        public string Id { get; set; }

        public string OwnerId { get; set; }

        public string Title
        {
            get { return _title; }
            set { Set(ref _title, value); }
        }

        public string Artist { get; set; }

        public string Description { get; set; }

        public int TracksCount { get; set; }

        public bool IsAddedByCurrentUser { get; set; }

        public string Image { get; set; }

        public bool IsEditable { get; set; }

        public string AccessKey { get; set; }

        public PlaylistVk()
        {

        }

        public PlaylistVk(Album album)
        {
            if (album == null) return;

            Id = album.Id.ToString();
            OwnerId = album.OwnerId.ToString();
            Title = album.Title;
            Description = album.Description;
            TracksCount = album.Size;
            IsEditable = album.Editable;

            var api = SimpleIoc.Default.IsRegistered<OpenVkApi>()
                ? SimpleIoc.Default.GetInstance<OpenVkApi>()
                : null;
            var rawCover = album.Thumb?.Photo600 ?? album.Thumb?.Photo300 ?? album.Thumb?.Photo135 ?? album.CoverUrl;
            Image = OpenVkUrlHelper.ResolveAbsoluteUrl(api, rawCover);
            if (string.IsNullOrWhiteSpace(Image))
                Image = "ms-appx:///Resources/Images/Player/DefaultCover-Light.png";
        }
    }
}