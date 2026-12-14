using System;
using Windows.UI.Text;
using Windows.UI.Xaml.Data;

namespace Meridian.Converters
{
    public class LyricActiveFontWeightConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            bool isActive = value is bool && (bool)value;
            return isActive ? FontWeights.SemiBold : FontWeights.Normal;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotImplementedException();
        }
    }
}
