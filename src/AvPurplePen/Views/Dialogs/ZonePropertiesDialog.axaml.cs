// ZonePropertiesDialog.axaml.cs (PurplePenZones fork)
//
// Code-behind for the properties dialog of zones and corridors. The fields are data-bound to
// ZonePropertiesDialogViewModel; this file sets the title and handles OK and Cancel.

using Avalonia.Controls;
using Avalonia.Interactivity;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    public partial class ZonePropertiesDialog : Window
    {
        public ZonePropertiesDialog()
        {
            InitializeComponent();
            Opened += ZonePropertiesDialog_Opened;
        }

        private void ZonePropertiesDialog_Opened(object? sender, System.EventArgs e)
        {
            ZonePropertiesDialogViewModel? vm = DataContext as ZonePropertiesDialogViewModel;
            Title = string.IsNullOrEmpty(vm?.Title) ? "Egenskaper" : "Egenskaper: " + vm.Title;
            nameTextBox.SelectAll();
        }

        private void OkButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(true);
        }

        private void CancelButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(false);
        }
    }
}
