// Zones and corridors for PurplePen (PurplePenZones fork).
// ViewModels for planning radio, online, prewarning and liquid controls: the report with
// suggestions, and the dialog for the rules (a profile stored in the event).

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PurplePen.Zones;

namespace PurplePen.ViewModels
{
    public enum ZoneRadioPlanAction { None, EditRules, PutOutSuggestions }

    /// <summary>The report of the planner. Buttons close the dialog with an action that the caller carries out.</summary>
    public partial class ZoneRadioPlanDialogViewModel : ViewModelBase
    {
        public string RadioReport { get; init; } = "";
        public string LiquidReport { get; init; } = "";
        public int SuggestionCount { get; init; }
        public string SuggestionText => SuggestionCount == 0
            ? "Inga förslag att lägga ut."
            : $"{SuggestionCount} förslag kan läggas ut som funktionsplatser (radio och vätska), så att de syns på kartan och planeringskartan.";
        public bool HasSuggestions => SuggestionCount > 0;

        public string FullText => RadioReport + "\n\n" + LiquidReport;

        public ZoneRadioPlanAction ChosenAction { get; private set; }
        public event System.EventHandler? CloseRequested;

        [RelayCommand]
        private void EditRules() => Choose(ZoneRadioPlanAction.EditRules);

        [RelayCommand]
        private void PutOutSuggestions() => Choose(ZoneRadioPlanAction.PutOutSuggestions);

        private void Choose(ZoneRadioPlanAction action)
        {
            ChosenAction = action;
            CloseRequested?.Invoke(this, System.EventArgs.Empty);
        }

        public static ZoneRadioPlanDialogViewModel Create(RadioPlanResult result)
            => new ZoneRadioPlanDialogViewModel { RadioReport = result.RadioReport, LiquidReport = result.LiquidReport, SuggestionCount = result.Suggestions.Count };

        /// <summary>Puts the suggestions out as function places, skipping those already there. Call inside an undoable command.</summary>
        public static int PutOut(ZoneStore store, IEnumerable<PlanSuggestion> suggestions)
        {
            ZoneData data = store.Data.Clone();
            int added = 0;
            foreach (PlanSuggestion s in suggestions) {
                if (data.Facilities.Any(f => f.Kind == s.Kind && ZoneGeometry.Distance(f.Location, s.Location) < 0.5))
                    continue;
                data.Facilities.Add(new Facility { Id = data.NextId(), Kind = s.Kind, Location = s.Location, Name = s.Name });
                ++added;
            }
            if (added > 0)
                store.ReplaceAll(data);
            return added;
        }
    }

    public partial class ZoneRadioGroupRow : ObservableObject
    {
        [ObservableProperty] private string name = "";
        [ObservableProperty] private string classes = "";
        [ObservableProperty] private string online1 = "";
        [ObservableProperty] private string online2 = "";
        [ObservableProperty] private string radio = "";
        [ObservableProperty] private string prewarningMax = "";
        public IRelayCommand? RemoveCommand { get; set; }
    }

    /// <summary>The rules: groups of classes and the values for all classes.</summary>
    public partial class ZoneRadioRulesDialogViewModel : ViewModelBase
    {
        static readonly CultureInfo swedish = CultureInfo.GetCultureInfo("sv-SE");

        public ObservableCollection<ZoneRadioGroupRow> Groups { get; } = new ObservableCollection<ZoneRadioGroupRow>();
        [ObservableProperty] private string prewarningMin = "";
        [ObservableProperty] private string prewarningMax = "";
        [ObservableProperty] private string maxPrewarnings = "";
        [ObservableProperty] private string radioCodes = "";
        [ObservableProperty] private string prewarningCodes = "";
        [ObservableProperty] private string liquidEveryKm = "";
        [ObservableProperty] private string liquidSearchKm = "";
        [ObservableProperty] private string roadMeters = "";
        [ObservableProperty] private string errorText = "";

        static string F(double v) => v.ToString("0.##", swedish);

        public static ZoneRadioRulesDialogViewModel Create(RadioRules rules)
        {
            ZoneRadioRulesDialogViewModel vm = new ZoneRadioRulesDialogViewModel();
            vm.Load(rules);
            return vm;
        }

