using Meridian.Utils.Helpers;
using Meridian.ViewModel.Common;
using System;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Meridian.View.VK
{
    /// <summary>
    /// Synced / plain lyrics popup view with Metro GPU animations.
    /// </summary>
    public sealed partial class TrackLyricsView : Page
    {
        private DateTime _manualScrollUntilUtc = DateTime.MinValue;
        private int _lastAnimatedIndex = -1;

        private TrackLyricsViewModel ViewModel => DataContext as TrackLyricsViewModel;

        public TrackLyricsView()
        {
            this.InitializeComponent();
        }

        private void TrackLyricsView_Loaded(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
            {
                ViewModel.ActiveLineChanged += ViewModel_ActiveLineChanged;
                ViewModel.LyricsLoaded += ViewModel_LyricsLoaded;
            }
        }

        private void TrackLyricsView_Unloaded(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
            {
                ViewModel.ActiveLineChanged -= ViewModel_ActiveLineChanged;
                ViewModel.LyricsLoaded -= ViewModel_LyricsLoaded;
                ViewModel.Cleanup();
            }
        }

        private void PopupLyricsScrollViewer_OnUserScroll(object sender, object e)
        {
            _manualScrollUntilUtc = DateTime.UtcNow.AddSeconds(5);
        }

        private async void ViewModel_LyricsLoaded(object sender, EventArgs e)
        {
            _lastAnimatedIndex = -1;
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
            {
                if (PopupLyricsScrollViewer.Visibility == Visibility.Visible)
                    MetroAnimationHelper.AnimateSlideInX(PopupSyncedItemsControl, 22f, 460);
                else if (PopupPlainLyricsBox.Visibility == Visibility.Visible)
                    MetroAnimationHelper.AnimateSlideInX(PopupPlainLyricsBox, 20f, 420);
            });
        }

        private async void ViewModel_ActiveLineChanged(object sender, int index)
        {
            if (index < 0)
                return;

            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
            {
                AnimateLyricTransition(index);

                if (DateTime.UtcNow >= _manualScrollUntilUtc)
                    ScrollToLine(index);
            });
        }

        private void AnimateLyricTransition(int activeIndex)
        {
            if (PopupSyncedItemsControl == null || ViewModel?.SyncedLyrics == null)
                return;

            int count = ViewModel.SyncedLyrics.Count;
            for (int i = 0; i < count; i++)
            {
                var line = ViewModel.SyncedLyrics[i];
                var container = PopupSyncedItemsControl.ContainerFromIndex(i) as DependencyObject;
                if (container == null)
                    continue;

                var textElem = FindDescendantByName<FrameworkElement>(container, "PopupLyricText");
                var barElem = FindDescendantByName<FrameworkElement>(container, "PopupLyricBar");
                if (textElem != null || barElem != null)
                    MetroAnimationHelper.AnimateLyricLineState(textElem, barElem, line.IsActive, line.IsPast);
            }

            _lastAnimatedIndex = activeIndex;
        }

        private void ScrollToLine(int index)
        {
            if (PopupLyricsScrollViewer == null || PopupSyncedItemsControl == null)
                return;

            var container = PopupSyncedItemsControl.ContainerFromIndex(index) as FrameworkElement;
            if (container == null)
                return;

            try
            {
                var pos = container.TransformToVisual(PopupSyncedItemsControl).TransformPoint(new Point(0, 0));
                double desired = Math.Max(0, Math.Min(PopupLyricsScrollViewer.ScrollableHeight, pos.Y - (PopupLyricsScrollViewer.ViewportHeight * 0.35)));
                PopupLyricsScrollViewer.ChangeView(null, desired, null, disableAnimation: false);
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
