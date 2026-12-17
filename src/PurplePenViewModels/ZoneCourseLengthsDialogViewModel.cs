// Zones and corridors for PurplePen (PurplePenZones fork).
// ViewModel for the dialog "Banlängder från km-tid": the km-time of one class on this map,
// middle or long distance, and for every class its km-time, winning time and target length,
// compared with the length of its course. A class can be given its own target length.

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using PurplePen.Zones;

namespace PurplePen.ViewModels
{
    public partial class ZoneCourseLengthRow : ObservableObject
    {
        public int ClassId { get; init; }
        public string ClassName { get; init; } = "";
        public string LevelName { get; init; } = "";
        public string CourseName { get; init; } = "";
        public double? CourseKm { get; init; }

        [ObservableProperty] private string kmTimeText = "";
        [ObservableProperty] private string winningTimeText = "";
        [ObservableProperty] private string targetText = "";
        [ObservableProperty] private string courseLengthText = "";
        [ObservableProperty] private string deviationText = "";
        [ObservableProperty] private bool isOutsideTolerance;

        /// <summary>The class's own target length in km; empty to take it from the km-time table.</summary>
        [ObservableProperty] private string ownTargetText = "";
        [ObservableProperty] private bool ownTargetInvalid;

        /// <summary>Called when the own target changes, so the dialog can compute the row again.</summary>
        internal System.Action<ZoneCourseLengthRow>? Changed;

        partial void OnOwnTargetTextChanged(string value) => Changed?.Invoke(this);
    }

    public partial class ZoneCourseLengthsDialogViewModel : ViewModelBase
    {
        public List<string> DistanceChoices { get; } = new List<string> { "Medeldistans", "Långdistans" };
        public List<string> ReferenceClassChoices { get; } = CourseLengths.TableClassNames();

        [ObservableProperty] private int distanceIndex;
        [ObservableProperty] private int referenceClassIndex;
        [ObservableProperty] private string referenceKmTimeText = "";
        [ObservableProperty] private bool referenceKmTimeInvalid;
        [ObservableProperty] private string terrainText = "";
        [ObservableProperty] private bool hasNoClasses;

        public ObservableCollection<ZoneCourseLengthRow> Rows { get; } = new ObservableCollection<ZoneCourseLengthRow>();

        private KmTimeSettings settings = new KmTimeSettings();
        private readonly Dictionary<int, ZoneClass> classes = new Dictionary<int, ZoneClass>();
        private bool loading;

        public bool CanApply => !ReferenceKmTimeInvalid && Rows.All(r => !r.OwnTargetInvalid);

        /// <param name="courses">Id, name and length in km (null if unknown) of every course.</param>
        public static ZoneCourseLengthsDialogViewModel Create(ZoneData data, IEnumerable<(int id, string name, double? km)> courses)
        {
            ZoneCourseLengthsDialogViewModel vm = new ZoneCourseLengthsDialogViewModel();
            vm.loading = true;
            vm.settings = data.KmTime.Clone();
            vm.DistanceIndex = vm.settings.Distance == RaceDistance.Long ? 1 : 0;
            int index = vm.ReferenceClassChoices.FindIndex(n => string.Equals(n, vm.settings.ReferenceClass, System.StringComparison.OrdinalIgnoreCase));
            vm.ReferenceClassIndex = index >= 0 ? index : System.Math.Max(0, vm.ReferenceClassChoices.IndexOf(KmTimeSettings.DefaultReferenceClass));
            vm.ReferenceKmTimeText = CourseLengths.FormatKmTime(vm.settings.ReferenceKmTime);

            Dictionary<int, (string name, double? km)> courseById = courses.ToDictionary(c => c.id, c => (c.name, c.km));
            foreach (ZoneClass c in data.Classes) {
                ZoneClass copy = c.Clone();
                vm.classes[c.Id] = copy;
                bool hasCourse = courseById.TryGetValue(c.CourseId, out (string name, double? km) course);
                ZoneCourseLengthRow row = new ZoneCourseLengthRow {
                    ClassId = c.Id,
                    ClassName = c.Name,
                    LevelName = ZoneInfo.LevelName(c.Level),
                    CourseName = hasCourse ? course.name : "",
                    CourseKm = hasCourse ? course.km : null,
                    OwnTargetText = c.TargetKm.HasValue ? c.TargetKm.Value.ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("sv-SE")) : "",
                };
                row.Changed = vm.OnRowChanged;
                vm.Rows.Add(row);
            }
            vm.HasNoClasses = vm.Rows.Count == 0;
            vm.loading = false;
            vm.Recompute();
            return vm;
        }

