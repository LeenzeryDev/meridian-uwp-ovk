using System.Threading.Tasks;
using System;
using Meridian.Services;
using System.Collections.ObjectModel;
using Meridian.Interfaces;
using System.Collections.Generic;
using Meridian.Utils.Helpers;
using System.Linq;
using Meridian.Controls;
using Windows.UI.Xaml.Controls;

namespace Meridian.ViewModel.VK
{
    public class PopularMusicViewModel : TracksViewModelBase
    {
        private int _selectedFilterTypeIndex;

        /// <summary>
        /// Filter types
        /// </summary>
        public List<string> FilterTypes { get; } = new List<string>()
        {
            Resources.GetStringByKey("Toolbar_PopularFilterAll"),
            Resources.GetStringByKey("Toolbar_PopularFilterForeign")
        };

        /// <summary>
        /// Selected filter type index
        /// </summary>
        public int SelectedFilterTypeIndex
        {
            get { return _selectedFilterTypeIndex; }
            set
            {
                if (Set(ref _selectedFilterTypeIndex, value))
                {
                    _ = Load();
                }
            }
        }

        public ObservableCollection<object> Genres { get; } = new ObservableCollection<object>();
        public object SelectedGenre { get; set; }

        public PopularMusicViewModel()
        {
        }

        protected override async Task Load(bool force = false)
        {
            var token = ResetTracksCancellationToken();
            IsToolbarEnabled = false;

            TaskStarted("tracks");

            try
            {
                var firstPage = true;
                await _tracksService.GetAllPopularTracksAsync(
                    foreignOnly: _selectedFilterTypeIndex == 1,
                    cancellationToken: token,
                    onPageLoaded: page =>
                    {
                        if (token.IsCancellationRequested || page.Count == 0)
                            return;

                        if (firstPage)
                        {
                            firstPage = false;
                            Tracks = new ObservableCollection<IAudio>(page);
                            TaskFinished("tracks");
                            IsToolbarEnabled = true;
                        }
                        else
                        {
                            AppendTracksPage(page);
                        }
                    });

                if (!token.IsCancellationRequested && firstPage)
                    Tracks = new ObservableCollection<IAudio>();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Unable to load popular tracks");
            }

            TaskFinished("tracks");

            IsToolbarEnabled = true;
        }

        protected override void InitializeToolbar()
        {
            var refreshItem = new ToolbarButton()
            {
                Title = Resources.GetStringByKey("Toolbar_Refresh"),
                Icon = new BitmapIcon() { UriSource = new Uri("ms-appx:///Resources/Images/Toolbar/refresh.png") },
                Command = RefreshCommand
            };

            var shuffleItem = new ToolbarButton()
            {
                Title = Resources.GetStringByKey("Toolbar_ShuffleAll"),
                Icon = new SymbolIcon(Symbol.Shuffle),
                Command = ShuffleAllCommand,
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

            var filterItem = new ToolbarPicker()
            {
                Title = Resources.GetStringByKey("Toolbar_PopularFilter"),
                Items = {
                    new ToolbarButton() { Title = Resources.GetStringByKey("Toolbar_PopularFilterAll") },
                    new ToolbarButton() { Title = Resources.GetStringByKey("Toolbar_PopularFilterForeign") },
                },

                OnSelectedItemChanged = index =>
                {
                    this.SelectedFilterTypeIndex = index;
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
            filterItem.SelectedItem = filterItem.Items.First();

            ToolbarItems = new ObservableCollection<ToolbarItem>(new[] { shuffleItem, (ToolbarItem)sortItem, (ToolbarItem)filterItem, selectionModeItem, downloadItem, refreshItem });
        }

        protected override string GetDownloadFolderTitle()
        {
            return Resources.GetStringByKey("PageHeader_Popular");
        }
    }
}
