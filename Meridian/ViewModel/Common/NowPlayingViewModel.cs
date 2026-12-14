using GalaSoft.MvvmLight.Threading;
using Jupiter.Mvvm;
using Meridian.Controls;
using Meridian.Interfaces;
using Meridian.Model;
using Meridian.Services;
using Meridian.Utils.Helpers;
using Meridian.ViewModel.VK;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using Windows.UI.Xaml.Controls;

namespace Meridian.ViewModel.Common
{
    public class NowPlayingViewModel : TracksViewModelBase
    {
        private readonly LyricsService _lyricsService;
        private CancellationTokenSource _lyricsCts;

        private int _tabIndex;
        private int _mobileTabIndex;
        private bool _isCompactMode;
        private ObservableCollection<LyricLine> _syncedLyrics = new ObservableCollection<LyricLine>();
        private string _plainLyrics;
        private bool _isLyricsLoading;
        private bool _isSyncedLyrics;
        private bool _isPlainLyrics;
        private bool _isLyricsEmpty;
        private string _lyricsStatusText;
        private string _lyricsSourceText;
        private int _activeLyricIndex = -1;
        private string _loadedLyricsTrackKey;

        public event EventHandler<int> ActiveLyricIndexChanged;

        public event EventHandler LyricsLoaded;

        #region Commands

        public DelegateCommand ClearAllCommand { get; private set; }

        public DelegateCommand<LyricLine> SeekToLyricCommand { get; private set; }

        public DelegateCommand RefreshLyricsCommand { get; private set; }

        public DelegateCommand ShowMobilePlayerCommand { get; private set; }

        #endregion

        public int TabIndex
        {
            get { return _tabIndex; }
            set
            {
                if (Set(ref _tabIndex, value) && IsLyricsTabActive)
                {
                    LoadCurrentTrackLyrics(forceReload: false);
                }
            }
        }

        public int MobileTabIndex
        {
            get { return _mobileTabIndex; }
            set
            {
                if (Set(ref _mobileTabIndex, value))
                {
                    RaisePropertyChanged(nameof(IsMobileMiniBarVisible));
                    if (IsLyricsTabActive)
                        LoadCurrentTrackLyrics(forceReload: false);
                }
            }
        }

        public bool IsCompactMode
        {
            get { return _isCompactMode; }
            set
            {
                if (Set(ref _isCompactMode, value))
                {
                    if (IsLyricsTabActive)
                        LoadCurrentTrackLyrics(forceReload: false);
                }
            }
        }

        public bool IsLyricsTabActive => IsCompactMode ? (MobileTabIndex == 2) : (TabIndex == 1);

        public bool IsMobileMiniBarVisible => MobileTabIndex != 0;

        public ObservableCollection<LyricLine> SyncedLyrics
        {
            get { return _syncedLyrics; }
            private set { Set(ref _syncedLyrics, value); }
        }

        public string PlainLyrics
        {
            get { return _plainLyrics; }
            private set { Set(ref _plainLyrics, value); }
        }

        public bool IsLyricsLoading
        {
            get { return _isLyricsLoading; }
            private set { Set(ref _isLyricsLoading, value); }
        }

        public bool IsSyncedLyrics
        {
            get { return _isSyncedLyrics; }
            private set { Set(ref _isSyncedLyrics, value); }
        }

        public bool IsPlainLyrics
        {
            get { return _isPlainLyrics; }
            private set { Set(ref _isPlainLyrics, value); }
        }

        public bool IsLyricsEmpty
        {
            get { return _isLyricsEmpty; }
            private set { Set(ref _isLyricsEmpty, value); }
        }

        public string LyricsStatusText
        {
            get { return _lyricsStatusText; }
            private set { Set(ref _lyricsStatusText, value); }
        }

        public string LyricsSourceText
        {
            get { return _lyricsSourceText; }
            private set { Set(ref _lyricsSourceText, value); }
        }

        public NowPlayingViewModel()
        {
            _lyricsService = Ioc.Resolve<LyricsService>();
            Tracks = AudioService.Instance.CurrentPlaylist.Items as ObservableCollection<IAudio>;
        }

