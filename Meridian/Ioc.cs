using GalaSoft.MvvmLight.Ioc;
using LastFmLib;
using Meridian.Services.VK;
using Meridian.Utils.Helpers;
using System.IO;
using OpenVkNetApi;
using Windows.Storage;
using DeezerLib;
using Meridian.Services;
using Meridian.Services.Discovery;

namespace Meridian
{
    public class Ioc
    {
        private static readonly string DbPath = Path.Combine(ApplicationData.Current.LocalFolder.Path, "Meridian.db");

        public static void Setup()
        {
            SimpleIoc.Default.Register(() => new OpenVkApi(OpenVkUrlHelper.NormalizeInstanceUrl(AppState.InstanceUrl)));
            SimpleIoc.Default.Register(() => new LastFm(apiKey: "a012acc1e5f8a61bc7e58238ce3021d8", apiSecret: "86776d4f43a72633fb37fb28713a7798"));
            SimpleIoc.Default.Register(() => new Deezer(appId: "229622", secretKey: "da90d8606bf99c8e1b403a80e03aefa3"));

            SimpleIoc.Default.Register<VkTracksService>();
            SimpleIoc.Default.Register<VkUserService>();
            SimpleIoc.Default.Register<CacheService>();
            SimpleIoc.Default.Register<ImageService>();
            SimpleIoc.Default.Register<DiscoveryService>();
            SimpleIoc.Default.Register<MusicResolveService>();
            SimpleIoc.Default.Register<ScrobblingService>();
            SimpleIoc.Default.Register<LyricsService>();
            SimpleIoc.Default.Register<OfflineAudioService>();
            SimpleIoc.Default.Register<DownloadService>();
            SimpleIoc.Default.Register<AppUpdateService>();
        }

        public static T Resolve<T>()
        {
            return SimpleIoc.Default.GetInstance<T>();
        }
    }
}