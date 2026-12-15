// ZoneReportDialog.axaml.cs (PurplePenZones fork)
//
// Code-behind for the read-only report window: sets the title and closes on the button.

using Avalonia.Controls;
using Avalonia.Interactivity;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    public partial class ZoneReportDialog : Window
    {
        public ZoneReportDialog()
        {
            InitializeComponent();
            Opened += (s, e) => {
                if (DataContext is ZoneReportDialogViewModel vm && !string.IsNullOrEmpty(vm.Title))
                    Title = vm.Title;
            };
        }

        private void CloseButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(true);
        }
    }
}