        public void ActivateLyrics()
        {
            AudioService.Instance.CurrentAudioChanged -= AudioService_CurrentAudioChanged;
            AudioService.Instance.PositionChanged -= AudioService_PositionChanged;
            AudioService.Instance.CurrentAudioChanged += AudioService_CurrentAudioChanged;
            AudioService.Instance.PositionChanged += AudioService_PositionChanged;

            if (IsLyricsTabActive)
                LoadCurrentTrackLyrics(forceReload: false);
        }

        public void DeactivateLyrics()
        {
            AudioService.Instance.CurrentAudioChanged -= AudioService_CurrentAudioChanged;
            AudioService.Instance.PositionChanged -= AudioService_PositionChanged;
            CancelLyrics();
        }

        protected override void InitializeCommands()
        {
            base.InitializeCommands();

            ClearAllCommand = new DelegateCommand(() =>
            {
                AudioService.Instance.CurrentPlaylist.ClearAllExceptCurrent();
            });

            SeekToLyricCommand = new DelegateCommand<LyricLine>(line =>
            {
                if (line == null || AudioService.Instance.CurrentPlaylist?.CurrentItem == null)
                    return;

                AudioService.Instance.Seek(line.Timestamp);
                UpdateActiveLyricLine(line.Timestamp, forceNotify: true);
            });

            RefreshLyricsCommand = new DelegateCommand(() =>
            {
                LoadCurrentTrackLyrics(forceReload: true);
            });

            ShowMobilePlayerCommand = new DelegateCommand(() =>
            {
                MobileTabIndex = 0;
            });
        }

        protected override void InitializeToolbar()
        {
            var shuffleItem = new ToolbarButton()
            {
                Title = Resources.GetStringByKey("Toolbar_ShuffleAll"),
                Icon = new SymbolIcon(Symbol.Shuffle),
                Command = ShuffleAllCommand,
            };

            var clearItem = new ToolbarButton()
            {
                Title = Resources.GetStringByKey("Toolbar_ClearAll"),
                Icon = new SymbolIcon(Symbol.Cancel),
                Command = ClearAllCommand,
            };

            var sortItem = new ToolbarPicker()
            {
                Title = Resources.GetStringByKey("Toolbar_Sort"),
                Items = {
                    new ToolbarButton() { Title = Resources.GetStringByKey("Toolbar_SortByDateAdded") },
                    new ToolbarButton() { Title = Resources.GetStringByKey("Toolbar_SortByTitle") },
                    new ToolbarButton() { Title = Resources.GetStringByKey("Toolbar_SortByArtist") }
                },

                OnSelectedItemChanged = index =>
                {
                    this.SelectedSortType = SelectedSortType = SortTypes[index];
                }
            };

            var selectionModeItem = new ToolbarButton()
            {
                Title = Resources.GetStringByKey("Toolbar_Select"),
                Command = SwitchSelectionModeCommand,
                Icon = new SymbolIcon(Symbol.Bullets)
            };

            var downloadItem = new ToolbarButton()
            {
                Title = Resources.GetStringByKey("Toolbar_Download"),
                Command = DownloadTracksCommand,
                Icon = new SymbolIcon(Symbol.Download)
            };

            sortItem.SelectedItem = sortItem.Items.First();

            ToolbarItems = new ObservableCollection<ToolbarItem>(new[] { shuffleItem, clearItem, (ToolbarItem)sortItem, selectionModeItem, downloadItem });
        }

        protected override string GetDownloadFolderTitle()
        {
            return Resources.GetStringByKey("PageHeader_NowPlaying");
        }

        private void AudioService_CurrentAudioChanged(object sender, EventArgs e)
        {
            DispatcherHelper.CheckBeginInvokeOnUI(() =>
            {
                _loadedLyricsTrackKey = null;
                if (IsLyricsTabActive)
                    LoadCurrentTrackLyrics(forceReload: false);
                else
                    ResetLyricsState();
            });
        }

        private void AudioService_PositionChanged(object sender, TimeSpan position)
        {
            if (!IsSyncedLyrics || !IsLyricsTabActive)
                return;

            DispatcherHelper.CheckBeginInvokeOnUI(() =>
            {
                UpdateActiveLyricLine(position);
            });
        }

