using Jupiter.Mvvm;
using System;

namespace Meridian.Model
{
    public class LyricLine : BindableBase
    {
        private bool _isActive;
        private bool _isPast;

        public TimeSpan Timestamp { get; set; }

        public string Text { get; set; }

        public bool IsActive
        {
            get { return _isActive; }
            set
            {
                if (Set(ref _isActive, value))
                {
                    RaisePropertyChanged(nameof(LineOpacity));
                    RaisePropertyChanged(nameof(LineFontSize));
                    RaisePropertyChanged(nameof(ActiveBarOpacity));
                }
            }
        }

        public bool IsPast
        {
            get { return _isPast; }
            set
            {
                if (Set(ref _isPast, value))
                {
                    RaisePropertyChanged(nameof(LineOpacity));
                }
            }
        }

        public double LineOpacity => IsActive ? 1.0 : (IsPast ? 0.34 : 0.62);

        public double LineFontSize => 19.0;

        public double ActiveBarOpacity => IsActive ? 1.0 : 0.0;
    }
}
