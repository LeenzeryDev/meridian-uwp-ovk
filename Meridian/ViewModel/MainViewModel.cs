using GalaSoft.MvvmLight.Messaging;
using Jupiter.Mvvm;
using Meridian.Controls;
using Meridian.Interfaces;
using Meridian.Model;
using Meridian.Services;
using Meridian.Services.Discovery;
using Meridian.Services.VK;
using Meridian.Utils.Messaging;
using Meridian.View;
using Meridian.View.VK;
using Meridian.View.Settings;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OpenVkNetApi.Models.Users;
using User = OpenVkNetApi.Models.Users.User;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using System.Linq;

namespace Meridian.ViewModel
{
    public class MainViewModel : ViewModelBase
    {
        private VkTracksService _tracksService;
        private DownloadService _downloadService;
        private AppUpdateService _updateService;
        private MusicResolveService _resolveService;
        private User _currentUser;
        private bool _updateBannerDismissed;

        #region Commands

        /// <summary>
        /// Go to settings
        /// </summary>
        public DelegateCommand GoToSettingsCommand { get; private set; }

        /// <summary>
        /// Play single track
        /// </summary>
        public DelegateCommand<IAudio> PlaySingleTrackCommand { get; private set; }

        /// <summary>
        /// Add track to now playing
        /// </summary>
        public DelegateCommand<IAudio> AddTrackToNowPlayingCommand { get; private set; }

        /// <summary>
        /// Remove track from now playing
        /// </summary>
        public DelegateCommand<IAudio> RemoveTrackFromNowPlayingCommand { get; private set; }

        /// <summary>
        /// Play next
        /// </summary>
        public DelegateCommand<IAudio> PlayTrackNextCommand { get; private set; }

        /// <summary>
        /// Add track to my music
        /// </summary>
        public DelegateCommand<AudioVk> AddTrackToMyMusicCommand { get; private set; }

        /// <summary>
        /// Edit track
        /// </summary>
        public DelegateCommand<AudioVk> EditTrackCommand { get; private set; }

        /// <summary>
        /// Remove track from my music
        /// </summary>
        public DelegateCommand<AudioVk> RemoveTrackFromMyMusicCommand { get; private set; }

        /// <summary>
        /// Show lyrics for track
        /// </summary>
        public DelegateCommand<IAudio> ShowTrackLyricsCommand { get; private set; }

        /// <summary>
        /// Find more music for specified track
        /// </summary>
        public DelegateCommand<IAudio> FindMoreForTrackCommand { get; private set; }

        /// <summary>
        /// Copy track title to clipboard
        /// </summary>
        public DelegateCommand<IAudio> CopyTrackTitleCommand { get; private set; }

        /// <summary>
        /// Search command
        /// </summary>
        public DelegateCommand<string> SearchCommand { get; private set; }


        /// <summary>
        /// Common command to go to user profile (opens web page)
        /// </summary>
        public DelegateCommand<AudioPost> GoToPostAuthorCommand { get; private set; }

        /// <summary>
        /// Common command to go to post (opens web page)
        /// </summary>
        public DelegateCommand<AudioPost> GoToPostCommand { get; private set; }

        /// <summary>
        /// Play playlist command
        /// </summary>
        public DelegateCommand<PlaylistVk> PlayPlaylistCommand { get; private set; }

        /// <summary>
        /// Edit playlist command
        /// </summary>
        public DelegateCommand<PlaylistVk> EditPlaylistCommand { get; private set; }

        /// <summary>
        /// Delete playlist command
        /// </summary>
        public DelegateCommand<PlaylistVk> DeletePlaylistCommand { get; private set; }

        /// <summary>
        /// Save playlist command
        /// </summary>
        public DelegateCommand<PlaylistVk> SavePlaylistCommand { get; private set; }


        /// <summary>
        /// Add track to playlist command
        /// </summary>
        public DelegateCommand<AudioVk> AddTrackToPlaylistCommand { get; private set; }

        /// <summary>
        /// Download single track command
        /// </summary>
        public DelegateCommand<IAudio> DownloadTrackCommand { get; private set; }

        /// <summary>
        /// Download playlist/album command
        /// </summary>
        public DelegateCommand<PlaylistVk> DownloadPlaylistCommand { get; private set; }

        /// <summary>
        /// Download all my songs command
        /// </summary>
        public DelegateCommand DownloadAllMyTracksCommand { get; private set; }

        /// <summary>
        /// Cancel active download command
        /// </summary>
        public DelegateCommand CancelDownloadCommand { get; private set; }

        /// <summary>
        /// Install available app update command
        /// </summary>
        public DelegateCommand InstallUpdateCommand { get; private set; }

        /// <summary>
        /// Cancel active update download command
        /// </summary>
        public DelegateCommand CancelUpdateDownloadCommand { get; private set; }

        /// <summary>
        /// Dismiss update banner command
        /// </summary>
        public DelegateCommand DismissUpdateBannerCommand { get; private set; }

        #endregion

        public bool IsDownloadBannerVisible => _downloadService?.IsBannerVisible ?? false;

