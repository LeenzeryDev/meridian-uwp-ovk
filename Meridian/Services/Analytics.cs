using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace Meridian.Services
{
    public static class Analytics
    {
        public static void TrackPageView(Type pageType)
        {
            if (pageType == null)
                return;

            TrackEvent("View/" + pageType.Name);
        }

        public static void TrackEvent(string eventName, Dictionary<string, object> parameters = null)
        {
            string jsonData = parameters != null ? JsonConvert.SerializeObject(parameters) : null;

            Logger.Info("Analytics: " + eventName + (jsonData != null ? " data: " + jsonData : string.Empty));
        }

        public static void TrackEvent(AnalyticsEvent e, Dictionary<string, object> parameters = null)
        {
            TrackEvent(e.ToString(), parameters);
        }
    }
}