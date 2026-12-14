using Jupiter.Utils.Helpers;
using MetroLog;
using MetroLog.Targets;
using System;
using System.Diagnostics;
using Windows.UI.Xaml;

namespace Meridian.Services
{
    public static class Logger
    {
        private static readonly ILogger _logger;

        static Logger()
        {
            LogManagerFactory.DefaultConfiguration.AddTarget(LogLevel.Trace, LogLevel.Fatal, new StreamingFileTarget());
            _logger = LogManagerFactory.DefaultLogManager.GetLogger<Application>();
        }

        public static void AppStart()
        {
            _logger.Info("App started. v" + AppInfoHelper.GetAppVersionString());
        }

        public static void Info(string message)
        {
            Debug.WriteLine(message);

            _logger.Info(message);
        }

        public static void Error(Exception ex, string message = null)
        {
            if (ex == null)
                ex = new Exception();

            Debug.WriteLine(message + "\r\n" + ex);

            _logger.Error(message, ex);
        }

        public static void Fatal(Exception ex, string message)
        {
            Debug.WriteLine("Fatal error: " + message + "\r\n" + ex);

            _logger.Fatal(message, ex);
        }
    }
}