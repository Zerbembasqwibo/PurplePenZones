// Zones and corridors for PurplePen (PurplePenZones fork).
// ViewModel for the properties dialog of a zone, corridor, or start or finish.
// Create() fills it from the event's zone data; after OK, ApplyTo() writes the changes back
// as one replacement of the zone data (the caller wraps it in an undoable command).

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using PurplePen.Zones;

namespace PurplePen.ViewModels
{
    /// <summary>A start or finish that a corridor can use, with a check box.</summary>
    public partial class ZoneTerminalChoice : ObservableObject
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";

        [ObservableProperty]
        private bool isChecked;
    }

    public partial class ZonePropertiesDialogViewModel : ViewModelBase
    {
        public string Title { get; private set; } = "";

        public bool IsAreaZone { get; private set; }
        public bool IsLineZone { get; private set; }
        public bool IsZone => IsAreaZone || IsLineZone;
        public bool IsCorridor { get; private set; }
        public bool IsTerminal { get; private set; }
        public bool IsFacility { get; private set; }

        // Function places.
        public List<string> FacilityKindChoices { get; } = ZoneInfo.FacilityKinds.Select(ZoneInfo.FacilityKindName).ToList();

        [ObservableProperty]
        private int selectedFacilityKindIndex;

        [ObservableProperty]
        private string name = "";

        [ObservableProperty]
        private string comment = "";

        // Area zones: the kind.
        public List<string> KindChoices { get; } = ZoneInfo.AreaKinds.Select(ZoneInfo.KindName).ToList();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsTapeTypeEnabled))]
        private int selectedKindIndex;

        [ObservableProperty]
        private string tapeType = "";

        public bool IsTapeTypeEnabled =>
            IsAreaZone && SelectedKindIndex >= 0 && SelectedKindIndex < ZoneInfo.AreaKinds.Length &&
            ZoneKindInfo.IsTaped(ZoneInfo.AreaKinds[SelectedKindIndex]);

        // Line zones (parking along a road): parallel or perpendicular.
        static readonly ParkingLayout[] lineLayouts = { ParkingLayout.LineParallel, ParkingLayout.LinePerpendicular };
        public List<string> ParkingLayoutChoices { get; } = lineLayouts.Select(ZoneInfo.ParkingLayoutName).ToList();

        [ObservableProperty]
        private int selectedParkingLayoutIndex;

        // Corridors.
        public List<string> LevelChoices { get; } = DifficultyLevelInfo.AllLevels.Select(ZoneInfo.LevelName).ToList();

        [ObservableProperty]
        private int selectedLevelIndex;

        [ObservableProperty]
        private bool hidden;

        public ObservableCollection<ZoneTerminalChoice> Starts { get; } = new ObservableCollection<ZoneTerminalChoice>();
        public ObservableCollection<ZoneTerminalChoice> Finishes { get; } = new ObservableCollection<ZoneTerminalChoice>();

        // Starts and finishes.
        public List<string> TerminalKindChoices { get; } = new List<string> { "Start", "Mål" };

        [ObservableProperty]
        private int selectedTerminalKindIndex;

        /// <summary>Read-only information: size, shortest routes, and so on.</summary>
        public string Information { get; private set; } = "";

        /// <summary>Fills a ViewModel for an object, or returns null if it doesn't exist.</summary>
        public static ZonePropertiesDialogViewModel? Create(ZoneData data, ZoneObjectRef obj, double mapScale)
        {
            ZonePropertiesDialogViewModel vm = new ZonePropertiesDialogViewModel();
            if (!ZoneInfo.Describe(data, obj, mapScale, new ParkingSettings(), out string title, out string text))
                return null;
            vm.Title = title;
            vm.Information = text;

            switch (obj.Kind) {
                case ZoneObjectKind.Zone: {
                    Zone z = data.Zones.First(x => x.Id == obj.Id);
                    vm.IsLineZone = z.IsLine;
                    vm.IsAreaZone = !z.IsLine;
                    vm.Name = z.Name;
                    vm.Comment = z.Comment;
                    vm.TapeType = z.TapeType;
                    vm.SelectedKindIndex = System.Math.Max(0, System.Array.IndexOf(ZoneInfo.AreaKinds, z.Kind));
                    vm.SelectedParkingLayoutIndex = System.Math.Max(0, System.Array.IndexOf(lineLayouts, z.ParkingLayout));
                    break;
                }
                case ZoneObjectKind.Corridor: {
                    Corridor c = data.Corridors.First(x => x.Id == obj.Id);
                    vm.IsCorridor = true;
                    vm.Name = c.Name;
                    vm.Hidden = c.Hidden;
                    vm.SelectedLevelIndex = System.Math.Max(0, DifficultyLevelInfo.AllLevels.ToList().IndexOf(c.Level));
                    foreach (CorridorTerminal t in data.Terminals) {
                        ZoneTerminalChoice choice = new ZoneTerminalChoice {
                            Id = t.Id,
                            Name = ZoneInfo.TerminalName(t),
                            IsChecked = (t.IsFinish ? c.FinishIds : c.StartIds).Contains(t.Id)
                        };
                        (t.IsFinish ? vm.Finishes : vm.Starts).Add(choice);
                    }
                    break;
                }
                case ZoneObjectKind.Terminal: {
                    CorridorTerminal t = data.FindTerminal(obj.Id)!;
                    vm.IsTerminal = true;
                    vm.Name = t.Name;
                    vm.SelectedTerminalKindIndex = t.IsFinish ? 1 : 0;
                    break;
                }
                case ZoneObjectKind.Facility: {
                    Facility f = data.FindFacility(obj.Id)!;
                    vm.IsFacility = true;
                    vm.Name = f.Name;
                    vm.SelectedFacilityKindIndex = System.Math.Max(0, System.Array.IndexOf(ZoneInfo.FacilityKinds, f.Kind));
                    break;
                }
            }
            return vm;
        }

        /// <summary>Writes the changes back as one replacement of the zone data. Call inside an undoable command.</summary>
        public void ApplyTo(ZoneStore store, ZoneObjectRef obj)
        {
            ZoneData data = store.Data.Clone();

            switch (obj.Kind) {
                case ZoneObjectKind.Zone: {
                    Zone? z = data.Zones.FirstOrDefault(x => x.Id == obj.Id);
                    if (z == null) return;
                    z.Name = Name.Trim();
                    z.Comment = Comment.Trim();
                    if (IsAreaZone && SelectedKindIndex >= 0 && SelectedKindIndex < ZoneInfo.AreaKinds.Length)
                        z.Kind = ZoneInfo.AreaKinds[SelectedKindIndex];
                    if (IsLineZone && SelectedParkingLayoutIndex >= 0 && SelectedParkingLayoutIndex < lineLayouts.Length)
                        z.ParkingLayout = lineLayouts[SelectedParkingLayoutIndex];
                    z.TapeType = ZoneKindInfo.IsTaped(z.Kind) ? TapeType.Trim() : z.TapeType;
                    break;
                }
                case ZoneObjectKind.Corridor: {
                    Corridor? c = data.Corridors.FirstOrDefault(x => x.Id == obj.Id);
                    if (c == null) return;
                    c.Name = Name.Trim();
                    c.Hidden = Hidden;
                    if (SelectedLevelIndex >= 0 && SelectedLevelIndex < DifficultyLevelInfo.AllLevels.Count)
                        c.Level = DifficultyLevelInfo.AllLevels[SelectedLevelIndex];
                    c.StartIds = Starts.Where(s => s.IsChecked).Select(s => s.Id).ToList();
                    c.FinishIds = Finishes.Where(s => s.IsChecked).Select(s => s.Id).ToList();
                    break;
                }
                case ZoneObjectKind.Terminal: {
                    CorridorTerminal? t = data.FindTerminal(obj.Id);
                    if (t == null) return;
                    t.Name = Name.Trim();
                    bool isFinish = SelectedTerminalKindIndex == 1;
                    if (isFinish != t.IsFinish) {
                        // Changed between start and finish: move it to the right list of the corridors around it.
                        foreach (Corridor c in data.Corridors) {
                            c.StartIds.Remove(t.Id);
                            c.FinishIds.Remove(t.Id);
                        }
                        t.IsFinish = isFinish;
                        data.AttachToCorridorsAround(t);
                    }
                    break;
                }
                case ZoneObjectKind.Facility: {
                    Facility? f = data.FindFacility(obj.Id);
                    if (f == null) return;
                    f.Name = Name.Trim();
                    if (SelectedFacilityKindIndex >= 0 && SelectedFacilityKindIndex < ZoneInfo.FacilityKinds.Length)
                        f.Kind = ZoneInfo.FacilityKinds[SelectedFacilityKindIndex];
                    break;
                }
            }

            store.ReplaceAll(data);
        }
    }
}
