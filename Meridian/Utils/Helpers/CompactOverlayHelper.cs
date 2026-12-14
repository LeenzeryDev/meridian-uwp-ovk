using Jupiter.Utils.Helpers;
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.UI.ViewManagement;

namespace Meridian.Utils.Helpers
{
    /// <summary>
    /// Desktop CompactOverlay (Picture-in-Picture / Always-on-Top) helper.
    /// Strictly guarded with ApiInformation so Windows 10 Mobile / 10.0.14393.0 never touches 15063+ APIs.
    /// </summary>
    public static class CompactOverlayHelper
    {
        private static bool? _isApiAvailable;

        public static bool IsSupported
        {
            get
            {
                if (DeviceHelper.IsMobile())
                    return false;

                if (!IsCompactOverlayApiPresent())
                    return false;

                try
                {
                    return IsViewModeSupportedInternal();
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool IsCompactOverlay
        {
            get
            {
                if (!IsSupported)
                    return false;

                try
                {
                    return IsCurrentlyCompactOverlayInternal();
                }
                catch
                {
                    return false;
                }
            }
        }

        public static async Task<bool> ToggleAsync()
        {
            if (!IsSupported)
                return false;

            try
            {
                return await ToggleInternalAsync();
            }
            catch
            {
                return false;
            }
        }

        public static async Task<bool> ExitAsync()
        {
            if (!IsCompactOverlay)
                return true;

            try
            {
                return await ExitInternalAsync();
            }
            catch
            {
                return false;
            }
        }

        private static bool IsCompactOverlayApiPresent()
        {
            if (_isApiAvailable.HasValue)
                return _isApiAvailable.Value;

            try
            {
                _isApiAvailable =
                    ApiInformation.IsMethodPresent("Windows.UI.ViewManagement.ApplicationView", "IsViewModeSupported") &&
                    ApiInformation.IsMethodPresent("Windows.UI.ViewManagement.ApplicationView", "TryEnterViewModeAsync") &&
                    ApiInformation.IsEnumNamedValuePresent("Windows.UI.ViewManagement.ApplicationViewMode", "CompactOverlay");
            }
            catch
            {
                _isApiAvailable = false;
            }

            return _isApiAvailable.Value;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsViewModeSupportedInternal()
        {
            return ApplicationView.GetForCurrentView().IsViewModeSupported(ApplicationViewMode.CompactOverlay);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsCurrentlyCompactOverlayInternal()
        {
            return ApplicationView.GetForCurrentView().ViewMode == ApplicationViewMode.CompactOverlay;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static async Task<bool> ToggleInternalAsync()
        {
            var view = ApplicationView.GetForCurrentView();
            if (view.ViewMode == ApplicationViewMode.CompactOverlay)
            {
                return await view.TryEnterViewModeAsync(ApplicationViewMode.Default);
            }

            var preferences = ViewModePreferences.CreateDefault(ApplicationViewMode.CompactOverlay);
            preferences.CustomSize = new Size(320, 360);
            return await view.TryEnterViewModeAsync(ApplicationViewMode.CompactOverlay, preferences);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static async Task<bool> ExitInternalAsync()
        {
            var view = ApplicationView.GetForCurrentView();
            return await view.TryEnterViewModeAsync(ApplicationViewMode.Default);
        }
    }
}
