using Jupiter.Mvvm;
using Jupiter.Utils.Extensions;
using Meridian.Interfaces;
using Meridian.Model;
using Meridian.Services;
using Meridian.Services.VK;
using Meridian.View.Common;
using Meridian.View.Compact.Vk;
using Meridian.View.Discovery;
using Meridian.View.VK;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Meridian.ViewModel.Common
{
    public class ExploreViewModel : ViewModelBase
    {
        private VkTracksService _tracksService;
        private List<CatalogBlock> _blocks;

        #region Commands

        public DelegateCommand<CatalogBlock> PlaySpecialBlockCommand { get; protected set; }
        public DelegateCommand<IAudio> PlayTrackFromRecentBlockCommand { get; protected set; }
        public DelegateCommand<IAudio> PlayTrackFromNewBlockCommand { get; protected set; }
        public DelegateCommand<IAudio> PlayTrackFromSimilarToBlockCommand { get; protected set; }
        public DelegateCommand<IAudio> PlayTrackFromPopularBlockCommand { get; protected set; }
        public DelegateCommand<List<IAudio>> ShowMoreTracksCommand { get; private set; }
        public DelegateCommand<List<IPlaylist>> ShowMorePlaylistsCommand { get; private set; }
        public DelegateCommand<IPlaylist> GoToPlaylistCommand { get; private set; }

        #endregion

        public List<CatalogBlock> Blocks
        {
            get { return _blocks; }
            set { Set(ref _blocks, value); }
        }

        public ExploreViewModel()
        {
            _tracksService = Ioc.Resolve<VkTracksService>();

            RegisterTasks("blocks");

            Load();
        }

        protected override void InitializeCommands()
        {
            PlaySpecialBlockCommand = new DelegateCommand<CatalogBlock>(block =>
            {
                if (block.Tracks.IsNullOrEmpty())
                    return;

                AudioService.Instance.PlayAudio(block.Tracks.First(), block.Tracks);
            });

            PlayTrackFromRecentBlockCommand = new DelegateCommand<IAudio>(track =>
            {
                var block = Blocks?.FirstOrDefault(b => b.Source == "recoms_recent_audios");
                if (block != null)
                    AudioService.Instance.PlayAudio(track, block.Tracks);
            });

            PlayTrackFromNewBlockCommand = new DelegateCommand<IAudio>(track =>
            {
                var block = Blocks?.FirstOrDefault(b => b.Source == "recoms_new_audios");
                if (block != null)
                    AudioService.Instance.PlayAudio(track, block.Tracks);
            });

            PlayTrackFromSimilarToBlockCommand = new DelegateCommand<IAudio>(track =>
            {
                var block = Blocks?.FirstOrDefault(b => b.Source == "recoms_recent_recommendation");
                if (block != null)
                    AudioService.Instance.PlayAudio(track, block.Tracks);
            });

            PlayTrackFromPopularBlockCommand = new DelegateCommand<IAudio>(track =>
            {
                var block = Blocks?.FirstOrDefault(b => b.Source == "recoms_top_audios_global");
                if (block != null)
                    AudioService.Instance.PlayAudio(track, block.Tracks);
            });

            ShowMoreTracksCommand = new DelegateCommand<List<IAudio>>(tracks =>
            {
                NavigationService.Navigate(typeof(TracklistView), new Dictionary<string, object>
                {
                    ["tracks"] = tracks
                });
            });

            ShowMorePlaylistsCommand = new DelegateCommand<List<IPlaylist>>(playlists =>
            {
                NavigationService.Navigate(typeof(PlaylistsListView), new Dictionary<string, object>
                {
                    ["playlists"] = playlists
                });
            });

            GoToPlaylistCommand = new DelegateCommand<IPlaylist>(playlist =>
            {
                NavigationService.Navigate(typeof(PlaylistView), new Dictionary<string, object>
                {
                    ["playlist"] = playlist
                });
            });
        }

        private async void Load()
        {
            var t = TaskStarted("blocks");

            try
            {
                Blocks = await _tracksService.GetPersonalRecommendations();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Unable to load personal recommendations");
            }
            finally
            {
                t.Finish();
            }
        }
    }
}
