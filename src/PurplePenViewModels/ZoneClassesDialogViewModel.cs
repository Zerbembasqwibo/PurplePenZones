// Zones and corridors for PurplePen (PurplePenZones fork).
// ViewModel for the dialog with competition classes: name, difficulty level and course.
// The level belongs to the class, so classes can be renamed freely and the course follows.

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.Zones;

namespace PurplePen.ViewModels
{
    public partial class ZoneClassRow : ObservableObject
    {
        public int Id { get; init; }

        [ObservableProperty]
        private string name = "";

        /// <summary>The choices of the two drop-down lists; the same lists for every row.</summary>
        public IReadOnlyList<string> LevelChoices { get; init; } = new List<string>();
        public IReadOnlyList<string> CourseChoices { get; init; } = new List<string>();

        // A drop-down list writes -1 ("nothing chosen") back when it loses its items, for example
        // when the dialog closes. That must never overwrite the choice, so negative values are ignored.
        private int levelIndex;
        public int LevelIndex
        {
            get => levelIndex;
            set {
                if (value >= 0)
                    SetProperty(ref levelIndex, value);
                else
                    OnPropertyChanged();
            }
        }

        private int courseIndex;
        public int CourseIndex
        {
            get => courseIndex;
            set {
                if (value >= 0)
                    SetProperty(ref courseIndex, value);
                else
                    OnPropertyChanged();
            }
        }

        /// <summary>Removes this row; set by the dialog's ViewModel.</summary>
        public IRelayCommand? RemoveCommand { get; set; }
    }

    public partial class ZoneClassesDialogViewModel : ViewModelBase
    {
        public List<string> LevelChoices { get; } = DifficultyLevelInfo.AllLevels.Select(ZoneInfo.LevelName).ToList();

        /// <summary>Course names; the first choice is "no course".</summary>
        public List<string> CourseChoices { get; } = new List<string> { "(ingen bana)" };
        private readonly List<int> courseIds = new List<int> { 0 };

        public ObservableCollection<ZoneClassRow> Rows { get; } = new ObservableCollection<ZoneClassRow>();

        public static ZoneClassesDialogViewModel Create(ZoneData data, IEnumerable<(int id, string name)> courses)
        {
            ZoneClassesDialogViewModel vm = new ZoneClassesDialogViewModel();
            foreach ((int id, string name) in courses) {
                vm.courseIds.Add(id);
                vm.CourseChoices.Add(name);
            }
            foreach (ZoneClass c in data.Classes)
                vm.AddRow(c.Id, c.Name, c.Level, c.CourseId);
            return vm;
        }

        private void AddRow(int id, string name, DifficultyLevel level, int courseId)
        {
            ZoneClassRow row = new ZoneClassRow {
                Id = id,
                Name = name,
                LevelChoices = LevelChoices,
                CourseChoices = CourseChoices,
                LevelIndex = System.Math.Max(0, DifficultyLevelInfo.AllLevels.ToList().IndexOf(level)),
                CourseIndex = System.Math.Max(0, courseIds.IndexOf(courseId)),
            };
            row.RemoveCommand = new RelayCommand(() => Rows.Remove(row));
            Rows.Add(row);
        }

        [RelayCommand]
        private void AddClass()
        {
            AddRow(0, "Ny klass", DifficultyLevel.White, 0);
        }

        /// <summary>Template classes whose names aren't used yet.</summary>
        private List<(string name, DifficultyLevel level)> MissingTemplateClasses(List<(string name, DifficultyLevel level)>? template = null)
        {
            return (template ?? ZoneClassTemplate.Swedish())
                .Where(t => !Rows.Any(r => string.Equals(r.Name.Trim(), t.name, System.StringComparison.CurrentCultureIgnoreCase)))
                .ToList();
        }

        /// <summary>Rows named as in the template whose color differs from the template's.</summary>
        private List<(ZoneClassRow row, int levelIndex)> RowsWithOtherLevelThanTemplate()
        {
            List<DifficultyLevel> levels = DifficultyLevelInfo.AllLevels.ToList();
            List<(ZoneClassRow, int)> result = new List<(ZoneClassRow, int)>();
            // O-Ringen's classes first, then the Swedish template for names not among them.
            List<(string name, DifficultyLevel level)> templates = StartPlaces.ORingenClasses();
            templates.AddRange(ZoneClassTemplate.Swedish().Where(s => !templates.Any(o => string.Equals(o.name, s.name, System.StringComparison.CurrentCultureIgnoreCase))));
            foreach ((string name, DifficultyLevel level) in templates) {
                foreach (ZoneClassRow row in Rows.Where(r => string.Equals(r.Name.Trim(), name, System.StringComparison.CurrentCultureIgnoreCase))) {
                    if (row.LevelIndex != levels.IndexOf(level))
                        result.Add((row, levels.IndexOf(level)));
                }
            }
            return result;
        }