        private async void LoadCurrentTrackLyrics(bool forceReload)
        {
            var audio = AudioService.Instance.CurrentPlaylist?.CurrentItem;
            if (audio == null)
            {
                ResetLyricsState();
                IsLyricsEmpty = true;
                LyricsStatusText = Resources.GetStringByKey("Lyrics_NotFound");
                LyricsLoaded?.Invoke(this, EventArgs.Empty);
                return;
            }

            var trackKey = (audio.Artist ?? string.Empty) + "|" + (audio.Title ?? string.Empty);
            if (!forceReload && string.Equals(_loadedLyricsTrackKey, trackKey, StringComparison.OrdinalIgnoreCase) && !IsLyricsLoading)
            {
                if (IsSyncedLyrics)
                    UpdateActiveLyricLine(AudioService.Instance.Position, forceNotify: true);
                return;
            }

            CancelLyrics();
            _lyricsCts = new CancellationTokenSource();
            var token = _lyricsCts.Token;

            _loadedLyricsTrackKey = trackKey;
            ResetLyricsState();
            IsLyricsLoading = true;

            try
            {
                var result = await _lyricsService.GetLyricsAsync(audio, token, bypassCache: forceReload);
                if (token.IsCancellationRequested)
                    return;

                if (result.IsSynced)
                {
                    SyncedLyrics = new ObservableCollection<LyricLine>(result.SyncedLines);
                    IsSyncedLyrics = true;
                    IsPlainLyrics = false;
                    IsLyricsEmpty = false;
                    LyricsSourceText = string.Format(Resources.GetStringByKey("Lyrics_SourceSynced"), result.SourceName ?? "LRCLIB");
                    UpdateActiveLyricLine(AudioService.Instance.Position, forceNotify: true);
                    LyricsLoaded?.Invoke(this, EventArgs.Empty);
                }
                else if (!string.IsNullOrWhiteSpace(result.PlainLyrics))
                {
                    PlainLyrics = result.PlainLyrics;
                    IsSyncedLyrics = false;
                    IsPlainLyrics = true;
                    IsLyricsEmpty = false;
                    LyricsSourceText = result.SourceName ?? "LRCLIB";
                    LyricsLoaded?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    IsSyncedLyrics = false;
                    IsPlainLyrics = false;
                    IsLyricsEmpty = true;
                    LyricsStatusText = result.IsInstrumental
                        ? Resources.GetStringByKey("Lyrics_Instrumental")
                        : Resources.GetStringByKey("Lyrics_NotFound");
                    LyricsSourceText = result.IsInstrumental ? (result.SourceName ?? "LRCLIB") : null;
                    LyricsLoaded?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Unable to load NowPlaying lyrics");
                IsLyricsEmpty = true;
                LyricsStatusText = Resources.GetStringByKey("Lyrics_NotFound");
                LyricsLoaded?.Invoke(this, EventArgs.Empty);
            }
            finally
            {
                if (!token.IsCancellationRequested)
                    IsLyricsLoading = false;
            }
        }

        private void ResetLyricsState()
        {
            SyncedLyrics = new ObservableCollection<LyricLine>();
            PlainLyrics = null;
            IsSyncedLyrics = false;
            IsPlainLyrics = false;
            IsLyricsEmpty = false;
            LyricsStatusText = null;
            LyricsSourceText = null;
            _activeLyricIndex = -1;
        }

        private void UpdateActiveLyricLine(TimeSpan position, bool forceNotify = false)
        {
            if (SyncedLyrics == null || SyncedLyrics.Count == 0)
                return;

            int newIndex = LrcParser.FindActiveLineIndex(SyncedLyrics, position);
            if (newIndex == _activeLyricIndex && !forceNotify)
                return;

            for (int i = 0; i < SyncedLyrics.Count; i++)
            {
                SyncedLyrics[i].IsActive = (i == newIndex);
                SyncedLyrics[i].IsPast = (newIndex >= 0 && i < newIndex);
            }

            _activeLyricIndex = newIndex;
            if (newIndex >= 0)
                ActiveLyricIndexChanged?.Invoke(this, newIndex);
        }

        private void CancelLyrics()
        {
            if (_lyricsCts != null)
            {
                try
                {
                    _lyricsCts.Cancel();
                    _lyricsCts.Dispose();
                }
                catch
                {
                }
                _lyricsCts = null;
            }
        }
    }
}
