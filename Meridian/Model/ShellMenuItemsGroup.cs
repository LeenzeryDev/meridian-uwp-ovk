using System.Collections.Generic;

namespace Meridian.Model
{
    public class ShellMenuItemsGroup
    {
        public string Title { get; set; }

        public List<ShellMenuItem> Items { get; set; } = new List<ShellMenuItem>();
    }
}
