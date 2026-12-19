// ZoneRadioRulesDialog.axaml.cs (PurplePenZones fork)
//
// Code-behind for the rules for radio, prewarning and liquids. OK closes only when every value
// can be read; otherwise the ViewModel's error text tells what is wrong.

using Avalonia.Controls;
using Avalonia.Interactivity;
using PurplePen.ViewModels;

namespace AvPurplePen.Views
{
    public partial class ZoneRadioRulesDialog : Window
    {
        public ZoneRadioRulesDialog()
        {
            InitializeComponent();
        }

        private void OkButton_Click(object? sender, RoutedEventArgs e)
        {
            if (DataContext is ZoneRadioRulesDialogViewModel vm && vm.ToRules() == null)
                return;
            Close(true);
        }

        private void CancelButton_Click(object? sender, RoutedEventArgs e)
        {
            Close(false);
        }
    }
}
