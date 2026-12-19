// ZoneRadioPlanDialog.axaml.cs (PurplePenZones fork)
//
// Code-behind for the planner's report. "Regler…" and "Lägg ut förslagen" choose an action in the
// ViewModel, which asks the window to close; the caller carries out the action and may open the
// report again. "Kopiera som text" puts both reports on the clipboard.

using System;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    public partial class ZoneRadioPlanDialog : Window
    {
        ZoneRadioPlanDialogViewModel? subscribed;

        public ZoneRadioPlanDialog()
        {
            InitializeComponent();
            DataContextChanged += (s, e) => {
                if (subscribed != null)
                    subscribed.CloseRequested -= OnCloseRequested;
                subscribed = DataContext as ZoneRadioPlanDialogViewModel;
                if (subscribed != null)
                    subscribed.CloseRequested += OnCloseRequested;
            };
        }

        void OnCloseRequested(object? sender, EventArgs e)
        {
            Close(true);
        }

        private async void CopyButton_Click(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not ZoneRadioPlanDialogViewModel vm)
                return;
            try {
                IClipboard? clipboard = GetTopLevel(this)?.Clipboard;
                if (clipboard != null)
                    await clipboard.SetTextAsync(vm.FullText);
            }
            catch (Exception) {
                // Clipboard access can fail if another application is holding it open.
            }
        }

        private void CloseButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(false);
        }
    }
}
