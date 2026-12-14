using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace DeezerLib.Core
{
    /// <summary>
    /// An object that performs HTTP requests to the Deezer public API.
    /// </summary>
    internal static class CoreRequest
    {
        private static readonly HttpClient SharedHttpClient = CreateHttpClient();

        public static async Task<JObject> GetAsync(string url, Dictionary<string, string> parameters)
        {
            try
            {
                var uri = new Uri(url);
                var fullUri = GetFullUri(uri, parameters);

                Debug.WriteLine($"GET {fullUri}");

                using (var responseMessage = await SharedHttpClient.GetAsync(fullUri).ConfigureAwait(false))
                {
                    if (!responseMessage.IsSuccessStatusCode)
                        return null;

                    var content = await responseMessage.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(content))
                        return null;

                    var response = JObject.Parse(content);
                    if (response["error"] != null)
                        return null;

                    return response;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Deezer GET failed: {ex.Message}");
                return null;
            }
        }

        public static async Task<JObject> PostAsync(string url, Dictionary<string, string> parameters)
        {
            try
            {
                var uri = new Uri(url);
                Debug.WriteLine($"POST {uri}");

                var postContent = new FormUrlEncodedContent(parameters);
                postContent.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");

                using (var responseMessage = await SharedHttpClient.PostAsync(uri, postContent).ConfigureAwait(false))
                {
                    if (!responseMessage.IsSuccessStatusCode)
                        return null;

                    var content = await responseMessage.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(content))
                        return null;

                    var response = JObject.Parse(content);
                    if (response["error"] != null)
                        return null;

                    return response;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Deezer POST failed: {ex.Message}");
                return null;
            }
        }

        private static Uri GetFullUri(Uri baseUri, Dictionary<string, string> parameters)
        {
            if (parameters != null && parameters.Count > 0)
            {
                var paramStr = string.Join("&", parameters.Select(kp => $"{Uri.EscapeDataString(kp.Key)}={Uri.EscapeDataString(kp.Value ?? string.Empty)}"));

                return new Uri(string.Concat(baseUri, "?", paramStr));
            }

            return baseUri;
        }

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler();
            if (handler.SupportsAutomaticDecompression)
            {
                handler.AutomaticDecompression = DecompressionMethods.GZip |
                                                 DecompressionMethods.Deflate;
            }

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(6)
            };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Meridian-OpenVK/7.1");
            return client;
        }
    }
}
