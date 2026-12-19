// Zones and corridors for PurplePen (PurplePenZones fork).
// Commands of the "Zones and corridors" menu. The menu items pass the kind or level as text,
// in the same form as in the event file (e.g. "game-refuge-taped-continuous", "orange").

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.MapModel;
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

        /// <summary>Adds a function place (liquids, radio, ...) with the next click. Shows function places.</summary>
        [RelayCommand]
        private void AddFacility(string? kindText)
        {
            if (controller == null || kindText == null) { return; }
            ZoneCommands.BeginAddFacility(controller, Facility.ParseFileText(kindText));
            ShowFacilitiesChecked = true;
            RedrawZones();
        }

        /// <summary>The overview of corridors, zones, starts, finishes and function places.</summary>
        [RelayCommand]
        private async Task ShowZoneOverview()
        {
            if (controller == null) { return; }

            while (true) {
                ZoneStore store = controller.GetEventDB().Zones;
                ZoneOverviewDialogViewModel vm = ZoneOverviewDialogViewModel.Create(store.Data, controller.MapScale);
                if (!await Services.DialogService.ShowDialogAsync(vm) || vm.ChosenObject == null) { return; }
                ZoneObjectRef obj = vm.ChosenObject.Value;

                switch (vm.ChosenAction) {
                    case ZoneOverviewAction.Show: {
                        PointF[]? points = store.Data.GetPoints(obj);
                        if (points != null && points.Length > 0) {
                            RectangleF bounds = ZoneGeometry.Bounds(points);
                            bounds.Inflate(Math.Max(15, bounds.Width * 0.15F), Math.Max(15, bounds.Height * 0.15F));
                            ShowMapRectangle(bounds);
                        }
                        return;
                    }
                    case ZoneOverviewAction.Properties:
                        await ShowZoneProperties(obj);
                        break;   // back to the overview
                    case ZoneOverviewAction.Delete: {
                        UndoMgr undoMgr = controller.GetUndoMgr();
                        undoMgr.BeginCommand(7110, "Ta bort " + ZoneInfo.ObjectName(store.Data, obj));
                        try {
                            store.Remove(obj);
                        }
                        finally {
                            undoMgr.EndCommand(7110);
                        }
                        break;   // back to the overview
                    }
                    default:
                        return;
                }
            }
        }

        [RelayCommand]
        private void DeleteZoneObject()
        {
            if (controller == null) { return; }
            ZoneCommands.BeginDelete(controller);
        }

        [RelayCommand]
        private void EditZoneShapes()
        {
            if (controller == null) { return; }
            ZoneCommands.BeginEditShapes(controller, ShowZoneProperties);
        }

        [RelayCommand]
        private void EditZoneProperties()
        {
            if (controller == null) { return; }
            ZoneCommands.BeginEditProperties(controller, ShowZoneProperties);
        }

        /// <summary>Shows the properties dialog for a zone, corridor, or start or finish, and applies the changes as one undo step.</summary>
        private async Task ShowZoneProperties(ZoneObjectRef obj)
        {
            if (controller == null) { return; }

            // A walk to a start place is edited with the start places.
            if (obj.Kind == ZoneObjectKind.StartRoute) {
                await EditStartPlaces();
                return;
            }

            ZoneStore store = controller.GetEventDB().Zones;
            ZonePropertiesDialogViewModel? vm = ZonePropertiesDialogViewModel.Create(store.Data, obj, controller.MapScale);
            if (vm == null) { return; }
            if (!await Services.DialogService.ShowDialogAsync(vm)) { return; }

            UndoMgr undoMgr = controller.GetUndoMgr();
            undoMgr.BeginCommand(7105, "Ändra egenskaper för zon eller stråk");
            try {
                vm.ApplyTo(store, obj);
            }
            finally {
                undoMgr.EndCommand(7105);
            }
        }

        // ---- View settings: show or hide zones, corridors, routes and single levels. ----

        [ObservableProperty] bool showZonesChecked = true;
        [ObservableProperty] bool showCorridorsChecked = true;
        [ObservableProperty] bool showShortestRoutesChecked = true;
        [ObservableProperty] bool showZoneNamesChecked = true;
        [ObservableProperty] bool showZoneWarningsChecked = true;
        [ObservableProperty] bool showFacilitiesChecked = false;
        [ObservableProperty] bool zonesOnTopChecked = false;
        [ObservableProperty] bool textOutlineChecked = true;
        [ObservableProperty] bool onlyCoursesChecked = false;
        [ObservableProperty] bool showStartWalksChecked = true;
        [ObservableProperty] bool showGreenCorridorsChecked = true;
        [ObservableProperty] bool showWhiteCorridorsChecked = true;
        [ObservableProperty] bool showYellowCorridorsChecked = true;
        [ObservableProperty] bool showOrangeCorridorsChecked = true;
        [ObservableProperty] bool showRedCorridorsChecked = true;
        [ObservableProperty] bool showVioletCorridorsChecked = true;
        [ObservableProperty] bool showBlueCorridorsChecked = true;
        [ObservableProperty] bool showBlackCorridorsChecked = true;

        [RelayCommand]
        private void ToggleShowZones()
        {
            ZoneViewSettings.ShowZones = !ZoneViewSettings.ShowZones;
            ShowZonesChecked = ZoneViewSettings.ShowZones;
            RedrawZones();
        }

        [RelayCommand]
        private void ToggleShowCorridors()
        {
            ZoneViewSettings.ShowCorridors = !ZoneViewSettings.ShowCorridors;
            ShowCorridorsChecked = ZoneViewSettings.ShowCorridors;
            RedrawZones();
        }

        [RelayCommand]
        private void ToggleShowShortestRoutes()
        {
            ZoneViewSettings.ShowShortestRoutes = !ZoneViewSettings.ShowShortestRoutes;
            ShowShortestRoutesChecked = ZoneViewSettings.ShowShortestRoutes;
            RedrawZones();
        }

        [RelayCommand]
        private void ToggleShowZoneNames()
        {
            ZoneViewSettings.ShowNames = !ZoneViewSettings.ShowNames;
            ShowZoneNamesChecked = ZoneViewSettings.ShowNames;
            RedrawZones();
        }

        [RelayCommand]
        private void ToggleShowZoneWarnings()
        {
            ZoneViewSettings.ShowWarnings = !ZoneViewSettings.ShowWarnings;
            ShowZoneWarningsChecked = ZoneViewSettings.ShowWarnings;
            RedrawZones();
        }

        [RelayCommand]
        private void ToggleShowFacilities()
        {
            ZoneViewSettings.ShowFacilities = !ZoneViewSettings.ShowFacilities;
            SyncZoneViewChecks();
            RedrawZones();
        }

        [RelayCommand]
        private void ToggleShowStartWalks()
        {
            ZoneViewSettings.ShowStartWalks = !ZoneViewSettings.ShowStartWalks;
            SyncZoneViewChecks();
            RedrawZones();
        }

        /// <summary>Start places: number, name and classes of each start, and the walk from the arena.</summary>
        [RelayCommand]
        private async Task EditStartPlaces()
        {
            if (controller == null) { return; }

            EventDB eventDB = controller.GetEventDB();
            List<(int, PointF, string)> starts = new List<(int, PointF, string)>();
            foreach ((int controlId, PointF location) in ZoneFormatter.PurplePenStarts(eventDB)) {
                string usedBy = string.Join(", ", QueryEvent.CoursesUsingControl(eventDB, new Id<ControlPoint>(controlId), true)
                                                            .Select(id => eventDB.GetCourse(id).name));
                starts.Add((controlId, location, usedBy));
            }
            ZoneStartPlacesDialogViewModel vm = ZoneStartPlacesDialogViewModel.Create(eventDB.Zones.Data, starts, eventDB.GetEvent().mapScale);
            if (!await Services.DialogService.ShowDialogAsync(vm)) { return; }

            UndoMgr undoMgr = controller.GetUndoMgr();
            undoMgr.BeginCommand(7113, "Ändra startplatser");
            try {
                vm.ApplyTo(eventDB.Zones);
            }
            finally {
                undoMgr.EndCommand(7113);
            }
            controller.ForceChangeUpdate(true);
        }

        [RelayCommand]
        private void ToggleZonesOnTop()
        {
            ZoneViewSettings.ZonesOnTop = !ZoneViewSettings.ZonesOnTop;
            SyncZoneViewChecks();
            RedrawZones();
        }

        [RelayCommand]
        private void ToggleTextOutline()
        {
            ZoneViewSettings.TextOutline = !ZoneViewSettings.TextOutline;
            SyncZoneViewChecks();
            RedrawZones();
        }

        /// <summary>Hides everything of the zone layer at once, so only the courses (and their 709) show; again brings it back.</summary>
        [RelayCommand]
        private void ToggleOnlyCourses()
        {
            ZoneViewSettings.SetOnlyCourses(!ZoneViewSettings.OnlyCourses);
            SyncZoneViewChecks();
            RedrawZones();
        }

        // The menu's check marks follow the settings.
        private void SyncZoneViewChecks()
        {
            ShowZonesChecked = ZoneViewSettings.ShowZones;
            ShowCorridorsChecked = ZoneViewSettings.ShowCorridors;
            ShowShortestRoutesChecked = ZoneViewSettings.ShowShortestRoutes;
            ShowZoneNamesChecked = ZoneViewSettings.ShowNames;
            ShowZoneWarningsChecked = ZoneViewSettings.ShowWarnings;
            ShowFacilitiesChecked = ZoneViewSettings.ShowFacilities;
            ZonesOnTopChecked = ZoneViewSettings.ZonesOnTop;
            TextOutlineChecked = ZoneViewSettings.TextOutline;
            OnlyCoursesChecked = ZoneViewSettings.OnlyCourses;
            ShowStartWalksChecked = ZoneViewSettings.ShowStartWalks;
        }

        [RelayCommand]
        private void ToggleCorridorLevel(string? levelText)
        {
            if (levelText == null || !DifficultyLevelInfo.TryParseFileText(levelText, out DifficultyLevel level)) { return; }

            bool visible = ZoneViewSettings.HiddenLevels.Contains(level);   // hidden now, so it becomes visible
            if (visible)
                ZoneViewSettings.HiddenLevels.Remove(level);
            else
                ZoneViewSettings.HiddenLevels.Add(level);

            switch (level) {
                case DifficultyLevel.Green: ShowGreenCorridorsChecked = visible; break;
                case DifficultyLevel.White: ShowWhiteCorridorsChecked = visible; break;
                case DifficultyLevel.Yellow: ShowYellowCorridorsChecked = visible; break;
                case DifficultyLevel.Orange: ShowOrangeCorridorsChecked = visible; break;
                case DifficultyLevel.Red: ShowRedCorridorsChecked = visible; break;
                case DifficultyLevel.Violet: ShowVioletCorridorsChecked = visible; break;
                case DifficultyLevel.Blue: ShowBlueCorridorsChecked = visible; break;
                case DifficultyLevel.Black: ShowBlackCorridorsChecked = visible; break;
            }
            RedrawZones();
        }

        // The view settings aren't part of the event, so ask for the map to be laid out again.
        private void RedrawZones()
        {
            controller?.ForceChangeUpdate(true);
        }
        // ---- Planning map ----

        CoursePdfSettings? planningPdfSettings;

        /// <summary>
        /// Creates planning map PDFs: the usual PDF dialog, with its own settings and file names
        /// starting with "Planeringskarta", and every zone and corridor drawn on the map.
        /// </summary>
        [RelayCommand]
        private async Task CreatePlanningMapPdf()
        {
            if (controller == null) { return; }

            CoursePdfSettings settings;
            if (planningPdfSettings != null) {
                settings = planningPdfSettings.Clone();
            }
            else {
                settings = new CoursePdfSettings {
                    fileDirectory = true,
                    mapDirectory = false,
                    outputDirectory = System.IO.Path.GetDirectoryName(controller.FileName) ?? "",
                    filePrefix = ZonePlanningMap.FilePrefix,
                    RenderControlDescriptions = false,
                };
            }
            if (controller.MapType == MapType.PDF)
                settings.CropLargePrintArea = true;

            CreatePdfCoursesDialogViewModel vm = new CreatePdfCoursesDialogViewModel {
                EventDB = controller.GetEventDB(),
                Controller = controller,
                ShowMergeParts = controller.AnyMultipart(),
                EnableChangeCropping = controller.MapType != MapType.PDF,
                Settings = settings,
            };

            // On while the dialog is open, so that its Preview shows the planning map too.
            ZonePlanningMap.Active = true;
            try {
                while (await Services.DialogService.ShowDialogAsync(vm)) {
                    CoursePdfSettings chosen = vm.Settings;
                    if (string.IsNullOrWhiteSpace(chosen.filePrefix))
                        chosen.filePrefix = ZonePlanningMap.FilePrefix;   // never replace the course PDFs

                    List<string> overwritingFiles = controller.OverwritingPdfFiles(chosen);
                    if (overwritingFiles.Count > 0) {
                        OverwritingFilesDialogViewModel overwriteVm = new OverwritingFilesDialogViewModel {
                            Filenames = overwritingFiles,
                        };
                        if (!await Services.DialogService.ShowDialogAsync(overwriteVm))
                            continue;
                    }

                    planningPdfSettings = chosen;
                    controller.CreateCoursePdfs(chosen);
                    break;
                }
            }
            finally {
                ZonePlanningMap.Active = false;
            }
        }

        /// <summary>Competition classes with their difficulty level and course.</summary>
        [RelayCommand]
        private async Task EditZoneClasses()
        {
            if (controller == null) { return; }

            EventDB eventDB = controller.GetEventDB();
            List<(int, string)> courses = new List<(int, string)>();
            foreach (Id<Course> courseId in QueryEvent.SortedCourseIds(eventDB, true))
                courses.Add((courseId.id, eventDB.GetCourse(courseId).name));

            ZoneClassesDialogViewModel vm = ZoneClassesDialogViewModel.Create(eventDB.Zones.Data, courses);
            if (!await Services.DialogService.ShowDialogAsync(vm)) { return; }

            UndoMgr undoMgr = controller.GetUndoMgr();
            undoMgr.BeginCommand(7106, "Ändra klasser och färger");
            try {
                vm.ApplyTo(eventDB.Zones);
            }
            finally {
                undoMgr.EndCommand(7106);
            }
            controller.ForceChangeUpdate(true);
        }

        /// <summary>Target course lengths from km-times, per class, against the length of its course.</summary>
        [RelayCommand]
        private async Task EditCourseLengths()
        {
            if (controller == null) { return; }

            EventDB eventDB = controller.GetEventDB();
            List<(int, string, double?)> courses = new List<(int, string, double?)>();
            foreach (Id<Course> courseId in QueryEvent.SortedCourseIds(eventDB, true))
                courses.Add((courseId.id, eventDB.GetCourse(courseId).name, ZoneCourseReader.LengthKm(eventDB, courseId)));

            ZoneCourseLengthsDialogViewModel vm = ZoneCourseLengthsDialogViewModel.Create(eventDB.Zones.Data, courses);
            if (!await Services.DialogService.ShowDialogAsync(vm)) { return; }

            UndoMgr undoMgr = controller.GetUndoMgr();
            undoMgr.BeginCommand(7107, "Ändra km-tid och riktlängder");
            try {
                vm.ApplyTo(eventDB.Zones);
            }
            finally {
                undoMgr.EndCommand(7107);
            }
            controller.ForceChangeUpdate(true);
        }

        /// <summary>Meters of tape per taped zone, rows entered by hand, and what to order.</summary>
        [RelayCommand]
        private async Task ShowTapeList()
        {
            if (controller == null) { return; }

            EventDB eventDB = controller.GetEventDB();
            Event ev = eventDB.GetEvent();
            ZoneTapeListDialogViewModel vm = ZoneTapeListDialogViewModel.Create(eventDB.Zones.Data, ev.mapScale, ev.title);
            if (!await Services.DialogService.ShowDialogAsync(vm)) { return; }

            UndoMgr undoMgr = controller.GetUndoMgr();
            undoMgr.BeginCommand(7108, "Ändra materiallista");
            try {
                vm.ApplyTo(eventDB.Zones);
            }
            finally {
                undoMgr.EndCommand(7108);
            }
            controller.ForceChangeUpdate(true);
        }

        /// <summary>Suggests and checks radio, online, prewarning and liquid controls for all courses.</summary>
        [RelayCommand]
        private async Task PlanRadioAndLiquids()
        {
            if (controller == null) { return; }

            while (true) {
                EventDB eventDB = controller.GetEventDB();
                ZoneStore store = eventDB.Zones;
                RadioPlanResult result = RadioPlanner.Plan(store.Data, ZoneCourseReader.ReadAll(eventDB), eventDB.GetEvent().mapScale);
                ZoneRadioPlanDialogViewModel vm = ZoneRadioPlanDialogViewModel.Create(result);
                if (!await Services.DialogService.ShowDialogAsync(vm)) { return; }

                UndoMgr undoMgr = controller.GetUndoMgr();
                switch (vm.ChosenAction) {
                    case ZoneRadioPlanAction.EditRules: {
                        ZoneRadioRulesDialogViewModel rulesVm = ZoneRadioRulesDialogViewModel.Create(store.Data.RadioRules);
                        if (await Services.DialogService.ShowDialogAsync(rulesVm)) {
                            undoMgr.BeginCommand(7111, "Ändra regler för radio och vätska");
                            try {
                                rulesVm.ApplyTo(store);
                            }
                            finally {
                                undoMgr.EndCommand(7111);
                            }
                        }
                        break;   // back to the report, with the new rules
                    }
                    case ZoneRadioPlanAction.PutOutSuggestions: {
                        undoMgr.BeginCommand(7112, "Lägg ut förslag för radio och vätska");
                        try {
                            ZoneRadioPlanDialogViewModel.PutOut(store, result.Suggestions);
                        }
                        finally {
                            undoMgr.EndCommand(7112);
                        }
                        ZoneViewSettings.ShowFacilities = true;
                        SyncZoneViewChecks();
                        RedrawZones();
                        return;
                    }
                    default:
                        return;
                }
            }
        }

        /// <summary>The order to work in.</summary>
        [RelayCommand]
        private async Task ShowZoneWorkflow()
        {
            await Services.DialogService.ShowDialogAsync(new ZoneReportDialogViewModel {
                Title = ZoneWorkflow.Title,
                Text = ZoneWorkflow.Text,
            });
        }

        /// <summary>Checks every course against the corridor of its color and against the zones.</summary>
        [RelayCommand]
        private async Task CheckCoursesAgainstCorridors()
        {
            if (controller == null) { return; }

            EventDB eventDB = controller.GetEventDB();
            string text = ZoneValidation.Report(eventDB.Zones.Data, ZoneCourseReader.ReadAll(eventDB), eventDB.GetEvent().mapScale);
            await Services.DialogService.ShowDialogAsync(new ZoneReportDialogViewModel {
                Title = "Kontroll av banor mot stråk",
                Text = text,
            });
        }
    }
}
