// Zones and corridors for PurplePen (PurplePenZones fork).
// ViewModel for the overview of everything in the zone layer: corridors, zones, starts and
// finishes, and function places. Each row can be shown on the map, edited or removed; the dialog
// closes with the chosen action, which MainWindowViewModel carries out.

using System;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using PurplePen.Zones;

namespace PurplePen.ViewModels
{
    public enum ZoneOverviewAction { None, Show, Properties, Delete }

    public class ZoneOverviewRow
    {
        public string Type { get; init; } = "";
        public string Name { get; init; } = "";
        public string Info { get; init; } = "";
        public ZoneObjectRef Object { get; init; }
        public IRelayCommand? ShowCommand { get; set; }
        public IRelayCommand? PropertiesCommand { get; set; }
        public IRelayCommand? DeleteCommand { get; set; }
    }

    public class ZoneOverviewDialogViewModel : ViewModelBase
    {
        public ObservableCollection<ZoneOverviewRow> Rows { get; } = new ObservableCollection<ZoneOverviewRow>();
        public bool IsEmpty => Rows.Count == 0;

        public ZoneOverviewAction ChosenAction { get; private set; }
        public ZoneObjectRef? ChosenObject { get; private set; }

        /// <summary>Raised when a row's button is pressed; the dialog then closes.</summary>
        public event EventHandler? CloseRequested;

        static readonly CultureInfo swedish = CultureInfo.GetCultureInfo("sv-SE");

        public static ZoneOverviewDialogViewModel Create(ZoneData data, double mapScale)
        {
            ZoneOverviewDialogViewModel vm = new ZoneOverviewDialogViewModel();
            string Area(PointF[] points) => mapScale > 0 && points.Length >= 3
                ? ZoneInfo.FormatArea(ZoneGeometry.MapMmToMeters(1, mapScale) * ZoneGeometry.MapMmToMeters(1, mapScale) * Math.Abs(ZoneGeometry.Area(points)))
                : "";

            foreach (Corridor c in data.Corridors.OrderBy(c => c.Level)) {
                ZoneObjectRef r = new ZoneObjectRef(ZoneObjectKind.Corridor, c.Id);
                string info = Area(c.Points) + (c.Hidden ? ", dolt" : "") +
                              $", {c.StartIds.Count} start, {c.FinishIds.Count} mål";
                vm.Add("Stråk, " + ZoneInfo.LevelName(c.Level).ToLower(swedish), ZoneInfo.ObjectName(data, r), info.TrimStart(',', ' '), r);
            }
            foreach (Zone z in data.Zones) {
                ZoneObjectRef r = new ZoneObjectRef(ZoneObjectKind.Zone, z.Id);
                string type = z.IsLine ? ZoneInfo.ParkingLayoutName(z.ParkingLayout) : ZoneInfo.KindName(z.Kind);
                string info = z.IsLine
                    ? (mapScale > 0 ? ZoneInfo.FormatMeters(ZoneGeometry.MapMmToMeters(ZoneGeometry.PolylineLength(z.Points), mapScale)) : "")
                    : Area(z.Points);
                vm.Add(type, string.IsNullOrWhiteSpace(z.Name) ? "" : z.Name.Trim(), info, r);
            }
            foreach (CorridorTerminal t in data.Terminals) {
                ZoneObjectRef r = new ZoneObjectRef(ZoneObjectKind.Terminal, t.Id);
                int users = data.Corridors.Count(c => c.StartIds.Contains(t.Id) || c.FinishIds.Contains(t.Id));
                string info = users == 0 ? "används inte" : $"{users} stråk";
                StartPlace at = t.IsFinish ? null : StartPlaces.At(data, t.Location, mapScale > 0 ? 50 * 1000 / mapScale : 5);
                if (at != null)
                    info = "vid " + StartPlaces.Title(at) + ", " + info;
                vm.Add(t.IsFinish ? "Mål för stråk" : "Start för stråk", t.Name ?? "", info, r);
            }
            foreach (StartPlace sp in data.StartPlaces.Where(s => s.HasNumber)) {
                ZoneObjectRef r = new ZoneObjectRef(ZoneObjectKind.StartRoute, sp.ControlId);
                vm.Add("Startplats " + sp.Number.Trim(), sp.Name ?? "", StartPlaces.WalkText(StartPlaces.Walk(data, sp, mapScale)), r);
            }
            foreach (Facility f in data.Facilities) {
                ZoneObjectRef r = new ZoneObjectRef(ZoneObjectKind.Facility, f.Id);
                vm.Add("Funktionsplats, " + ZoneInfo.FacilityKindName(f.Kind).ToLower(swedish), f.Name ?? "", "", r);
            }
            return vm;
        }

        private void Add(string type, string name, string info, ZoneObjectRef obj)
        {
            ZoneOverviewRow row = new ZoneOverviewRow { Type = type, Name = name, Info = info, Object = obj };
            row.ShowCommand = new RelayCommand(() => Choose(ZoneOverviewAction.Show, obj));
            row.PropertiesCommand = new RelayCommand(() => Choose(ZoneOverviewAction.Properties, obj));
            row.DeleteCommand = new RelayCommand(() => Choose(ZoneOverviewAction.Delete, obj));
            Rows.Add(row);
        }

        private void Choose(ZoneOverviewAction action, ZoneObjectRef obj)
        {
            ChosenAction = action;
            ChosenObject = obj;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
