using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;

namespace Meridian.Converters
{
    public class LyricActiveForegroundConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            bool isActive = value is bool && (bool)value;
            var key = isActive ? "SystemControlForegroundAccentBrush" : "ApplicationForegroundThemeBrush";

            if (Application.Current != null && Application.Current.Resources != null && Application.Current.Resources.ContainsKey(key))
            {
                return Application.Current.Resources[key] as Brush;
            }

            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotImplementedException();
        }
    }
}
