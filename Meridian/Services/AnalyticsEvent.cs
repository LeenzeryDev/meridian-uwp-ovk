namespace Meridian.Services
{
    public enum AnalyticsEvent
    {
        //Settings
        SettingsChangeTheme,
        SettingsChangeStartPage,
        SettingsChangeAccent,
        SettingsChangeLanguage,
        SignOutVk,

        //views
        WallTab,
        NewsTab,

        ExploreNewAlbum,
        ExplorePlaylist,
        ExploreFriend,
        ExploreCommunity,

        ExplorePlaySpecial,
        ExplorePlayNew,
        ExplorePlayRecent,
        ExplorePlaySimilar,
        ExplorePlayPopular,

        //search
        SearchGoToAlbum,
        SearchGoToArtist,
        SearchGoToRelatedArtist,
        SearchGoToArtistAlbum
    }
}
