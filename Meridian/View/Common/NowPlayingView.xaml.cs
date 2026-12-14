using Meridian.Utils.Helpers;
using Meridian.ViewModel.Common;
using System;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Meridian.View.Common
{
    /// <summary>
    /// NowPlaying page:
    /// - Compact / Mobile (&lt;600px): full-screen Metro/Spotify-style player with swipeable Player | Queue | Lyrics Pivot.
    /// - Desktop (&gt;=600px): Queue | Lyrics Pivot alongside the persistent sidebar PlayerControl.
    /// </summary>
    public sealed partial class NowPlayingView : Page
    {
        private DateTime _manualScrollUntilUtc = DateTime.MinValue;
        private int _lastAnimatedIndex = -1;

        public NowPlayingViewModel ViewModel => DataContext as NowPlayingViewModel;

        public NowPlayingView()
        {
            this.InitializeComponent();
        }

        private void NowPlayingView_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateCompactFlag(ActualWidth);

            MobileMiniBar.RegisterPropertyChangedCallback(VisibilityProperty, (s, dp) =>
            {
                if (MobileMiniBar.Visibility == Visibility.Visible)
                    MetroAnimationHelper.AnimateSlideInY(MobileMiniBar, 24f, 320);
            });

            if (ViewModel != null)
            {
                ViewModel.ActiveLyricIndexChanged += ViewModel_ActiveLyricIndexChanged;
                ViewModel.LyricsLoaded += ViewModel_LyricsLoaded;
                ViewModel.ActivateLyrics();

                if (ViewModel.IsCompactMode)
                    MetroAnimationHelper.AnimateSlideInY(MobileNowPlayingRoot, 28f, 440);
            }
        }

        private void NowPlayingView_Unloaded(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
            {
                ViewModel.ActiveLyricIndexChanged -= ViewModel_ActiveLyricIndexChanged;
                ViewModel.LyricsLoaded -= ViewModel_LyricsLoaded;
                ViewModel.DeactivateLyrics();
            }
        }

        private void NowPlayingView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateCompactFlag(e.NewSize.Width);
        }

        private void UpdateCompactFlag(double width)
        {
            if (ViewModel != null && width > 0)
            {
                ViewModel.IsCompactMode = width < 600;
            }
        }

        private void MobileFullPlayer_QueueRequested(object sender, EventArgs e)
        {
            if (ViewModel != null)
                ViewModel.MobileTabIndex = 1;
        }

        private void MobileFullPlayer_LyricsRequested(object sender, EventArgs e)
        {
            if (ViewModel != null)
                ViewModel.MobileTabIndex = 2;
        }

        private void LyricsScrollViewer_OnUserScroll(object sender, object e)
        {
            _manualScrollUntilUtc = DateTime.UtcNow.AddSeconds(5);
        }

        private ScrollViewer ActiveLyricsScrollViewer =>
            (ViewModel != null && ViewModel.IsCompactMode) ? MobileLyricsScrollViewer : LyricsScrollViewer;

        private ItemsControl ActiveLyricsItemsControl =>
            (ViewModel != null && ViewModel.IsCompactMode) ? MobileSyncedLyricsItemsControl : SyncedLyricsItemsControl;

        private ScrollViewer ActivePlainScrollViewer =>
            (ViewModel != null && ViewModel.IsCompactMode) ? MobilePlainLyricsScrollViewer : PlainLyricsScrollViewer;

        private TextBlock ActiveEmptyText =>
            (ViewModel != null && ViewModel.IsCompactMode) ? MobileEmptyLyricsText : EmptyLyricsText;

        private async void ViewModel_LyricsLoaded(object sender, EventArgs e)
        {
            _lastAnimatedIndex = -1;
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
            {
                var scroll = ActiveLyricsScrollViewer;
                var items = ActiveLyricsItemsControl;
                var plain = ActivePlainScrollViewer;
                var empty = ActiveEmptyText;

                if (scroll != null && scroll.Visibility == Visibility.Visible && items != null)
                {
                    MetroAnimationHelper.AnimateSlideInX(items, 26f, 520);
                }
                else if (plain != null && plain.Visibility == Visibility.Visible)
                {
                    MetroAnimationHelper.AnimateSlideInX(plain, 24f, 480);
                }
                else if (empty != null && empty.Visibility == Visibility.Visible)
                {
                    MetroAnimationHelper.AnimateSlideInX(empty, 20f, 420);
                }
            });
        }

        private async void ViewModel_ActiveLyricIndexChanged(object sender, int index)
        {
            if (index < 0)
                return;

            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
            {
                AnimateLyricTransition(index);

                if (DateTime.UtcNow >= _manualScrollUntilUtc)
                    ScrollToLyricIndex(index);
            });
        }

        private void AnimateLyricTransition(int activeIndex)
        {
            var itemsControl = ActiveLyricsItemsControl;
            if (itemsControl == null || ViewModel?.SyncedLyrics == null)
                return;

            int count = ViewModel.SyncedLyrics.Count;
            for (int i = 0; i < count; i++)
            {
                var line = ViewModel.SyncedLyrics[i];
                var container = itemsControl.ContainerFromIndex(i) as DependencyObject;
                if (container == null)
                    continue;

                var textElem = FindDescendantByName<FrameworkElement>(container, "LyricText");
                var barElem = FindDescendantByName<FrameworkElement>(container, "LyricBar");
                if (textElem != null || barElem != null)
                {
                    MetroAnimationHelper.AnimateLyricLineState(textElem, barElem, line.IsActive, line.IsPast);
                }
            }

            _lastAnimatedIndex = activeIndex;
        }

        private void ScrollToLyricIndex(int index)
        {
            var scrollViewer = ActiveLyricsScrollViewer;
            var itemsControl = ActiveLyricsItemsControl;
            if (scrollViewer == null || itemsControl == null)
                return;

            if (scrollViewer.Visibility != Visibility.Visible)
                return;

            var container = itemsControl.ContainerFromIndex(index) as FrameworkElement;
            if (container == null)
                return;

            try
            {
                var transform = container.TransformToVisual(itemsControl);
                var pos = transform.TransformPoint(new Point(0, 0));
                double desiredOffset = pos.Y - (scrollViewer.ViewportHeight * 0.34);
                desiredOffset = Math.Max(0, Math.Min(scrollViewer.ScrollableHeight, desiredOffset));

                scrollViewer.ChangeView(null, desiredOffset, null, disableAnimation: false);
            }
            catch
            {
            }
        }

        private static T FindDescendantByName<T>(DependencyObject root, string name) where T : FrameworkElement
        {
            if (root == null)
                return null;

            int childCount = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < childCount; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T fe && fe.Name == name)
                    return fe;

                var match = FindDescendantByName<T>(child, name);
                if (match != null)
                    return match;
            }

            return null;
        }
    }
}