        /// <summary>Adds the classes of the Swedish template whose names aren't used yet.</summary>
        public void AddSwedishTemplate()
        {
            foreach ((string name, DifficultyLevel level) in MissingTemplateClasses())
                AddRow(0, name, level, 0);
        }

        /// <summary>Adds O-Ringen's classes whose names aren't used yet.</summary>
        public void AddORingenClasses()
        {
            foreach ((string name, DifficultyLevel level) in MissingTemplateClasses(StartPlaces.ORingenClasses()))
                AddRow(0, name, level, 0);
        }

        [RelayCommand]
        private async Task ConfirmAddORingenClasses()
        {
            int count = MissingTemplateClasses(StartPlaces.ORingenClasses()).Count;
            if (count == 0) {
                await Message("Alla O-Ringens klasser finns redan i listan.", MessageBoxButtons.Ok, MessageBoxIcon.Information);
                return;
            }
            string message = $"{count} av O-Ringens klasser läggs till i listan, med en föreslagen färg som går att ändra. " +
                             "Klasser som redan finns ändras inte.\n\nVill du fortsätta?";
            if (await Message(message, MessageBoxButtons.YesNo, MessageBoxIcon.Warning))
                AddORingenClasses();
        }

        /// <summary>Gives the classes whose names are in the Swedish template the template's color again.</summary>
        public void ResetTemplateLevels()
        {
            foreach ((ZoneClassRow row, int levelIndex) in RowsWithOtherLevelThanTemplate())
                row.LevelIndex = levelIndex;
        }

        [RelayCommand]
        private async Task ConfirmAddSwedishTemplate()
        {
            int count = MissingTemplateClasses().Count;
            if (count == 0) {
                await Message("Alla klasser i den svenska klassmallen finns redan i listan.", MessageBoxButtons.Ok, MessageBoxIcon.Information);
                return;
            }
            string message = $"{count} klasser från den svenska klassmallen läggs till i listan. " +
                             "Klasser som redan finns ändras inte.\n\nVill du fortsätta?";
            if (await Message(message, MessageBoxButtons.YesNo, MessageBoxIcon.Warning))
                AddSwedishTemplate();
        }

        [RelayCommand]
        private async Task ConfirmResetTemplateLevels()
        {
            List<(ZoneClassRow row, int levelIndex)> changes = RowsWithOtherLevelThanTemplate();
            if (changes.Count == 0) {
                await Message("Alla klasser med namn från mallen har redan mallens färg.", MessageBoxButtons.Ok, MessageBoxIcon.Information);
                return;
            }
            string list = string.Join("\n", changes.Take(12).Select(c =>
                $"  {c.row.Name.Trim()}: {LevelChoices[c.row.LevelIndex]} \u2192 {LevelChoices[c.levelIndex]}"));
            if (changes.Count > 12)
                list += $"\n  … och {changes.Count - 12} till";
            string message = $"Färgen ändras för {changes.Count} klasser:\n{list}\n\nEgna färgval för dessa klasser försvinner. Vill du fortsätta?";
            if (await Message(message, MessageBoxButtons.YesNo, MessageBoxIcon.Warning))
                ResetTemplateLevels();
        }

        /// <summary>Shows a message box; true if Yes (or OK) was chosen.</summary>
        private static async Task<bool> Message(string message, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            MessageBoxDialogViewModel vm = new MessageBoxDialogViewModel {
                Message = message,
                Buttons = buttons,
                DefaultButton = buttons == MessageBoxButtons.YesNo ? MessageBoxButton.No : MessageBoxButton.Ok,
                Icon = icon,
            };
            await Services.DialogService.ShowDialogAsync(vm);
            return vm.ChosenButton == MessageBoxButton.Yes || vm.ChosenButton == MessageBoxButton.Ok;
        }

        /// <summary>Writes the classes back as one replacement of the zone data. Call inside an undoable command.</summary>
        public void ApplyTo(ZoneStore store)
        {
            ZoneData data = store.Data.Clone();
            data.Classes.Clear();
            int nextId = data.NextId();
            foreach (ZoneClassRow row in Rows) {
                if (string.IsNullOrWhiteSpace(row.Name))
                    continue;
                int id = row.Id;
                if (id == 0 || data.Classes.Any(c => c.Id == id))
                    id = nextId++;
                data.Classes.Add(new ZoneClass {
                    Id = id,
                    Name = row.Name.Trim(),
                    Level = DifficultyLevelInfo.AllLevels[System.Math.Clamp(row.LevelIndex, 0, DifficultyLevelInfo.AllLevels.Count - 1)],
                    CourseId = courseIds[System.Math.Clamp(row.CourseIndex, 0, courseIds.Count - 1)],
                });
            }
            store.ReplaceAll(data);
        }
    }

    /// <summary>A read-only text report, such as the check of courses against corridors.</summary>
    public class ZoneReportDialogViewModel : ViewModelBase
    {
        public string Title { get; init; } = "";
        public string Text { get; init; } = "";
    }
}
