// ZoneStartPlacesDialog.axaml.cs (PurplePenZones fork)
//
// Code-behind for the start places dialog. The rows are data-bound to
// ZoneStartPlacesDialogViewModel; this file handles OK and Cancel.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AvPurplePen.Views
{
    public partial class ZoneStartPlacesDialog : Window
    {
        public ZoneStartPlacesDialog()
        {
            InitializeComponent();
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
