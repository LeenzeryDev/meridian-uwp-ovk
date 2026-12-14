using System;
using System.Collections.Generic;
using Windows.UI.Xaml;

namespace Meridian.Controls
{
    /// <summary>
    /// Control for picking items in toolbar
    /// </summary>
    public class ToolbarPicker : ToolbarItem
    {
        public List<ToolbarButton> Items { get; set; } = new List<ToolbarButton>();

        // Using a DependencyProperty as the backing store for SelectedItem.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty SelectedItemProperty =
            DependencyProperty.Register("SelectedItem", typeof(ToolbarButton), typeof(ToolbarPicker), new PropertyMetadata(null, (d, e) =>
            {
                var control = (ToolbarPicker)d;

                control.OnSelectedItemChanged?.Invoke(control.Items.IndexOf(e.NewValue as ToolbarButton));
            }));

        public ToolbarButton SelectedItem
        {
            get { return (ToolbarButton)GetValue(SelectedItemProperty); }
            set { SetValue(SelectedItemProperty, value); }
        }

        public Action<int> OnSelectedItemChanged;
    }
}
