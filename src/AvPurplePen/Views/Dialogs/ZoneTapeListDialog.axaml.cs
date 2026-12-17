// ZoneTapeListDialog.axaml.cs (PurplePenZones fork)
//
// Code-behind for the tape list. The lists are data-bound to ZoneTapeListDialogViewModel;
// this file copies the list as text to the clipboard and handles OK and Cancel.

using System;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    public partial class ZoneTapeListDialog : Window
    {
        public ZoneTapeListDialog()
        {
            InitializeComponent();
        }

        private async void CopyButton_Click(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not ZoneTapeListDialogViewModel vm)
                return;
            try {
                IClipboard? clipboard = GetTopLevel(this)?.Clipboard;
                if (clipboard != null)
                    await clipboard.SetTextAsync(vm.ReportText);
            }
            catch (Exception) {
                // Clipboard access can fail if another application is holding it open.
            }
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
