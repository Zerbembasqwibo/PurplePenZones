// Zones and corridors for PurplePen (PurplePenZones fork).
// Commands of the "Zones and corridors" menu. The menu items pass the kind or level as text,
// in the same form as in the event file (e.g. "game-refuge-taped-continuous", "orange").

using CommunityToolkit.Mvvm.Input;
using PurplePen.Zones;

namespace PurplePen.ViewModels
{
    public partial class MainWindowViewModel
    {
        [RelayCommand]
        private void AddZone(string? kindText)
        {
            if (controller == null || kindText == null) { return; }
            if (ZoneKindInfo.TryParseFileText(kindText, out ZoneKind kind))
                ZoneCommands.BeginAddZone(controller, kind);
        }

        [RelayCommand]
        private void AddParkingLine(string? layoutText)
        {
            if (controller == null || layoutText == null) { return; }
            if (ZoneKindInfo.TryParseParkingLayout(layoutText, out ParkingLayout layout))
                ZoneCommands.BeginAddParkingLine(controller, layout);
        }

        [RelayCommand]
        private void AddCorridor(string? levelText)
        {
            if (controller == null || levelText == null) { return; }
            if (DifficultyLevelInfo.TryParseFileText(levelText, out DifficultyLevel level))
                ZoneCommands.BeginAddCorridor(controller, level);
        }

        [RelayCommand]
        private void AddCorridorStart()
        {
            if (controller == null) { return; }
            ZoneCommands.BeginAddTerminal(controller, false);
        }

        [RelayCommand]
        private void AddCorridorFinish()
        {
            if (controller == null) { return; }
            ZoneCommands.BeginAddTerminal(controller, true);
        }

        [RelayCommand]
        private void DeleteZoneObject()
        {
            if (controller == null) { return; }
            ZoneCommands.BeginDelete(controller);
        }
    }
}