        private void Load(RadioRules rules)
        {
            Groups.Clear();
            foreach (RadioRuleGroup g in rules.Groups)
                AddRow(g.Name, g.Classes, g.Online1, g.Online2, g.Radio, F(g.PrewarningMaxMinutes));
            PrewarningMin = F(rules.PrewarningMinMinutes);
            PrewarningMax = F(rules.PrewarningMaxMinutes);
            MaxPrewarnings = rules.MaxPrewarnings.ToString(CultureInfo.InvariantCulture);
            RadioCodes = rules.RadioCodes;
            PrewarningCodes = rules.PrewarningCodes;
            LiquidEveryKm = F(rules.LiquidEveryKm);
            LiquidSearchKm = F(rules.LiquidSearchKm);
            RoadMeters = F(rules.RoadMeters);
        }

        private void AddRow(string name, string classes, string online1, string online2, string radio, string prewarningMax)
        {
            ZoneRadioGroupRow row = new ZoneRadioGroupRow { Name = name, Classes = classes, Online1 = online1, Online2 = online2, Radio = radio, PrewarningMax = prewarningMax };
            row.RemoveCommand = new RelayCommand(() => Groups.Remove(row));
            Groups.Add(row);
        }

        [RelayCommand]
        private void AddGroup() => AddRow("Ny grupp", "", "", "", "", "3");

        [RelayCommand]
        private void ResetToDefault() => Load(RadioRules.CreateDefault());

        static bool TryNumber(string text, out double value)
            => double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0;

        /// <summary>The rules as entered, or null with ErrorText set if something can't be read.</summary>
        public RadioRules? ToRules()
        {
            RadioRules r = new RadioRules { RadioCodes = RadioCodes.Trim(), PrewarningCodes = PrewarningCodes.Trim() };
            List<string> errors = new List<string>();
            if (TryNumber(PrewarningMin, out double pmin)) r.PrewarningMinMinutes = pmin; else errors.Add("förvarning från");
            if (TryNumber(PrewarningMax, out double pmax)) r.PrewarningMaxMinutes = pmax; else errors.Add("förvarning till");
            if (int.TryParse(MaxPrewarnings.Trim(), out int maxp) && maxp > 0) r.MaxPrewarnings = maxp; else errors.Add("högsta antal förvarningar");
            if (TryNumber(LiquidEveryKm, out double every)) r.LiquidEveryKm = every; else errors.Add("vätska var");
            if (TryNumber(LiquidSearchKm, out double search)) r.LiquidSearchKm = search; else errors.Add("vätska sökområde");
            if (TryNumber(RoadMeters, out double road)) r.RoadMeters = road; else errors.Add("avstånd till väg");
            foreach (ZoneRadioGroupRow g in Groups) {
                foreach ((string label, string text) in new[] { ("Online 1", g.Online1), ("Online 2", g.Online2), ("Radio", g.Radio) }) {
                    if (!string.IsNullOrWhiteSpace(text) && !RadioRules.TryParseRange(text, out _, out _))
                        errors.Add($"{label} för {g.Name}");
                }
                if (!TryNumber(g.PrewarningMax, out double gmax)) {
                    errors.Add($"förvarning för {g.Name}");
                    gmax = 3;
                }
                r.Groups.Add(new RadioRuleGroup { Name = g.Name.Trim(), Classes = g.Classes.Trim(), Online1 = g.Online1.Trim(), Online2 = g.Online2.Trim(), Radio = g.Radio.Trim(), PrewarningMaxMinutes = gmax });
            }
            if (pmin > pmax) errors.Add("förvarning från är större än till");
            ErrorText = errors.Count == 0 ? "" : "Kan inte läsa: " + string.Join(", ", errors) + ".";
            return errors.Count == 0 ? r : null;
        }

        /// <summary>Saves the rules. Call inside an undoable command. False if something can't be read.</summary>
        public bool ApplyTo(ZoneStore store)
        {
            RadioRules? rules = ToRules();
            if (rules == null)
                return false;
            ZoneData data = store.Data.Clone();
            data.RadioRules = rules;
            store.ReplaceAll(data);
            return true;
        }
    }
}
