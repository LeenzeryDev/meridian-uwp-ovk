using Meridian.Services;
using Meridian.Utils.Helpers;
using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Animation;

namespace Meridian.View.Controls
{
    /// <summary>
    /// Full-screen Metro/Fluent mobile player control for narrow/phone NowPlaying screens.
    /// </summary>
    public sealed partial class FullPlayerControl : UserControl
    {
        public event EventHandler QueueRequested;

        public event EventHandler LyricsRequested;

        public FullPlayerControl()
        {
            this.InitializeComponent();
        }

        private void FullPlayerControl_Loaded(object sender, RoutedEventArgs e)
        {
            AudioService.Instance.PlayStateChanged += Instance_PlayStateChanged;
            AudioService.Instance.CurrentAudioChanged += Instance_CurrentAudioChanged;

            UpdateCoverScaleImmediate(AudioService.Instance.IsPlaying);
        }

        private void FullPlayerControl_Unloaded(object sender, RoutedEventArgs e)
        {
            AudioService.Instance.PlayStateChanged -= Instance_PlayStateChanged;
            AudioService.Instance.CurrentAudioChanged -= Instance_CurrentAudioChanged;
        }

        private void Instance_CurrentAudioChanged(object sender, EventArgs e)
        {
            MetroAnimationHelper.AnimateSlideInX(TrackInfoPanel, 22f, 460);
        }

        private void Instance_PlayStateChanged(object sender, EventArgs e)
        {
            var animKey = AudioService.Instance.IsPlaying ? "PlayStartedAnim" : "PlayStoppedAnim";
            if (Resources[animKey] is Storyboard anim)
                anim.Begin();
        }

        private void UpdateCoverScaleImmediate(bool isPlaying)
        {
            if (AlbumCover.RenderTransform is Windows.UI.Xaml.Media.ScaleTransform scale)
            {
                scale.ScaleX = isPlaying ? 1.0 : 0.93;
                scale.ScaleY = isPlaying ? 1.0 : 0.93;
            }
            AlbumCoverShadow.Opacity = isPlaying ? 1.0 : 0.2;
        }

        private void ArtworkHost_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            double side = Math.Min(e.NewSize.Width, e.NewSize.Height);
            if (side <= 0)
                return;

            side = Math.Max(140, Math.Min(360, side));
            AlbumArtSquare.Width = side;
            AlbumArtSquare.Height = side;
        }

        private void OpenQueueButton_Click(object sender, RoutedEventArgs e)
        {
            QueueRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OpenLyricsButton_Click(object sender, RoutedEventArgs e)
        {
            LyricsRequested?.Invoke(this, EventArgs.Empty);
        }

        private void MoreActionsButton_Click(object sender, RoutedEventArgs e)
        {
            var current = AudioService.Instance.CurrentPlaylist?.CurrentItem;
            if (current == null)
                return;

            var menu = ContextMenuHelper.GetTrackMenu(current, ContextMenuContext.Player);
            menu?.ShowAt(MoreActionsButton);
        }
    }
}
