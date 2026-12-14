using System;
using System.Collections.Generic;
using System.Linq;
using Windows.UI.Xaml.Controls;
using Jupiter.Application;
using Meridian.View;
using Windows.UI.Xaml.Navigation;
using Windows.UI.Xaml;
using Meridian.View.VK;
using Meridian.View.Common;
using Meridian.Controls;
using Meridian.Model;
using Meridian.View.Settings;
using Meridian.Services;
using Meridian.Utils.Helpers;
using Windows.UI.Core;

// The Blank Page item template is documented at http://go.microsoft.com/fwlink/?LinkId=234238

namespace Meridian
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class Shell : Page
    {
        public double DefaultMenuWidth { get; } = 210;

        public bool EnableBackgroundArtBlur
        {
            get { return BackgroundArtBlur.Visibility != Visibility.Collapsed; }
            set
            {
                BackgroundArtBlur.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private List<ShellMenuItemsGroup> MenuItems { get; } = new List<ShellMenuItemsGroup>()
        {
            new ShellMenuItemsGroup()
            {
                Items = new List<ShellMenuItem>()
                {
                    new ShellMenuItem() { Page = typeof(ExploreView), Title = Utils.Helpers.Resources.GetStringByKey("Main_MenuItemExplore") },
                    new ShellMenuItem() { Page = typeof(NowPlayingView), Title = Utils.Helpers.Resources.GetStringByKey("Main_MenuItemNowPlaying") }
                }
            },

            new ShellMenuItemsGroup()
            {
                Title = "-",
                Items = new List<ShellMenuItem>()
                {
                    new ShellMenuItem() { Page = typeof(MyMusicView), Title = Utils.Helpers.Resources.GetStringByKey("Main_MenuItemMyMusic") },
                    //new ShellMenuItem() { Page = typeof(FeedView), Title = Utils.Helpers.Resources.GetStringByKey("Main_MenuItemFeed") },
                    new ShellMenuItem() { Page = typeof(PopularMusicView), Title = Utils.Helpers.Resources.GetStringByKey("Main_MenuItemPopular") },
                    //new ShellMenuItem() { Page = typeof(RecommendationsView), Title = Utils.Helpers.Resources.GetStringByKey("Main_MenuItemRecommendations") },
                    new ShellMenuItem() { Page = typeof(FriendsView), Title = Utils.Helpers.Resources.GetStringByKey("Main_MenuItemFriends") },
                    new ShellMenuItem() { Page = typeof(SocietiesView), Title = Utils.Helpers.Resources.GetStringByKey("Main_MenuItemSocieties") }
                }
            }
        };

        private readonly List<Type> _menuDisablePages = new List<Type>()
        {
            typeof(LoginView)
        };

        private readonly List<Type> _miniPlayerDisablePages = new List<Type>()
        {
            typeof(LoginView), typeof(NowPlayingView), typeof(SettingsView)
        };

        public static Shell Current { get; private set; }

        public SplitViewDisplayMode DisplayMode => SplitView.DisplayMode;

        #region Events

        public event EventHandler<SplitViewDisplayMode> DisplayModeChanged;

        #endregion

        public Shell()
        {
            this.InitializeComponent();

            Current = this;

            SplitView.OpenPaneLength = DefaultMenuWidth;

            EnableBackgroundArtBlur = AppState.EnableBackgroundBlur;
        }

        public void AddPopup(PopupControl popup)
        {
            PopupHost.Child = popup;
        }

        public void RemovePopup()
        {
            PopupHost.Child = null;
        }

        private void ContentFrame_OnNavigated(object sender, NavigationEventArgs e)
        {
            if (_menuDisablePages.Any(p => p == e.SourcePageType))
            {
                SplitView.OpenPaneLength = 0;
                HostBackDrop.Visibility = Visibility.Collapsed;
                MenuButton.Opacity = 0;
                BackgroundArtGrid.Opacity = 0;
            }
            else
            {
                SplitView.OpenPaneLength = DefaultMenuWidth;
                MenuButton.Opacity = 1;
                BackgroundArtGrid.Opacity = 1;
            }

            //if (_miniPlayerDisablePages.Any(p => p == e.SourcePageType))
            //{
            //    MiniPlayerHost.Visibility = Visibility.Collapsed;
            //}
            //else
            //{
            //    MiniPlayerHost.Visibility = Visibility.Visible;
            //}

            var allMenuItems = MenuItems.SelectMany(m => m.Items).ToList();
            if (allMenuItems.Any(i => i.Page == e.SourcePageType) && _menuListView.Items?.Count > 0)
                _menuListView.SelectedIndex = allMenuItems.IndexOf(allMenuItems.FirstOrDefault(i => i.Page == e.SourcePageType));
            else
                _menuListView.SelectedIndex = -1;
        }

        private void ContentFrame_Navigating(object sender, NavigatingCancelEventArgs e)
        {
            if (DisplayMode != SplitViewDisplayMode.Inline)
                SplitView.IsPaneOpen = false;

            if (_miniPlayerDisablePages.Any(p => p == e.SourcePageType))
            {
                MiniPlayerHost.Visibility = Visibility.Collapsed;
            }
            else
            {
                MiniPlayerHost.Visibility = Visibility.Visible;
            }

            Analytics.TrackPageView(e.SourcePageType);
        }

        private void MenuButton_Click(object sender, RoutedEventArgs e)
        {
            SplitView.IsPaneOpen = !SplitView.IsPaneOpen;
        }

        private void MenuListView_OnItemClick(object sender, ItemClickEventArgs e)
        {
            var item = (ShellMenuItem)e.ClickedItem;
            if (ContentFrame.SourcePageType == item.Page) //if we are already on required page do nothing
                return;

            JupiterApp.Current.NavigationService.Navigate(item.Page);

            if (SplitView.DisplayMode == SplitViewDisplayMode.Overlay)
                SplitView.IsPaneOpen = false;
        }

        private void Shell_Loaded(object sender, RoutedEventArgs e)
        {
            Window.Current.SetTitleBar(TitleBar);

            SplitView.RegisterPropertyChangedCallback(Windows.UI.Xaml.Controls.SplitView.DisplayModeProperty, SplitViewDisplayModeChanged);

            if (ContentFrame.SourcePageType != null)
                UpdateSelectedIndex(ContentFrame.SourcePageType);

            MetroAnimationHelper.AttachImplicitLayoutOffset(BottomBannersPanel, 240);
            UpdateBanner.RegisterPropertyChangedCallback(VisibilityProperty, (s, dp) =>
            {
                if (UpdateBanner.Visibility == Visibility.Visible)
                    MetroAnimationHelper.AnimateSlideInY(UpdateBanner, 22f, 360);
            });
            DownloadBanner.RegisterPropertyChangedCallback(VisibilityProperty, (s, dp) =>
            {
                if (DownloadBanner.Visibility == Visibility.Visible)
                    MetroAnimationHelper.AnimateSlideInY(DownloadBanner, 22f, 360);
            });

            Window.Current.SizeChanged += CurrentWindow_SizeChanged;
            UpdateCompactOverlayLayout();
        }

        private void CurrentWindow_SizeChanged(object sender, WindowSizeChangedEventArgs e)
        {
            UpdateCompactOverlayLayout();
        }

        public void UpdateCompactOverlayLayout()
        {
            var isCompactOverlay = CompactOverlayHelper.IsCompactOverlay;
            var wasCompactOverlay = CompactOverlayGrid.Visibility == Visibility.Visible;

            CompactOverlayGrid.Visibility = isCompactOverlay ? Visibility.Visible : Visibility.Collapsed;
            SplitView.Visibility = isCompactOverlay ? Visibility.Collapsed : Visibility.Visible;
            MenuButton.Visibility = isCompactOverlay
                ? Visibility.Collapsed
                : (SplitView.DisplayMode == SplitViewDisplayMode.Inline ? Visibility.Collapsed : Visibility.Visible);

            if (isCompactOverlay && !wasCompactOverlay)
            {
                MetroAnimationHelper.AnimateScaleFadeIn(CompactOverlayGrid, 0.94f, 420);
            }
        }

        private void SplitViewDisplayModeChanged(DependencyObject e, DependencyProperty p)
        {
            DisplayModeChanged?.Invoke(this, SplitView.DisplayMode);
        }

        private void UpdateSelectedIndex(Type page)
        {
            var allMenuItems = MenuItems.SelectMany(m => m.Items).ToList();
            if (allMenuItems.Any(i => i.Page == page) && _menuListView.Items?.Count > 0)
                _menuListView.SelectedIndex = allMenuItems.IndexOf(allMenuItems.FirstOrDefault(i => i.Page == page));
            else
                _menuListView.SelectedIndex = -1;
        }
    }
}