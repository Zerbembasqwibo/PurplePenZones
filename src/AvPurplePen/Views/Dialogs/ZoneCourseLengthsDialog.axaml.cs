// ZoneCourseLengthsDialog.axaml.cs (PurplePenZones fork)
//
// Code-behind for the dialog with target course lengths from km-times. Data-bound to
// ZoneCourseLengthsDialogViewModel; this file handles OK and Cancel.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AvPurplePen.Views
{
    public partial class ZoneCourseLengthsDialog : Window
    {
        public ZoneCourseLengthsDialog()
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
