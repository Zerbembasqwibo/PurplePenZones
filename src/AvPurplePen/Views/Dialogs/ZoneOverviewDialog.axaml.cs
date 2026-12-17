// ZoneOverviewDialog.axaml.cs (PurplePenZones fork)
//
// Code-behind for the overview of zones and corridors. The list is data-bound to
// ZoneOverviewDialogViewModel. A row's button chooses an action in the ViewModel, which asks the
// window to close; the caller then carries out the action. "Stäng" closes without an action.

using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    public partial class ZoneOverviewDialog : Window
    {
        ZoneOverviewDialogViewModel? subscribed;

        public ZoneOverviewDialog()
        {
            InitializeComponent();
            DataContextChanged += (s, e) => {
                if (subscribed != null)
                    subscribed.CloseRequested -= OnCloseRequested;
                subscribed = DataContext as ZoneOverviewDialogViewModel;
                if (subscribed != null)
                    subscribed.CloseRequested += OnCloseRequested;
            };
        }

        void OnCloseRequested(object? sender, EventArgs e)
        {
            Close(true);
        }

        private void CloseButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(false);
        }
    }
}
