using GalaSoft.MvvmLight.Ioc;
using Meridian.Model;
using OpenVkNetApi;
using OpenVkNetApi.Models.Audio;
using OpenVkNetApi.Models.RequestParameters.Audio;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Meridian.Services.Discovery
{
    public class MusicResolveService
    {
        private OpenVkApi _openVkApi => SimpleIoc.Default.GetInstance<OpenVkApi>();

        public MusicResolveService()
        {
        }

        public async Task<AudioVk> ResolveTrack(string title, string artist, TimeSpan duration, CancellationToken cancellationToken)
        {
            var audios = await SearchAudio(artist + " - " + title, 50, 0);

            if (cancellationToken.IsCancellationRequested)
                return null;

            if (audios != null && audios.Count > 0)
            {
                var filtered = audios.Where(x => Math.Abs((TimeSpan.FromSeconds(x.Duration ?? 0) - duration).TotalSeconds) < 5).ToList();

                var audio = filtered.FirstOrDefault(x => string.Equals(x.Title?.Trim(), title, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Artist?.Trim(), artist, StringComparison.OrdinalIgnoreCase));
                if (audio == null)
                    audio = filtered.FirstOrDefault(x => string.Equals(x.Artist?.Trim(), artist, StringComparison.OrdinalIgnoreCase) && (x.Title?.Trim().StartsWith(title, StringComparison.OrdinalIgnoreCase) ?? false));

                if (audio == null)
                {
                    var matches = filtered.Where(a => a.Title != null && a.Title.ToLower().Contains(title.ToLower())).ToList();

                    audio = matches.FirstOrDefault(x => x.Artist != null && x.Artist.ToLower().Contains(artist.ToLower()));

                    if (audio == null && (artist.Contains(", ") || artist.Contains(" ft. ") || artist.Contains(" ft ") || artist.Contains(" feat ")))
                    {
                        var artists = artist.Split(new[] { ", ", " ft. ", " ft ", " feat " },
                            StringSplitOptions.RemoveEmptyEntries);

                        audio = matches.FirstOrDefault(a => a.Artist != null && artists.Any(x => a.Artist.Trim().ToLower().Contains(x.Trim().ToLower())));
                    }
                }

                if (audio == null)
                    return null;

                return new AudioVk(audio);
            }
            else
            {
                bool searchAgain = false;
                if (artist.Contains("(") && artist.Contains(")"))
                {
                    artist = artist.Substring(0, artist.IndexOf("(")) + artist.Substring(artist.LastIndexOf(")") + 1);
                    searchAgain = true;
                }

                if (title.Contains("(") && title.Contains(")"))
                {
                    title = title.Substring(0, title.IndexOf("(")) + title.Substring(title.LastIndexOf(")") + 1);
                    searchAgain = true;
                }

                if (artist.Contains(", "))
                {
                    var artists = artist.Split(new[] { ", ", " ft. ", " ft ", " feat " },
                            StringSplitOptions.RemoveEmptyEntries);
                    artist = artists[0];
                    searchAgain = true;
                }

                if (searchAgain && !cancellationToken.IsCancellationRequested)
                    return await ResolveTrack(title, artist, duration, cancellationToken);
            }

            return null;
        }

        private async Task<List<Audio>> SearchAudio(string query, int count = 0, int offset = 0)
        {
            try
            {
                var response = await _openVkApi.Audio.SearchAsync(new AudioSearchParams
                {
                    Query = query,
                    Count = count > 0 ? count : 30,
                    Offset = offset
                });

                return response?.Items;
            }
            catch
            {
                return null;
            }
        }
    }
}