        public bool IsDownloading => _downloadService?.IsDownloading ?? false;

        public bool IsDownloadIndeterminate => _downloadService?.IsIndeterminate ?? false;

        public double DownloadProgress => _downloadService?.Progress ?? 0;

        public string DownloadStatusText => _downloadService?.StatusText;

        public bool IsUpdateBannerVisible => !_updateBannerDismissed && ((_updateService?.IsUpdateAvailable ?? false) || (_updateService?.IsDownloading ?? false));

        public bool IsUpdateDownloading => _updateService?.IsDownloading ?? false;

        public double UpdateDownloadProgress => _updateService?.DownloadProgress ?? 0;

        public string UpdateBannerText => _updateService?.StatusMessage;

        /// <summary>
        /// Current user
        /// </summary>
        public User CurrentUser
        {
            get { return _currentUser; }
            set 
            { 
                if (Set(ref _currentUser, value))
                    RaisePropertyChanged(nameof(CurrentUserName));
            }
        }

        public string CurrentUserName => CurrentUser != null ? $"{CurrentUser.FirstName} {CurrentUser.LastName}".Trim() : null;

        public MainViewModel()
        {
            _tracksService = Ioc.Resolve<VkTracksService>();
            _downloadService = Ioc.Resolve<DownloadService>();
            _updateService = Ioc.Resolve<AppUpdateService>();
            _resolveService = Ioc.Resolve<MusicResolveService>();

            _downloadService.StateChanged += DownloadService_StateChanged;
            _updateService.StateChanged += UpdateService_StateChanged;

            Messenger.Default.Register<MessageUserAuthChanged>(this, OnMessageUserAuthChanged);
        }

        public void CheckForUpdatesInBackground()
        {
            _ = _updateService.CheckForUpdatesAsync();
        }

        public Task<bool> DownloadTracksAsync(IEnumerable<IAudio> tracks, string folderTitle = null)
        {
            return _downloadService.DownloadTracksAsync(tracks, folderTitle);
        }

        protected override void InitializeCommands()
        {
            GoToSettingsCommand = new DelegateCommand(() =>
            {
                App.Current.NavigationService.Navigate(typeof(SettingsView));
            });

            PlaySingleTrackCommand = new DelegateCommand<IAudio>(track =>
            {
                AudioService.Instance.PlayAudio(track, new List<IAudio> { track });
            });

            AddTrackToNowPlayingCommand = new DelegateCommand<IAudio>(track =>
            {
                AudioService.Instance.CurrentPlaylist.Add(track);
            });

            RemoveTrackFromNowPlayingCommand = new DelegateCommand<IAudio>(track =>
            {
                AudioService.Instance.CurrentPlaylist.Remove(track);
            });

            PlayTrackNextCommand = new DelegateCommand<IAudio>(track =>
            {
                AudioService.Instance.CurrentPlaylist.AddAfterCurrent(track);
            });

            AddTrackToMyMusicCommand = new DelegateCommand<AudioVk>(AddTrackToMyMusic);

            EditTrackCommand = new DelegateCommand<AudioVk>(async track =>
            {
                await PopupControl.Show<EditTrackView>(new Dictionary<string, object>
                {
                    ["track"] = track
                });
            });

            RemoveTrackFromMyMusicCommand = new DelegateCommand<AudioVk>(RemoveTrackFromMyMusic);

            ShowTrackLyricsCommand = new DelegateCommand<IAudio>(async track =>
            {
                if (track == null)
                    return;

                await PopupControl.Show<TrackLyricsView>(new Dictionary<string, object>
                {
                    ["track"] = track
                });
            });

            FindMoreForTrackCommand = new DelegateCommand<IAudio>(track =>
            {
                App.Current.NavigationService.Navigate(typeof(SearchView), new Dictionary<string, object>
                {
                    ["query"] = track.Artist
                });
            });

            CopyTrackTitleCommand = new DelegateCommand<IAudio>(track =>
            {
                var data = new DataPackage();
                data.SetText($"{track.Artist} - {track.Title}");
                Clipboard.SetContent(data);
            });

            SearchCommand = new DelegateCommand<string>(query =>
            {
                App.Current.NavigationService.Navigate(typeof(SearchView), new Dictionary<string, object>
                {
                    ["query"] = query
                });
            });

            GoToPostAuthorCommand = new DelegateCommand<AudioPost>(async post =>
            {
                await Launcher.LaunchUriAsync(post.AuthorUri);
            });

            GoToPostCommand = new DelegateCommand<AudioPost>(async post =>
            {
                await Launcher.LaunchUriAsync(post.PostUri);
            });

            PlayPlaylistCommand = new DelegateCommand<PlaylistVk>(async playlist =>
            {
                try
                {
                    var tracks = await _tracksService.GetAllTracksAsync(long.Parse(playlist.OwnerId), long.Parse(playlist.Id), accessKey: playlist.AccessKey);
                    if (tracks != null && tracks.Count > 0)
                        AudioService.Instance.PlayAudio(tracks.First(), tracks);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Unable to play playlist");
                }
            });

            EditPlaylistCommand = new DelegateCommand<PlaylistVk>(async playlist =>
            {
                await PopupControl.Show<EditPlaylistView>(new Dictionary<string, object>
                {
                    ["playlist"] = playlist
                });
            });

            DeletePlaylistCommand = new DelegateCommand<PlaylistVk>(async playlist =>
            {
                //TODO unfollow
                if (await _tracksService.DeletePlaylist(playlist))
                    Messenger.Default.Send(new MessagePlaylistRemoved() { Playlist = playlist });
            });

            AddTrackToPlaylistCommand = new DelegateCommand<AudioVk>(track =>
            {
                AddTracksToPlaylist(new List<AudioVk> { track });
            });

            SavePlaylistCommand = new DelegateCommand<PlaylistVk>(async playlist =>
            {
                try
                {
                    await _tracksService.FollowPlaylist(playlist);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Unable to follow playlist");
                }
            });

            DownloadTrackCommand = new DelegateCommand<IAudio>(async track =>
            {
                await _downloadService.DownloadTrackAsync(track);
            });

            DownloadPlaylistCommand = new DelegateCommand<PlaylistVk>(async playlist =>
            {
                await _downloadService.DownloadPlaylistAsync(playlist);
            });

            DownloadAllMyTracksCommand = new DelegateCommand(async () =>
            {
                await _downloadService.DownloadAllMyTracksAsync();
            });

            CancelDownloadCommand = new DelegateCommand(() =>
            {
                _downloadService.Cancel();
            });

            InstallUpdateCommand = new DelegateCommand(async () =>
            {
                await _updateService.DownloadAndInstallUpdateAsync();
            });

            CancelUpdateDownloadCommand = new DelegateCommand(() =>
            {
                _updateService.CancelDownload();
            });

            DismissUpdateBannerCommand = new DelegateCommand(() =>
            {
                _updateBannerDismissed = true;
                RaisePropertyChanged(nameof(IsUpdateBannerVisible));
            });
        }

