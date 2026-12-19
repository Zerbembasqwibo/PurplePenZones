// Zones and corridors for PurplePen (PurplePenZones fork).
// ViewModel for the start places: number, name and classes of each start, the walk from the
// arena with its limit, the walk on the other stages of the week, and the limits themselves.

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.Zones;

namespace PurplePen.ViewModels
{
    public partial class ZoneStartPlaceRow : ObservableObject
    {
        public int TerminalId { get; init; }
        [ObservableProperty] private string number = "";
        [ObservableProperty] private string name = "";
        [ObservableProperty] private string classes = "";
        [ObservableProperty] private string otherStages = "";
        [ObservableProperty] private string walkText = "";
        [ObservableProperty] private bool isTooLong;
        [ObservableProperty] private int classCount;
        public IRelayCommand? StraightenCommand { get; set; }
        internal bool Straighten;
        internal System.Action? Changed;

        partial void OnNumberChanged(string value) => Changed?.Invoke();
        partial void OnClassesChanged(string value) => Changed?.Invoke();
        partial void OnOtherStagesChanged(string value) => Changed?.Invoke();
        partial void OnNameChanged(string value) => Changed?.Invoke();
    }

    public partial class ZoneStartLimitRow : ObservableObject
    {
        [ObservableProperty] private string number = "";
        [ObservableProperty] private string maxWeek = "";
        internal System.Action? Changed;
        partial void OnMaxWeekChanged(string value) => Changed?.Invoke();
        partial void OnNumberChanged(string value) => Changed?.Invoke();
    }

    public partial class ZoneStartPlacesDialogViewModel : ViewModelBase
    {
        static readonly CultureInfo swedish = CultureInfo.GetCultureInfo("sv-SE");

        public ObservableCollection<ZoneStartPlaceRow> Rows { get; } = new ObservableCollection<ZoneStartPlaceRow>();
        public ObservableCollection<ZoneStartLimitRow> Limits { get; } = new ObservableCollection<ZoneStartLimitRow>();
        [ObservableProperty] private string maxStagePercent = "";
        [ObservableProperty] private bool hasNoStarts;
        [ObservableProperty] private bool hasNoArena;
        [ObservableProperty] private string unplacedClasses = "";

        private ZoneData data = new ZoneData();
        private double mapScale;
        private bool loading;

        public static ZoneStartPlacesDialogViewModel Create(ZoneData data, double mapScale)
        {
            ZoneStartPlacesDialogViewModel vm = new ZoneStartPlacesDialogViewModel { data = data.Clone(), mapScale = mapScale, loading = true };
            foreach (CorridorTerminal t in vm.data.Terminals.Where(t => !t.IsFinish)) {
                ZoneStartPlaceRow row = new ZoneStartPlaceRow {
                    TerminalId = t.Id, Number = t.StartNumber, Name = t.Name, Classes = t.StartClasses,
                    OtherStages = t.OtherStagesMeters.HasValue ? t.OtherStagesMeters.Value.ToString("0", CultureInfo.InvariantCulture) : "",
                };
                row.Changed = vm.Recompute;
                row.StraightenCommand = new RelayCommand(() => { row.Straighten = true; vm.Recompute(); });
                vm.Rows.Add(row);
            }
            vm.HasNoStarts = vm.Rows.Count == 0;
            vm.HasNoArena = !vm.data.Zones.Any(z => z.Kind == ZoneKind.Arena && !z.IsLine);
            vm.LoadLimits(vm.data.StartRules);
            vm.loading = false;
            vm.Recompute();
            return vm;
        }

        private void LoadLimits(StartPlaceRules rules)
        {
            loading = true;
            MaxStagePercent = rules.MaxStagePercent.ToString("0.##", swedish);
            Limits.Clear();
            foreach ((string number, double meters) in rules.MaxWeekMeters) {
                ZoneStartLimitRow row = new ZoneStartLimitRow { Number = number, MaxWeek = meters.ToString("0", CultureInfo.InvariantCulture) };
                row.Changed = Recompute;
                Limits.Add(row);
            }
            loading = false;
        }

