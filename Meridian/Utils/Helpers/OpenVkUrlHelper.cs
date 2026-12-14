using OpenVkNetApi;
using OpenVkNetApi.Utils;
using System;

namespace Meridian.Utils.Helpers
{
    public static class OpenVkUrlHelper
    {
        public const string DefaultInstanceUrl = "https://openvk.org";

        public static string NormalizeInstanceUrl(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return DefaultInstanceUrl;

            var value = input.Trim();

            if (!value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                value = "https://" + value;
            }

            if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
                (uri.Scheme == "http" || uri.Scheme == "https"))
            {
                return $"{uri.Scheme}://{uri.Authority}{uri.AbsolutePath}".TrimEnd('/');
            }

            return value.TrimEnd('/');
        }

        public static bool IsValidInstanceUrl(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return false;

            var normalized = NormalizeInstanceUrl(input);
            return Uri.TryCreate(normalized, UriKind.Absolute, out var uri) &&
                   (uri.Scheme == "http" || uri.Scheme == "https") &&
                   !string.IsNullOrWhiteSpace(uri.Host);
        }

        public static string ResolveAbsoluteUrl(OpenVkApi api, string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return null;

            var trimmed = url.Trim();

            if (trimmed.StartsWith("ms-appx://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("ms-appdata://", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }

            if (api != null)
            {
                var resolved = api.ResolveAbsoluteUrl(trimmed);
                if (!string.IsNullOrWhiteSpace(resolved))
                    return resolved;
            }

            if (trimmed.StartsWith("//"))
            {
                var baseUrl = NormalizeInstanceUrl(AppState.InstanceUrl);
                var scheme = baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "http:" : "https:";
                return scheme + trimmed;
            }

            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var absUri))
                return absUri.AbsoluteUri;

            var normalizedBase = NormalizeInstanceUrl(AppState.InstanceUrl) + "/";
            if (Uri.TryCreate(new Uri(normalizedBase), trimmed, out var combined))
                return combined.AbsoluteUri;

            return trimmed;
        }

        public static Uri ResolveAbsoluteUri(OpenVkApi api, string url)
        {
            var resolved = ResolveAbsoluteUrl(api, url);
            if (!string.IsNullOrWhiteSpace(resolved) && Uri.TryCreate(resolved, UriKind.Absolute, out var uri))
                return uri;

            return null;
        }

        public static bool IsInvalidTokenError(OvkApiException ex)
        {
            return ex != null && (ex.ErrorCode == 5 || string.Equals(ex.OAuthError, "invalid_token", StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsTwoFactorRequiredError(OvkApiException ex)
        {
            if (ex == null)
                return false;

            return string.Equals(ex.OAuthError, "need_validation", StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrWhiteSpace(ex.ValidationType)
                || ex.ErrorCode == 17;
        }
    }
}