        partial void OnDistanceIndexChanged(int value)
        {
            if (value < 0) return;   // the list lost its items, e.g. when the dialog closes
            settings.Distance = value == 1 ? RaceDistance.Long : RaceDistance.Middle;
            Recompute();
        }

        partial void OnReferenceClassIndexChanged(int value)
        {
            if (value < 0 || value >= ReferenceClassChoices.Count) return;
            settings.ReferenceClass = ReferenceClassChoices[value];
            if (!loading) {
                // Keep the terrain: show the chosen class's km-time on this map rather than keeping the number.
                KmTimeTable table = CourseLengths.TableFor(CurrentSettingsForTable());
                if (CourseLengths.TryParseClass(settings.ReferenceClass, out Sex sex, out int age) && table.KmTime(sex, age) is double kmTime) {
                    settings.ReferenceKmTime = kmTime;
                    loading = true;
                    ReferenceKmTimeText = CourseLengths.FormatKmTime(kmTime);
                    ReferenceKmTimeInvalid = false;
                    loading = false;
                }
            }
            Recompute();
        }

        // The settings before the reference class was changed: the terrain factor of the last valid km-time.
        private KmTimeSettings? previousSettings;
        private KmTimeSettings CurrentSettingsForTable() => previousSettings ?? settings;

        partial void OnReferenceKmTimeTextChanged(string value)
        {
            if (loading) return;
            if (CourseLengths.TryParseKmTime(value, out double kmTime)) {
                ReferenceKmTimeInvalid = false;
                settings.ReferenceKmTime = kmTime;
            }
            else {
                ReferenceKmTimeInvalid = true;
            }
            Recompute();
        }

        private void OnRowChanged(ZoneCourseLengthRow row)
        {
            if (loading) return;
            Recompute();
        }

        private void Recompute()
        {
            if (loading) return;

            previousSettings = settings.Clone();
            KmTimeTable table = CourseLengths.TableFor(settings);
            if (CourseLengths.TryParseClass(KmTimeSettings.DefaultReferenceClass, out Sex s21, out int a21) && table.Find(s21, a21) != null) {
                double factor = table.TerrainFactor;
                TerrainText = $"Terrängfaktor {factor.ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("sv-SE"))} " +
                              $"(H21 = {CourseLengths.FormatKmTime(table.KmTime(s21, a21) ?? KmTimeSettings.DefaultKmTime)} min/km). " +
                              "Alla klassers km-tider skalas i samma proportion.";
            }

            foreach (ZoneCourseLengthRow row in Rows) {
                ZoneClass c = classes[row.ClassId];
                if (CourseLengths.TryParseKm(row.OwnTargetText, out double? own)) {
                    row.OwnTargetInvalid = false;
                    c.TargetKm = own;
                }
                else {
                    row.OwnTargetInvalid = true;
                    c.TargetKm = null;
                }

                ClassLength length = CourseLengths.For(c, table, settings.Distance);
                row.KmTimeText = length.KmTime.HasValue ? CourseLengths.FormatKmTime(length.KmTime.Value) : "–";
                row.WinningTimeText = length.WinningTime.HasValue ? CourseLengths.FormatMinutes(length.WinningTime.Value) : "–";
                row.TargetText = length.TargetKm.HasValue ? CourseLengths.FormatKm(length.TargetKm.Value) : "–";
                row.CourseLengthText = row.CourseKm.HasValue ? CourseLengths.FormatKm(row.CourseKm.Value) : "–";

                (double, double)? target = length.TargetKm.HasValue ? (length.TargetKm.Value, length.TargetKm.Value) : null;
                double? deviation = CourseLengths.Deviation(row.CourseKm, target);
                row.DeviationText = deviation.HasValue ? (System.Math.Abs(deviation.Value) < 0.005 ? "OK" : CourseLengths.FormatPercent(deviation.Value)) : "";
                row.IsOutsideTolerance = deviation.HasValue && System.Math.Abs(deviation.Value) > ZoneValidation.LengthTolerance;
            }
            OnPropertyChanged(nameof(CanApply));
        }

        /// <summary>Writes the km-time setting and the classes' own targets back. Call inside an undoable command.</summary>
        public void ApplyTo(ZoneStore store)
        {
            ZoneData data = store.Data.Clone();
            data.KmTime = settings.Clone();
            foreach (ZoneClass c in data.Classes) {
                if (classes.TryGetValue(c.Id, out ZoneClass? edited))
                    c.TargetKm = edited.TargetKm;
            }
            store.ReplaceAll(data);
        }
    }
}
