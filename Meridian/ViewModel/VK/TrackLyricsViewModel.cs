using GalaSoft.MvvmLight.Threading;
using Jupiter.Mvvm;
using Meridian.Interfaces;
using Meridian.Model;
using Meridian.Services;
using Meridian.Utils.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using Windows.UI.Xaml.Navigation;

namespace Meridian.ViewModel.Common
{
    public class TrackLyricsViewModel : PopupViewModelBase
    {
        private readonly LyricsService _lyricsService;
        private CancellationTokenSource _cts;

        private string _lyrics;
        private IAudio _track;
        private ObservableCollection<LyricLine> _syncedLyrics = new ObservableCollection<LyricLine>();
        private bool _isLoading;
        private bool _isSyncedLyrics;
        private bool _isPlainLyrics;
        private bool _isLyricsEmpty;
        private string _statusText;
        private string _sourceText;
        private int _activeLineIndex = -1;

        public event EventHandler<int> ActiveLineChanged;

        public event EventHandler LyricsLoaded;

        public DelegateCommand<LyricLine> SeekToLyricCommand { get; private set; }

        public IAudio Track
        {
            get { return _track; }
            private set { Set(ref _track, value); }
        }

        public string Lyrics
        {
            get { return _lyrics; }
            set { Set(ref _lyrics, value); }
        }

        public ObservableCollection<LyricLine> SyncedLyrics
        {
            get { return _syncedLyrics; }
            private set { Set(ref _syncedLyrics, value); }
        }

        public bool IsLoading
        {
            get { return _isLoading; }
            private set { Set(ref _isLoading, value); }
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

        public string StatusText
        {
            get { return _statusText; }
            private set { Set(ref _statusText, value); }
        }

        public string SourceText
        {
            get { return _sourceText; }
            private set { Set(ref _sourceText, value); }
        }

        public TrackLyricsViewModel()
        {
            _lyricsService = Ioc.Resolve<LyricsService>();
            RegisterTasks("lyrics");
        }

        public override void OnNavigatedTo(Dictionary<string, object> parameters, NavigationMode mode)
        {
            Track = parameters["track"] as IAudio;
            AudioService.Instance.PositionChanged += AudioService_PositionChanged;

            Load();
        }

        public void Cleanup()
        {
            AudioService.Instance.PositionChanged -= AudioService_PositionChanged;
            if (_cts != null)
            {
                try
                {
                    _cts.Cancel();
                    _cts.Dispose();
                }
                catch
                {
                }
                _cts = null;
            }
        }

        protected override void InitializeCommands()
        {
            CloseCommand = new DelegateCommand<object>(result =>
            {
                Cleanup();
                Close(Lyrics);
            });

            SeekToLyricCommand = new DelegateCommand<LyricLine>(line =>
            {
                if (line == null || !IsViewingCurrentAudio())
                    return;

                AudioService.Instance.Seek(line.Timestamp);
                UpdateActiveLine(line.Timestamp, forceNotify: true);
            });
        }

        private void AudioService_PositionChanged(object sender, TimeSpan position)
        {
            if (!IsSyncedLyrics || !IsViewingCurrentAudio())
                return;

            DispatcherHelper.CheckBeginInvokeOnUI(() =>
            {
                UpdateActiveLine(position);
            });
        }

        private bool IsViewingCurrentAudio()
        {
            var current = AudioService.Instance.CurrentPlaylist?.CurrentItem;
            if (current == null || Track == null)
                return false;

            if (ReferenceEquals(current, Track))
                return true;

            if (!string.IsNullOrEmpty(current.Id) && !string.IsNullOrEmpty(Track.Id) && current.Id == Track.Id)
                return true;

            return string.Equals(current.Artist, Track.Artist, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(current.Title, Track.Title, StringComparison.OrdinalIgnoreCase);
        }

        private async void Load()
        {
            if (Track == null)
                return;

            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            var t = TaskStarted("lyrics");
            IsLoading = true;
            IsSyncedLyrics = false;
            IsPlainLyrics = false;
            IsLyricsEmpty = false;
            StatusText = null;
            SourceText = null;
            _activeLineIndex = -1;

            try
            {
                var result = await _lyricsService.GetLyricsAsync(Track, token);
                if (token.IsCancellationRequested)
                    return;

                if (result.IsSynced)
                {
                    SyncedLyrics = new ObservableCollection<LyricLine>(result.SyncedLines);
                    IsSyncedLyrics = true;
                    SourceText = string.Format(Resources.GetStringByKey("Lyrics_SourceSynced"), result.SourceName ?? "LRCLIB");

                    if (IsViewingCurrentAudio())
                        UpdateActiveLine(AudioService.Instance.Position, forceNotify: true);
                    LyricsLoaded?.Invoke(this, EventArgs.Empty);
                }
                else if (!string.IsNullOrWhiteSpace(result.PlainLyrics))
                {
                    Lyrics = result.PlainLyrics;
                    IsPlainLyrics = true;
                    SourceText = result.SourceName ?? "LRCLIB";
                    LyricsLoaded?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    IsLyricsEmpty = true;
                    StatusText = result.IsInstrumental
                        ? Resources.GetStringByKey("Lyrics_Instrumental")
                        : Resources.GetStringByKey("Lyrics_NotFound");
                    SourceText = result.IsInstrumental ? (result.SourceName ?? "LRCLIB") : null;
                    LyricsLoaded?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Unable to load track lyrics");
                IsLyricsEmpty = true;
                StatusText = Resources.GetStringByKey("Lyrics_NotFound");
            }
            finally
            {
                IsLoading = false;
                t.Finish();
            }
        }

        private void UpdateActiveLine(TimeSpan position, bool forceNotify = false)
        {
            if (SyncedLyrics == null || SyncedLyrics.Count == 0)
                return;

            int newIndex = LrcParser.FindActiveLineIndex(SyncedLyrics, position);
            if (newIndex == _activeLineIndex && !forceNotify)
                return;

            for (int i = 0; i < SyncedLyrics.Count; i++)
            {
                SyncedLyrics[i].IsActive = (i == newIndex);
                SyncedLyrics[i].IsPast = (newIndex >= 0 && i < newIndex);
            }

            _activeLineIndex = newIndex;
            if (newIndex >= 0)
                ActiveLineChanged?.Invoke(this, newIndex);
        }
    }
}