        private void DownloadService_StateChanged(object sender, EventArgs e)
        {
            RaisePropertyChanged(nameof(IsDownloadBannerVisible));
            RaisePropertyChanged(nameof(IsDownloading));
            RaisePropertyChanged(nameof(IsDownloadIndeterminate));
            RaisePropertyChanged(nameof(DownloadProgress));
            RaisePropertyChanged(nameof(DownloadStatusText));
        }

        private void UpdateService_StateChanged(object sender, EventArgs e)
        {
            if (_updateService.IsDownloading)
                _updateBannerDismissed = false;

            RaisePropertyChanged(nameof(IsUpdateBannerVisible));
            RaisePropertyChanged(nameof(IsUpdateDownloading));
            RaisePropertyChanged(nameof(UpdateDownloadProgress));
            RaisePropertyChanged(nameof(UpdateBannerText));
        }

        private async void LoadCurrentUser()
        {
            try
            {
                var service = Ioc.Resolve<VkUserService>();
                CurrentUser = await service.GetUser();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Unable to load current user");
            }
        }

        private async void AddTrackToMyMusic(AudioVk track)
        {
            if (track.IsAddedByCurrentUser)
                return;

            try
            {
                //TODO captcha

                if (track.Id == null || track.OwnerId == null)
                {
                    var resolvedTrack = await _resolveService.ResolveTrack(track.Title, track.Artist, track.Duration, CancellationToken.None);
                    if (resolvedTrack == null)
                        return;

                    track.Id = resolvedTrack.Id;
                    track.OwnerId = resolvedTrack.OwnerId;
                }

                var result = await _tracksService.AddTrack(track); //ServiceLocator.VkDataService.AddAudio(audio);
                if (result)
                {
                    Messenger.Default.Send(new MessageMyMusicChanged() { AddedTracks = new List<AudioVk> { track } });
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Unable to add track");
            }
        }

        private async void RemoveTrackFromMyMusic(AudioVk track)
        {
            if (!track.IsAddedByCurrentUser)
                return;

            try
            {
                //TODO captcha

                var result = await _tracksService.RemoveTrack(track);
                if (result)
                {
                    Messenger.Default.Send(new MessageMyMusicChanged() { RemovedTracks = new List<AudioVk> { track } });
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Unable to remove track");
            }
        }

        private async void AddTracksToPlaylist(List<AudioVk> tracks)
        {
            var playlist = (PlaylistVk)await PopupControl.Show<SelectPlaylistView>();
            if (playlist == null)
                return;

            try
            {
                await _tracksService.AddTracksToPlaylist(tracks, playlist.Id);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Unable to add tracks to playlist");
            }
        }

        #region Messaging

        private void OnMessageUserAuthChanged(MessageUserAuthChanged message)
        {
            if (message.IsLoggedIn)
                LoadCurrentUser();
            else
            {
                if (AppState.Token == null) //if we already logged out, do nothing
                    return;

                CurrentUser = null;
                AppState.Reset();

                App.Current.NavigationService.Navigate(typeof(LoginView), clearHistory: true);
            }
        }

        #endregion
    }
}
