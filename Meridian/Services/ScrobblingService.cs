using GalaSoft.MvvmLight.Ioc;
using LastFmLib;
using Meridian.Interfaces;
using Meridian.Model;
using Meridian.Utils.Helpers;
using OpenVkNetApi;
using System;
using System.Threading.Tasks;

namespace Meridian.Services
{
    public class ScrobblingService
    {
        private LastFm _lastFm;
        private OpenVkApi _openVkApi => SimpleIoc.Default.GetInstance<OpenVkApi>();

        public ScrobblingService(LastFm lastFm)
        {
            _lastFm = lastFm;
        }

        public async Task SetMusicStatus(AudioVk audio)
        {
            try
            {
                if (audio != null && !string.IsNullOrEmpty(audio.Id) && !string.IsNullOrEmpty(audio.OwnerId))
                {
                    await _openVkApi.Audio.SetBroadcastAsync($"{audio.OwnerId}_{audio.Id}", AppState.UserId.ToString());
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "ScrobblingService.SetMusicStatus failed");
            }
        }

        public async Task<bool> Scrobble(IAudio audio)
        {
            var time = (int)DateTimeHelper.ToUnixTime(DateTime.Now);

            await _lastFm.Track.Scrobble(audio.Artist, audio.Title, time.ToString(), null, (int)audio.Duration.TotalSeconds);

            return true;
        }

        public async Task<bool> UpdateNowPlaying(IAudio audio)
        {
            await _lastFm.Track.UpdateNowPlaying(audio.Artist, audio.Title, null, (int)audio.Duration.TotalSeconds);

            return true;
        }
    }
}