        partial void OnMaxStagePercentChanged(string value) => Recompute();

        static bool TryNumber(string text, out double value)
            => double.TryParse((text ?? "").Replace(" ", "").Replace("m", "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0;

        private StartPlaceRules RulesFromRows()
        {
            StartPlaceRules r = new StartPlaceRules { MaxStagePercent = TryNumber(MaxStagePercent, out double p) ? p : 30 };
            foreach (ZoneStartLimitRow row in Limits)
                if (!string.IsNullOrWhiteSpace(row.Number) && TryNumber(row.MaxWeek, out double m))
                    r.MaxWeekMeters.Add((row.Number.Trim(), m));
            return r;
        }

        /// <summary>Writes the rows into the working copy and measures the walks again.</summary>
        private void Recompute()
        {
            if (loading)
                return;
            data.StartRules = RulesFromRows();
            foreach (ZoneStartPlaceRow row in Rows) {
                CorridorTerminal t = data.FindTerminal(row.TerminalId);
                if (t == null) continue;
                t.StartNumber = row.Number.Trim();
                t.Name = row.Name.Trim();
                t.StartClasses = row.Classes.Trim();
                t.OtherStagesMeters = !string.IsNullOrWhiteSpace(row.OtherStages) && TryNumber(row.OtherStages, out double m) ? m : (double?)null;
                if (row.Straighten) { t.Via.Clear(); row.Straighten = false; }
                row.ClassCount = StartPlaces.Entries(t.StartClasses).Count;
                if (t.IsStartPlace) {
                    StartWalk w = StartPlaces.Walk(data, t, mapScale);
                    row.WalkText = StartPlaces.WalkText(w);
                    row.IsTooLong = w.TooLong || w.WeekTooLong;
                }
                else {
                    row.WalkText = "ange ett startnummer";
                    row.IsTooLong = false;
                }
            }
            List<string> unplaced = data.Classes.Where(c => StartPlaces.StartOf(data, c.Name) == null).Select(c => c.Name).ToList();
            UnplacedClasses = data.Classes.Count == 0 || data.Terminals.All(t => !t.IsStartPlace) ? ""
                : unplaced.Count == 0 ? "Alla klasser har en startplats."
                : $"Klasser utan startplats ({unplaced.Count}): " + string.Join(", ", unplaced);
        }

        /// <summary>Fills in O-Ringen's start places by number; starts without a number get the next free one.</summary>
        [RelayCommand]
        private void FillORingenStarts()
        {
            Recompute();
            StartPlaces.ApplyORingenStarts(data);
            loading = true;
            foreach (ZoneStartPlaceRow row in Rows) {
                CorridorTerminal t = data.FindTerminal(row.TerminalId);
                if (t == null) continue;
                row.Number = t.StartNumber;
                row.Name = t.Name;
                row.Classes = t.StartClasses;
            }
            loading = false;
            Recompute();
        }

        [RelayCommand]
        private void ResetLimits()
        {
            LoadLimits(StartPlaceRules.CreateDefault());
            Recompute();
        }

        /// <summary>Saves the start places and limits. Call inside an undoable command.</summary>
        public void ApplyTo(ZoneStore store)
        {
            Recompute();
            ZoneData newData = store.Data.Clone();
            newData.StartRules = data.StartRules.Clone();
            foreach (CorridorTerminal t in newData.Terminals) {
                CorridorTerminal edited = data.FindTerminal(t.Id);
                if (edited == null || t.IsFinish) continue;
                t.StartNumber = edited.StartNumber;
                t.Name = edited.Name;
                t.StartClasses = edited.StartClasses;
                t.OtherStagesMeters = edited.OtherStagesMeters;
                t.Via = new List<System.Drawing.PointF>(edited.Via);
            }
            store.ReplaceAll(newData);
        }
    }
}
