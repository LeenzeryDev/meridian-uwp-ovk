using System;

namespace Meridian.Controls
{
    public interface IPopupContent
    {
        event EventHandler<object> CloseRequested;
    }
}
