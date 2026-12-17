// Zones and corridors for PurplePen (PurplePenZones fork).
// ViewModel for the tape list: meters of tape per taped zone, rows entered by hand (such as the
// finish funnel, which isn't drawn exactly), and the total per kind of tape with what to order.

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.Zones;

namespace PurplePen.ViewModels
{
    public class ZoneTapeZoneRow
    {
        public string Name { get; init; } = "";
        public string Kind { get; init; } = "";
        public string Tape { get; init; } = "";
        public string Meters { get; init; } = "";
    }

    public class ZoneTapeSummaryRow
    {
        public string Tape { get; init; } = "";
        public string FromZones { get; init; } = "";
        public string Entered { get; init; } = "";
        public string Total { get; init; } = "";
        public string ToOrder { get; init; } = "";
    }

    public partial class ZoneTapeManualRow : ObservableObject
    {
        [ObservableProperty] private string description = "";
        [ObservableProperty] private string tapeType = "";
        [ObservableProperty] private string metersText = "";
        [ObservableProperty] private bool metersInvalid;

        public IRelayCommand? RemoveCommand { get; set; }
        internal System.Action? Changed;

        partial void OnDescriptionChanged(string value) => Changed?.Invoke();
        partial void OnTapeTypeChanged(string value) => Changed?.Invoke();
        partial void OnMetersTextChanged(string value) => Changed?.Invoke();

        /// <summary>The meters typed, 0 if empty; null if not a number.</summary>
        public double? Meters
        {
            get {
                if (string.IsNullOrWhiteSpace(MetersText))
                    return 0;
                string t = MetersText.Trim();
                if (t.EndsWith("m"))
                    t = t.Substring(0, t.Length - 1).Trim();
                return double.TryParse(t.Replace(" ", "").Replace(',', '.'), System.Globalization.NumberStyles.Float,
                                       System.Globalization.CultureInfo.InvariantCulture, out double m) && m >= 0 ? m : null;
            }
        }
    }

    public partial class ZoneTapeListDialogViewModel : ViewModelBase
    {
        public ObservableCollection<ZoneTapeZoneRow> ZoneRows { get; } = new ObservableCollection<ZoneTapeZoneRow>();
        public ObservableCollection<ZoneTapeManualRow> ManualRows { get; } = new ObservableCollection<ZoneTapeManualRow>();
        public ObservableCollection<ZoneTapeSummaryRow> SummaryRows { get; } = new ObservableCollection<ZoneTapeSummaryRow>();

        [ObservableProperty] private string reportText = "";
        [ObservableProperty] private bool hasNoTapedZones;

        public string MarginText => $"Att beställa: totalen plus {TapeList.OrderMargin * 100:0} %, uppåt till hela 50 m.";

        private ZoneData data = new ZoneData();
        private double mapScale;
        private string eventTitle = "";

        public bool CanApply => ManualRows.All(r => !r.MetersInvalid);

        public static ZoneTapeListDialogViewModel Create(ZoneData data, double mapScale, string eventTitle)
        {
            ZoneTapeListDialogViewModel vm = new ZoneTapeListDialogViewModel { data = data, mapScale = mapScale, eventTitle = eventTitle ?? "" };
            foreach ((Zone zone, double meters) in TapeList.PerZone(data, mapScale)) {
                vm.ZoneRows.Add(new ZoneTapeZoneRow {
                    Name = ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Zone, zone.Id)),
                    Kind = zone.Kind == ZoneKind.GameRefugeTapedIntermittent ? "Glest snitslad" : "Snitslad",
                    Tape = zone.TapeType ?? "",
                    Meters = ZoneInfo.FormatMeters(meters),
                });
            }
            vm.HasNoTapedZones = vm.ZoneRows.Count == 0;
            foreach (ManualTapeItem item in data.ManualTape)
                vm.AddRow(item.Description, item.TapeType, item.Meters > 0 ? item.Meters.ToString("0", System.Globalization.CultureInfo.InvariantCulture) : "");
            vm.Recompute();
            return vm;
        }

        private void AddRow(string description, string tapeType, string metersText)
        {
            ZoneTapeManualRow row = new ZoneTapeManualRow { Description = description, TapeType = tapeType, MetersText = metersText };
            row.RemoveCommand = new RelayCommand(() => { ManualRows.Remove(row); Recompute(); });
            row.Changed = Recompute;
            ManualRows.Add(row);
        }

        [RelayCommand]
        private void AddManualRow()
        {
            AddRow("", "", "");
            Recompute();
        }

        /// <summary>A row for the finish funnel, which is taped but not drawn exactly on the map.</summary>
        [RelayCommand]
        private void AddFinishFunnel()
        {
            AddRow("Spurtfålla", "", "");
            Recompute();
        }

        private List<ManualTapeItem> ManualItems()
        {
            return ManualRows.Select(r => new ManualTapeItem {
                Description = r.Description.Trim(), TapeType = r.TapeType.Trim(), Meters = r.Meters ?? 0
            }).ToList();
        }

        private void Recompute()
        {
            foreach (ZoneTapeManualRow row in ManualRows)
                row.MetersInvalid = row.Meters == null;

            List<ManualTapeItem> manual = ManualItems();
            SummaryRows.Clear();
            foreach (TapeListLine line in TapeList.Compute(data, mapScale, manual.Where(m => m.Meters > 0))) {
                SummaryRows.Add(new ZoneTapeSummaryRow {
                    Tape = string.IsNullOrWhiteSpace(line.TapeType) ? "Ej angiven" : line.TapeType,
                    FromZones = ZoneInfo.FormatMeters(line.MetersFromZones),
                    Entered = ZoneInfo.FormatMeters(line.MetersEntered),
                    Total = ZoneInfo.FormatMeters(line.TotalMeters),
                    ToOrder = ZoneInfo.FormatMeters(TapeList.MetersToOrder(line.TotalMeters)),
                });
            }
            ReportText = TapeList.Report(data, mapScale, manual, eventTitle);
            OnPropertyChanged(nameof(CanApply));
        }

        /// <summary>Saves the rows entered by hand. Call inside an undoable command.</summary>
        public void ApplyTo(ZoneStore store)
        {
            ZoneData newData = store.Data.Clone();
            newData.ManualTape = ManualItems().Where(m => m.Meters > 0 || m.Description.Length > 0 || m.TapeType.Length > 0).ToList();
            store.ReplaceAll(newData);
        }
    }
}
