// Zones and corridors for PurplePen (PurplePenZones fork).
// ViewModel for the start places: one row for each of PurplePen's starts, with its number, name
// and classes, the courses that use it, the walk from the arena with its limit, the walk on the
// other stages of the week, and the limits themselves.

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.Zones;

namespace PurplePen.ViewModels
{
    public partial class ZoneStartPlaceRow : ObservableObject
    {
        public int ControlId { get; init; }
        public string UsedBy { get; init; } = "";
        public IReadOnlyList<string> NumberChoices { get; init; } = new List<string>();

        private int numberIndex;
        /// <summary>Index in NumberChoices; a list writing -1 back when it closes is ignored.</summary>
        public int NumberIndex
        {
            get => numberIndex;
            set {
                if (value >= 0 && SetProperty(ref numberIndex, value))
                    Changed?.Invoke();
                else if (value < 0)
                    OnPropertyChanged();
            }
        }
        public string Number => NumberIndex >= 0 && NumberIndex < NumberChoices.Count ? NumberChoices[NumberIndex] : "";

        [ObservableProperty] private string name = "";
        [ObservableProperty] private string classes = "";
        [ObservableProperty] private string otherStages = "";
        [ObservableProperty] private string walkText = "";
        [ObservableProperty] private bool isTooLong;
        [ObservableProperty] private int classCount;
        public IRelayCommand? StraightenCommand { get; set; }
        internal bool Straighten;
        internal System.Action? Changed;

        partial void OnClassesChanged(string value) => Changed?.Invoke();
        partial void OnOtherStagesChanged(string value) => Changed?.Invoke();
        partial void OnNameChanged(string value) => Changed?.Invoke();

        internal void SetNumber(string number)
        {
            int i = NumberChoices.ToList().FindIndex(n => string.Equals(n, number?.Trim() ?? "", System.StringComparison.OrdinalIgnoreCase));
            NumberIndex = i >= 0 ? i : 0;
        }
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
        [ObservableProperty] private string movedText = "";

        private ZoneData data = new ZoneData();
        private List<(int controlId, PointF location)> starts = new List<(int, PointF)>();
        private double mapScale;
        private bool loading;

        /// <param name="purplePenStarts">PurplePen's starts: control id, place on the map, and the courses that use it.</param>
        public static ZoneStartPlacesDialogViewModel Create(ZoneData data, IEnumerable<(int controlId, PointF location, string usedBy)> purplePenStarts, double mapScale)
        {
            ZoneStartPlacesDialogViewModel vm = new ZoneStartPlacesDialogViewModel { data = data.Clone(), mapScale = mapScale, loading = true };
            List<(int controlId, PointF location, string usedBy)> list = purplePenStarts.ToList();
            vm.starts = list.Select(s => (s.controlId, s.location)).ToList();
            int oldBefore = vm.data.Terminals.Count(t => t.HasOldStartPlace);
            StartPlaces.Sync(vm.data, vm.starts, NearMm(mapScale));
            int moved = oldBefore - vm.data.Terminals.Count(t => t.HasOldStartPlace);
            if (moved > 0)
                vm.MovedText = $"{moved} startplatser från en tidigare version (på starter för stråk) har flyttats till närmaste PurplePen-start. Kontrollera dem och tryck OK.";

            List<string> numbers = StartPlaces.NumberChoices(vm.data);
            int index = 0;
            foreach ((int controlId, PointF location, string usedBy) in list) {
                StartPlace sp = vm.data.FindStartPlace(controlId)!;
                ++index;
                ZoneStartPlaceRow row = new ZoneStartPlaceRow {
                    ControlId = controlId,
                    UsedBy = string.IsNullOrWhiteSpace(usedBy) ? $"PurplePen-start {index}, ingen bana än" : $"PurplePen-start {index}: {usedBy}",
                    NumberChoices = numbers,
                    Name = sp.Name, Classes = sp.Classes,
                    OtherStages = sp.OtherStagesMeters.HasValue ? sp.OtherStagesMeters.Value.ToString("0", CultureInfo.InvariantCulture) : "",
                };
                row.SetNumber(sp.Number);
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

        static double NearMm(double mapScale) => mapScale > 0 ? 50 * 1000 / mapScale : 5;

        private void LoadLimits(StartPlaceRules rules)
        {
            bool wasLoading = loading;
            loading = true;
            MaxStagePercent = rules.MaxStagePercent.ToString("0.##", swedish);
            Limits.Clear();
            foreach ((string number, double meters) in rules.MaxWeekMeters) {
                ZoneStartLimitRow row = new ZoneStartLimitRow { Number = number, MaxWeek = meters.ToString("0", CultureInfo.InvariantCulture) };
                row.Changed = Recompute;
                Limits.Add(row);
            }
            loading = wasLoading;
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
                StartPlace sp = data.FindStartPlace(row.ControlId)!;
                sp.Number = row.Number;
                sp.Name = row.Name.Trim();
                sp.Classes = row.Classes.Trim();
                sp.OtherStagesMeters = !string.IsNullOrWhiteSpace(row.OtherStages) && TryNumber(row.OtherStages, out double m) ? m : (double?)null;
                if (row.Straighten) { sp.Via.Clear(); row.Straighten = false; }
                row.ClassCount = StartPlaces.Entries(sp.Classes).Count;
                if (sp.HasNumber) {
                    StartWalk w = StartPlaces.Walk(data, sp, mapScale);
                    row.WalkText = StartPlaces.WalkText(w);
                    row.IsTooLong = w.TooLong || w.WeekTooLong;
                }
                else {
                    row.WalkText = "välj ett startnummer";
                    row.IsTooLong = false;
                }
            }
            List<string> unplaced = data.Classes.Where(c => StartPlaces.StartOf(data, c.Name) == null).Select(c => c.Name).ToList();
            UnplacedClasses = data.Classes.Count == 0 || data.StartPlaces.All(s => !s.HasNumber) ? ""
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
                StartPlace sp = data.FindStartPlace(row.ControlId)!;
                row.SetNumber(sp.Number);
                row.Name = sp.Name;
                row.Classes = sp.Classes;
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
            newData.StartPlaces = data.StartPlaces.Select(s => s.Clone()).ToList();
            // Old start place data that has been moved is cleared on the corridor starts.
            foreach (CorridorTerminal t in newData.Terminals) {
                CorridorTerminal edited = data.FindTerminal(t.Id);
                if (edited != null && !edited.HasOldStartPlace && t.HasOldStartPlace) {
                    t.StartNumber = t.StartClasses = "";
                    t.Via.Clear();
                    t.OtherStagesMeters = null;
                }
            }
            store.ReplaceAll(newData);
        }
    }
}
