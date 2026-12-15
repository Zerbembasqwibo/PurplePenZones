// ZoneClassesDialog.axaml.cs (PurplePenZones fork)
//
// Code-behind for the dialog with competition classes. The rows are data-bound to
// ZoneClassesDialogViewModel; this file handles OK and Cancel.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AvPurplePen.Views
{
    public partial class ZoneClassesDialog : Window
    {
        public ZoneClassesDialog()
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
