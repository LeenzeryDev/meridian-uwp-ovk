using DeezerLib.Core;
using DeezerLib.Data;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace DeezerLib
{
    public class Deezer
    {
        private const string ApiBaseUrl = "https://api.deezer.com";

        internal string AppId { get; set; }

        internal string SecretKey { get; set; }

        public Deezer(string appId = null, string secretKey = null)
        {
            AppId = appId;
            SecretKey = secretKey;
        }

        public async Task<List<DeezerArtist>> SearchArtists(string query, int limit = 0)
        {
            if (string.IsNullOrWhiteSpace(query))
                return null;

            var p = new Dictionary<string, string>
            {
                ["q"] = query
            };

            if (limit > 0)
                p["limit"] = limit.ToString();

            var response = await CoreRequest.GetAsync($"{ApiBaseUrl}/search/artist", p).ConfigureAwait(false);

            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerArtist>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerAlbum>> SearchAlbums(string query, int limit = 0)
        {
            if (string.IsNullOrWhiteSpace(query))
                return null;

            var p = new Dictionary<string, string>
            {
                ["q"] = query
            };

            if (limit > 0)
                p["limit"] = limit.ToString();

            var response = await CoreRequest.GetAsync($"{ApiBaseUrl}/search/album", p).ConfigureAwait(false);

            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerAlbum>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerTrack>> SearchTracks(string query, int limit = 10)
        {
            if (string.IsNullOrWhiteSpace(query))
                return null;

            var p = new Dictionary<string, string>
            {
                ["q"] = query
            };

            if (limit > 0)
                p["limit"] = limit.ToString();

            var response = await CoreRequest.GetAsync($"{ApiBaseUrl}/search/track", p).ConfigureAwait(false);

            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerTrack>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerTrack>> GetAlbumTracks(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            var p = new Dictionary<string, string>();

            var response = await CoreRequest.GetAsync($"{ApiBaseUrl}/album/{id}/tracks", p).ConfigureAwait(false);

            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerTrack>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerTrack>> GetArtistTopTracks(string id, int limit = 0, int index = 0)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            var p = new Dictionary<string, string>();

            if (limit > 0)
                p["limit"] = limit.ToString();

            if (index > 0)
                p["index"] = index.ToString();

            var response = await CoreRequest.GetAsync($"{ApiBaseUrl}/artist/{id}/top", p).ConfigureAwait(false);

            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerTrack>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerArtist>> GetArtistRelated(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            var p = new Dictionary<string, string>();

            var response = await CoreRequest.GetAsync($"{ApiBaseUrl}/artist/{id}/related", p).ConfigureAwait(false);

            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerArtist>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerAlbum>> GetArtistAlbums(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            var p = new Dictionary<string, string>();

            var response = await CoreRequest.GetAsync($"{ApiBaseUrl}/artist/{id}/albums", p).ConfigureAwait(false);

            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerAlbum>>(response["data"].ToString());
            }

            return null;
        }
    }
}