using System.Windows.Input;
using Windows.UI.Xaml.Controls;

namespace Meridian.Controls
{
    /// <summary>
    /// Toolbar button
    /// </summary>
    public class ToolbarButton : ToolbarItem
    {
        public ICommand Command { get; set; }

        public object CommandParameter { get; set; }

        public IconElement Icon { get; set; }
    }
}
