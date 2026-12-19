// Zones and corridors for PurplePen (PurplePenZones fork).
// Support for placing radio, online and prewarning controls, and liquids.
//
// The rules are a profile stored in the event, with the usual values as defaults: groups of
// classes with online or radio controls at a share of the course length and a prewarning shortly
// before the finish; a prewarning for all classes a few minutes before the finish, with as few
// prewarning controls as possible; code series for radio and prewarning controls. Liquids are
// needed about every few km along each course: a liquid drawn as a function place near the
// course (at a control or between controls) counts; otherwise a control is suggested.
// Nothing is changed by the planner: it suggests and checks.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PurplePen.Zones
{
    /// <summary>A group of classes with its own online or radio controls.</summary>
    public class RadioRuleGroup
    {
        public string Name = "";
        public string Classes = "";            // "D21E, H21E"
        public string Online1 = "";            // share of the course in %, "20-30"; empty for none
        public string Online2 = "";            // "60-70"; empty for none (only used if there is equipment)
        public string Radio = "";              // "40" means about 40 % (35–45 %)
        public double PrewarningMaxMinutes = 3;

        public RadioRuleGroup Clone() => (RadioRuleGroup)MemberwiseClone();
    }

    /// <summary>The rules for radio, online, prewarning and liquids of an event.</summary>
    public class RadioRules
    {
        public List<RadioRuleGroup> Groups = new List<RadioRuleGroup>();
        public double PrewarningMinMinutes = 3, PrewarningMaxMinutes = 5;   // all classes
        public int MaxPrewarnings = 8;
        public string RadioCodes = "141-145";
        public string PrewarningCodes = "64, 71, 92, 105, 128, 157, 164, 203";
        public double LiquidEveryKm = 3.0;   // 0 for no liquid check
        public double LiquidSearchKm = 0.7;  // how far before or after the ideal place a liquid may be
        public double RoadMeters = 30;       // a leg this near a road or vehicle track passes it

        /// <summary>A share like "about 40 %" means this much either side.</summary>
        public const double AboutPercent = 5;

        /// <summary>A liquid this near the course (in the terrain) counts for it.</summary>
        public const double LiquidNearMeters = 100;

        public static RadioRules CreateDefault()
        {
            return new RadioRules {
                Groups = {
                    new RadioRuleGroup { Name = "DH21E", Classes = "D21E, H21E", Online1 = "20-30", Online2 = "60-70", PrewarningMaxMinutes = 3 },
                    new RadioRuleGroup { Name = "DH18-20E", Classes = "D18E, H18E, D20E, H20E", Online1 = "30-40", PrewarningMaxMinutes = 3 },
                    new RadioRuleGroup { Name = "Bevakade ungdomsklasser", Classes = "D16, H16", Radio = "40", PrewarningMaxMinutes = 3 },
                }
            };
        }

        public RadioRules Clone()
        {
            RadioRules r = (RadioRules)MemberwiseClone();
            r.Groups = Groups.Select(g => g.Clone()).ToList();
            return r;
        }

        public bool SameAs(RadioRules other)
        {
            if (other == null || other.Groups.Count != Groups.Count)
                return false;
            for (int i = 0; i < Groups.Count; ++i) {
                RadioRuleGroup a = Groups[i], b = other.Groups[i];
                if (a.Name != b.Name || a.Classes != b.Classes || a.Online1 != b.Online1 || a.Online2 != b.Online2 ||
                    a.Radio != b.Radio || a.PrewarningMaxMinutes != b.PrewarningMaxMinutes)
                    return false;
            }
            return PrewarningMinMinutes == other.PrewarningMinMinutes && PrewarningMaxMinutes == other.PrewarningMaxMinutes &&
                   MaxPrewarnings == other.MaxPrewarnings && RadioCodes == other.RadioCodes && PrewarningCodes == other.PrewarningCodes &&
                   LiquidEveryKm == other.LiquidEveryKm && LiquidSearchKm == other.LiquidSearchKm && RoadMeters == other.RoadMeters;
        }

        public bool IsDefault => SameAs(CreateDefault());

        /// <summary>"20-30" gives 20 to 30, "40" gives about 40 (35 to 45). False for empty or unreadable text.</summary>
        public static bool TryParseRange(string text, out double from, out double to)
        {
            from = to = 0;
            if (string.IsNullOrWhiteSpace(text))
                return false;
            string t = text.Replace("%", "").Replace('\u2013', '-').Replace(" ", "").Replace(',', '.');
            int dash = t.IndexOf('-', 1);
            if (dash > 0) {
                if (!double.TryParse(t.Substring(0, dash), NumberStyles.Float, CultureInfo.InvariantCulture, out from) ||
                    !double.TryParse(t.Substring(dash + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out to))
                    return false;
                if (to < from) (from, to) = (to, from);
            }
            else {
                if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double about))
                    return false;
                from = about - AboutPercent;
                to = about + AboutPercent;
            }
            from = Math.Max(0, from);
            to = Math.Min(100, to);
            return to > from;
        }

        /// <summary>"141-145, 150" gives 141, 142, 143, 144, 145, 150.</summary>
        public static List<int> ParseCodes(string text)
        {
            List<int> codes = new List<int>();
            if (string.IsNullOrWhiteSpace(text))
                return codes;
            foreach (string part in text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)) {
                string p = part.Replace('\u2013', '-');
                int dash = p.IndexOf('-');
                if (dash > 0 && int.TryParse(p.Substring(0, dash), out int a) && int.TryParse(p.Substring(dash + 1), out int b)) {
                    for (int c = Math.Min(a, b); c <= Math.Max(a, b) && c - Math.Min(a, b) < 1000; ++c)
                        codes.Add(c);
                }
                else if (int.TryParse(p, out int c)) {
                    codes.Add(c);
                }
            }
            return codes.Distinct().ToList();
        }

        /// <summary>The class names of a group, as written ("D21E, H21E").</summary>
        public static List<string> ParseClasses(string text)
        {
            return (text ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                               .Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        }
    }

    /// <summary>A course with the distance to each of its controls, for the planner.</summary>
    public class CoursePositions
    {
        public CheckCourse Course;
        public List<ZoneClass> Classes = new List<ZoneClass>();
        public double? KmTime;                     // of its fastest class; null if unknown
        public double TotalKm;
        public List<(int index, double km)> Sequence = new List<(int, double)>();   // in course order, start to finish

        public double Fraction(double km) => TotalKm > 0 ? km / TotalKm : 0;
        public double? MinutesToFinish(double km) => KmTime.HasValue ? (TotalKm - km) * KmTime.Value : (double?)null;

        /// <summary>Normal controls in course order with their distance from the start.</summary>
        public IEnumerable<(CheckControl control, double km)> NormalControls()
            => Sequence.Where(s => Course.Controls[s.index].Kind == CheckControlKind.Normal).Select(s => (Course.Controls[s.index], s.km));

        /// <summary>The last normal control before the finish, or null.</summary>
        public CheckControl LastControl => NormalControls().Select(c => c.control).LastOrDefault();

        public static CoursePositions Create(ZoneData data, CheckCourse course, double mapScale)
        {
            CoursePositions p = new CoursePositions { Course = course };
            p.Classes = data.Classes.Where(c => c.CourseId == course.CourseId && course.CourseId != 0).ToList();
            KmTimeTable table = CourseLengths.TableFor(data.KmTime);
            List<double> kmTimes = p.Classes.Select(c => CourseLengths.For(c, table, data.KmTime.Distance).KmTime)
                                            .Where(k => k.HasValue).Select(k => k.Value).ToList();
            if (kmTimes.Count > 0)
                p.KmTime = kmTimes.Min();

            if (course.Legs.Count == 0 || mapScale <= 0)
                return p;

            // Distance along the legs, scaled so the total is the course's length as PurplePen shows it
            // (which includes bends in flagged routes and the like).
            double km = 0;
            p.Sequence.Add((course.Legs[0].from, 0));
            foreach ((int from, int to) in course.Legs) {
                km += ZoneGeometry.MapMmToMeters(ZoneGeometry.Distance(course.Controls[from].Location, course.Controls[to].Location), mapScale) / 1000.0;
                p.Sequence.Add((to, km));
            }
            double factor = course.LengthKm.HasValue && course.LengthKm.Value > 0 && km > 0 ? course.LengthKm.Value / km : 1;
            p.Sequence = p.Sequence.Select(s => (s.index, s.km * factor)).ToList();
            p.TotalKm = km * factor;
            return p;
        }

        /// <summary>The legs (or parts of them) between two distances from the start, with the distances at their ends.</summary>
        public IEnumerable<(PointF a, PointF b, double kmA, double kmB)> Between(double fromKm, double toKm)
        {
            for (int i = 0; i + 1 < Sequence.Count; ++i) {
                (int ia, double ka) = Sequence[i];
                (int ib, double kb) = Sequence[i + 1];
                if (kb < fromKm || ka > toKm || kb <= ka)
                    continue;
                PointF a = Course.Controls[ia].Location, b = Course.Controls[ib].Location;
                double f0 = Math.Max(0, (fromKm - ka) / (kb - ka)), f1 = Math.Min(1, (toKm - ka) / (kb - ka));
                PointF pa = new PointF((float)(a.X + (b.X - a.X) * f0), (float)(a.Y + (b.Y - a.Y) * f0));
                PointF pb = new PointF((float)(a.X + (b.X - a.X) * f1), (float)(a.Y + (b.Y - a.Y) * f1));
                yield return (pa, pb, ka + (kb - ka) * f0, ka + (kb - ka) * f1);
            }
        }
    }

    /// <summary>A suggested place, to be put out as a function place if wanted.</summary>
    public class PlanSuggestion
    {
        public FacilityKind Kind;
        public string Name = "";
        public PointF Location;
    }

    /// <summary>How one place for liquids along a course is met.</summary>
    public class LiquidNeed
    {
        public double TargetKm, FromKm, ToKm;
        public Facility Existing;                  // a liquid drawn near the course here, or null
        public CheckControl SuggestedControl;      // otherwise a control to put it at, or null
        public double SuggestedKm;
        public int SharedWith;                     // other courses using the suggested control
        public PointF? SuggestedRoad;              // and/or a place by a road or vehicle track the course passes
        public double SuggestedRoadKm;
        public PointF At;                          // where on the course the need is, for marking
    }

    public class RadioPlanResult
    {
        public string RadioReport = "";
        public string LiquidReport = "";
        public List<PlanSuggestion> Suggestions = new List<PlanSuggestion>();
    }

    public static class RadioPlanner
    {
        static readonly CultureInfo swedish = CultureInfo.GetCultureInfo("sv-SE");

        static string Pct(double fraction) => Math.Round(fraction * 100).ToString("0", swedish) + " %";
        static string Min(double minutes) => minutes.ToString("0.0", swedish) + " min";
        public static string Km(double km) => km.ToString("0.0", swedish) + " km";
        static string Range(double from, double to) => from.ToString("0", swedish) + "\u2013" + to.ToString("0", swedish) + " %";

        public static RadioPlanResult Plan(ZoneData data, IEnumerable<CheckCourse> courses, double mapScale, RadioRules rules = null)
        {
            rules = rules ?? data.RadioRules;
            List<CheckCourse> list = courses.ToList();
            List<CoursePositions> all = list.Select(c => CoursePositions.Create(data, c, mapScale))
                                            .Where(p => p.Sequence.Count >= 2 && p.TotalKm > 0).ToList();
            RadioPlanResult result = new RadioPlanResult();
            result.RadioReport = RadioReport(all, rules, result.Suggestions);
            result.LiquidReport = LiquidReport(data, all, list, rules, mapScale, result.Suggestions);
            return result;
        }

        static List<string> CoursesUsing(List<CoursePositions> all, int controlId, CoursePositions except)
            => all.Where(p => p != except && p.NormalControls().Any(c => c.control.ControlId == controlId)).Select(p => p.Course.Name).ToList();

        static int Code(CheckControl c) => int.TryParse(c.Code, out int n) ? n : -1;

        static string RadioReport(List<CoursePositions> all, RadioRules rules, List<PlanSuggestion> suggestions)
        {
            StringBuilder sb = new StringBuilder();
            HashSet<int> radioCodes = new HashSet<int>(RadioRules.ParseCodes(rules.RadioCodes));
            HashSet<int> prewarningCodes = new HashSet<int>(RadioRules.ParseCodes(rules.PrewarningCodes));

            sb.AppendLine("RADIO-, ONLINE- OCH FÖRVARNINGSKONTROLLER");
            sb.AppendLine("Lägena räknas längs banan från start, i andel av banlängden. Tid före mål räknas med den snabbaste klassens km-tid.");
            sb.AppendLine();

            // The prewarning window of each course: its group's, or the one for all classes.
            Dictionary<CoursePositions, (double min, double max)> window = new Dictionary<CoursePositions, (double, double)>();

            foreach (CoursePositions p in all) {
                List<RadioRuleGroup> groups = rules.Groups.Where(g => RadioRules.ParseClasses(g.Classes)
                    .Any(name => p.Classes.Any(c => string.Equals(c.Name.Trim(), name, StringComparison.CurrentCultureIgnoreCase)))).ToList();
                window[p] = groups.Count > 0
                    ? (0, groups.Min(g => g.PrewarningMaxMinutes))
                    : (rules.PrewarningMinMinutes, rules.PrewarningMaxMinutes);
                if (groups.Count == 0)
                    continue;

                string classes = string.Join(", ", p.Classes.Select(c => c.Name));
                sb.AppendLine($"{p.Course.Name} ({classes}) \u2013 {Km(p.TotalKm)}");
                foreach (RadioRuleGroup g in groups) {
                    void Point(string label, string range, string note)
                    {
                        if (!RadioRules.TryParseRange(range, out double from, out double to))
                            return;
                        List<(CheckControl control, double km)> inRange = p.NormalControls()
                            .Where(c => p.Fraction(c.km) * 100 >= from && p.Fraction(c.km) * 100 <= to && c.control != p.LastControl).ToList();
                        string head = $"  {label} ({Range(from, to)}{note}): ";
                        (CheckControl control, double km) existing = inRange.FirstOrDefault(c => radioCodes.Contains(Code(c.control)));
                        if (existing.control != null) {
                            sb.AppendLine(head + $"\u2713 {existing.control.Label} vid {Pct(p.Fraction(existing.km))}");
                            return;
                        }
                        if (inRange.Count == 0) {
                            (CheckControl control, double km) nearest = p.NormalControls()
                                .OrderBy(c => Math.Abs(p.Fraction(c.km) * 100 - (from + to) / 2)).FirstOrDefault();
                            sb.AppendLine(head + "ingen kontroll ligger där." + (nearest.control != null ? $" Närmast: {nearest.control.Label} vid {Pct(p.Fraction(nearest.km))}." : ""));
                            return;
                        }
                        // Best: shared with most other courses, then nearest the middle of the range.
                        (CheckControl control, double km) best = inRange
                            .OrderByDescending(c => CoursesUsing(all, c.control.ControlId, p).Count)
                            .ThenBy(c => Math.Abs(p.Fraction(c.km) * 100 - (from + to) / 2)).First();
                        List<string> shared = CoursesUsing(all, best.control.ControlId, p);
                        sb.AppendLine(head + $"förslag {best.control.Label} vid {Pct(p.Fraction(best.km))}" +
                                      (shared.Count > 0 ? $" (även {string.Join(", ", shared)})" : "") +
                                      $", ge den en radiokod ({rules.RadioCodes})." +
                                      (inRange.Count > 1 ? " Andra möjliga: " + string.Join(", ", inRange.Where(c => c.control != best.control).Select(c => $"{c.control.Label} ({Pct(p.Fraction(c.km))})")) + "." : ""));
                        AddSuggestion(suggestions, FacilityKind.Radio, $"{label}: {best.control.Label}", best.control.Location);
                    }
                    Point("Online 1", g.Online1, "");
                    Point("Online 2", g.Online2, ", om material finns");
                    Point("Radio", g.Radio, "");
                }
                CheckControl last = p.LastControl;
                sb.AppendLine($"  Förvarning högst {window[p].max.ToString("0.#", swedish)} min före mål: se förvarningar nedan.");
                if (last != null)
                    sb.AppendLine($"  Sista kontrollen: {last.Label}. Målstämpling.");
                sb.AppendLine();
            }

            // ---- Prewarnings: as few controls as possible, shared between courses ----
            Dictionary<CoursePositions, List<(CheckControl control, double minutes)>> candidates = new Dictionary<CoursePositions, List<(CheckControl, double)>>();
            List<string> noKmTime = new List<string>();
            foreach (CoursePositions p in all) {
                CheckControl last = p.LastControl;
                List<(CheckControl control, double km)> normal = p.NormalControls().ToList();
                List<(CheckControl, double)> list = new List<(CheckControl, double)>();
                if (p.KmTime.HasValue) {
                    foreach ((CheckControl control, double km) in normal) {
                        double minutes = p.MinutesToFinish(km).Value;
                        if (control != last && minutes >= window[p].min - 1e-9 && minutes <= window[p].max + 1e-9)
                            list.Add((control, minutes));
                    }
                }
                else if (normal.Count >= 2) {
                    noKmTime.Add(p.Course.Name);
                    list.Add((normal[normal.Count - 2].control, double.NaN));   // the next to last control
                }
                candidates[p] = list;
            }

            List<(int controlId, CheckControl control, List<CoursePositions> courses, bool existing)> chosen = new List<(int, CheckControl, List<CoursePositions>, bool)>();
            HashSet<CoursePositions> uncovered = new HashSet<CoursePositions>(all);

            // Controls already given a prewarning code count first.
            foreach (var group in candidates.SelectMany(kv => kv.Value.Select(c => (course: kv.Key, c.control)))
                                            .Where(x => prewarningCodes.Contains(Code(x.control)))
                                            .GroupBy(x => x.control.ControlId)) {
                List<CoursePositions> covered = group.Select(x => x.course).Distinct().ToList();
                chosen.Add((group.Key, group.First().control, covered, true));
                foreach (CoursePositions c in covered) uncovered.Remove(c);
            }

            // Then the control that covers most courses still without one, again and again.
            while (uncovered.Count > 0) {
                var best = candidates.Where(kv => uncovered.Contains(kv.Key))
                    .SelectMany(kv => kv.Value.Select(c => (course: kv.Key, c.control)))
                    .Where(x => !chosen.Any(ch => ch.controlId == x.control.ControlId))
                    .GroupBy(x => x.control.ControlId)
                    .Select(gr => (controlId: gr.Key, control: gr.First().control, courses: gr.Select(x => x.course).Distinct().ToList()))
                    .OrderByDescending(x => x.courses.Count)
                    .FirstOrDefault();
                if (best.control == null)
                    break;
                chosen.Add((best.controlId, best.control, best.courses, false));
                foreach (CoursePositions c in best.courses) uncovered.Remove(c);
            }

            sb.AppendLine($"FÖRVARNINGAR (alla klasser {rules.PrewarningMinMinutes.ToString("0.#", swedish)}\u2013{rules.PrewarningMaxMinutes.ToString("0.#", swedish)} min före mål, grupperna ovan högst sina minuter)");
            List<int> freeCodes = RadioRules.ParseCodes(rules.PrewarningCodes).Where(c => !all.Any(p => p.Course.Controls.Any(k => Code(k) == c))).ToList();
            int number = 0;
            foreach (var ch in chosen) {
                ++number;
                string codeText;
                if (ch.existing) {
                    codeText = $"har förvarningskod {Code(ch.control)}";
                }
                else {
                    int suggested = freeCodes.FirstOrDefault();
                    if (suggested != 0) freeCodes.Remove(suggested);
                    codeText = suggested != 0 ? $"förslag: ge den kod {suggested}" : "ingen ledig förvarningskod kvar";
                }
                string minutes = string.Join(", ", ch.courses.Select(c => {
                    double m = candidates[c].First(x => x.control.ControlId == ch.controlId).minutes;
                    return double.IsNaN(m) ? c.Course.Name : $"{c.Course.Name} {Min(m)}";
                }));
                sb.AppendLine($"  F{number}: {ch.control.Label} \u2013 {codeText} \u2013 före mål: {minutes}");
                AddSuggestion(suggestions, FacilityKind.Radio, $"Förvarning F{number}: {ch.control.Label}", ch.control.Location);
            }
            sb.AppendLine($"  Totalt {chosen.Count} förvarningar (högst {rules.MaxPrewarnings}, men gärna färre)." +
                          (chosen.Count > rules.MaxPrewarnings ? " För många \u2013 se om banorna kan dela fler kontroller nära mål." : ""));
            if (uncovered.Count > 0)
                sb.AppendLine("  Utan förvarning (ingen kontroll i rätt tid före mål): " + string.Join(", ", uncovered.Select(c => c.Course.Name)) + ".");
            if (noKmTime.Count > 0)
                sb.AppendLine("  Km-tid saknas, näst sista kontrollen används: " + string.Join(", ", noKmTime) + ".");
            return sb.ToString().TrimEnd();
        }

        static void AddSuggestion(List<PlanSuggestion> suggestions, FacilityKind kind, string name, PointF location)
        {
            PlanSuggestion same = suggestions.FirstOrDefault(s => s.Kind == kind && ZoneGeometry.Distance(s.Location, location) < 0.5);
            if (same != null) {
                if (!same.Name.Contains(name))
                    same.Name += "; " + name;
                return;
            }
            suggestions.Add(new PlanSuggestion { Kind = kind, Name = name, Location = location });
        }

        // ---- Liquids ----

        /// <summary>
        /// The places along a course where liquids are needed (about every LiquidEveryKm), each
        /// with the liquid drawn near the course there, or a suggested control.
        /// </summary>
        public static List<LiquidNeed> LiquidNeeds(ZoneData data, CoursePositions p, IEnumerable<CoursePositions> allCourses, RadioRules rules, double mapScale)
        {
            List<LiquidNeed> needs = new List<LiquidNeed>();
            if (rules.LiquidEveryKm <= 0 || mapScale <= 0 || p.TotalKm <= 0)
                return needs;

            List<Facility> liquids = data.Facilities.Where(f => f.Kind == FacilityKind.Liquids).ToList();
            double nearMm = RadioRules.LiquidNearMeters * 1000 / mapScale;
            Dictionary<int, int> courseCount = new Dictionary<int, int>();
            foreach (CoursePositions c in allCourses)
                foreach (int id in c.NormalControls().Select(k => k.control.ControlId).Distinct())
                    courseCount[id] = (courseCount.TryGetValue(id, out int n) ? n : 0) + 1;

            // Not in the last part of the course: a liquid just before the finish isn't needed.
            for (double t = rules.LiquidEveryKm; t <= p.TotalKm - rules.LiquidEveryKm / 3; t += rules.LiquidEveryKm) {
                double lo = t - rules.LiquidSearchKm, hi = t + rules.LiquidSearchKm;
                List<(PointF a, PointF b, double kmA, double kmB)> stretch = p.Between(lo, hi).ToList();
                LiquidNeed need = new LiquidNeed { TargetKm = t, FromKm = Math.Max(0, lo), ToKm = Math.Min(p.TotalKm, hi) };
                var atTarget = p.Between(t, t).FirstOrDefault();
                need.At = atTarget.a;

                // A liquid drawn near the course here: at a control or anywhere between controls.
                need.Existing = liquids.FirstOrDefault(f => stretch.Any(s => ZoneGeometry.DistanceToSegment(f.Location, s.a, s.b) <= nearMm));
                if (need.Existing == null) {
                    (CheckControl control, double km) best = p.NormalControls().Where(c => c.km >= lo && c.km <= hi)
                        .OrderByDescending(c => courseCount.TryGetValue(c.control.ControlId, out int n) ? n : 0)
                        .ThenBy(c => Math.Abs(c.km - t)).FirstOrDefault();
                    if (best.control != null) {
                        need.SuggestedControl = best.control;
                        need.SuggestedKm = best.km;
                        need.SharedWith = (courseCount.TryGetValue(best.control.ControlId, out int n) ? n : 1) - 1;
                    }

                    // Where a leg passes a road or vehicle track (as near the ideal place as possible).
                    double roadMm = rules.RoadMeters * 1000 / mapScale;
                    foreach ((PointF a, PointF b, double kmA, double kmB) in stretch) {
                        RectangleF box = RectangleF.Inflate(ZoneGeometry.Bounds(new[] { a, b }), (float)roadMm, (float)roadMm);
                        foreach (PointF[] road in ZoneMapObstacles.Within(ZoneMapRoads.Current, box)) {
                            for (int i = 0; i + 1 < road.Length; ++i) {
                                (PointF onLeg, PointF onRoad) = ZoneGeometry.ClosestPoints(a, b, road[i], road[i + 1]);
                                if (ZoneGeometry.Distance(onLeg, onRoad) > roadMm)
                                    continue;
                                double len = ZoneGeometry.Distance(a, b);
                                double km = len > 0 ? kmA + (kmB - kmA) * ZoneGeometry.Distance(a, onLeg) / len : kmA;
                                if (!need.SuggestedRoad.HasValue || Math.Abs(km - t) < Math.Abs(need.SuggestedRoadKm - t)) {
                                    need.SuggestedRoad = onRoad;
                                    need.SuggestedRoadKm = km;
                                }
                            }
                        }
                    }
                }
                needs.Add(need);
            }
            return needs;
        }

        /// <summary>The text for a missing liquid, as used in the report and the check of courses.</summary>
        public static string MissingLiquidText(LiquidNeed need)
        {
            string text = $"Ingen vätska vid ca {Km(need.TargetKm)} ({Km(need.FromKm)}\u2013{Km(need.ToKm)} in på banan).";
            List<string> options = new List<string>();
            if (need.SuggestedControl != null)
                options.Add($"vid {need.SuggestedControl.Label} ({Km(need.SuggestedKm)})" + (need.SharedWith > 0 ? $", som även {need.SharedWith} andra banor har" : ""));
            if (need.SuggestedRoad.HasValue)
                options.Add($"vid väg där banan passerar ({Km(need.SuggestedRoadKm)})");
            if (options.Count > 0)
                text += " Förslag: " + string.Join(" eller ", options) + ".";
            else
                text += " Ingen kontroll eller väg där \u2013 rita in vätska mellan kontrollerna.";
            return text;
        }

        static string LiquidReport(ZoneData data, List<CoursePositions> all, List<CheckCourse> courses, RadioRules rules, double mapScale, List<PlanSuggestion> suggestions)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"VÄTSKA (ungefär var {Km(rules.LiquidEveryKm)} längs banan; inritad vätska inom {RadioRules.LiquidNearMeters:0} m från banan räknas)");
            sb.AppendLine("Förslag vid kontroller och där banan passerar väg eller körväg (kartans symboler 502\u2013504)." +
                          (ZoneMapRoads.Current.Count == 0 ? " Inga vägar hittades på kartan." : $" Kartan har {ZoneMapRoads.Current.Count} väg- och körvägslinjer."));
            sb.AppendLine();
            if (rules.LiquidEveryKm <= 0)
                return sb.ToString().TrimEnd();

            foreach (CoursePositions p in all) {
                List<LiquidNeed> needs = LiquidNeeds(data, p, all, rules, mapScale);
                if (needs.Count == 0)
                    continue;
                sb.AppendLine($"{p.Course.Name} \u2013 {Km(p.TotalKm)}");
                foreach (LiquidNeed need in needs) {
                    if (need.Existing != null) {
                        sb.AppendLine($"  Vid ca {Km(need.TargetKm)}: \u2713 {ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Facility, need.Existing.Id))}");
                    }
                    else {
                        sb.AppendLine("  " + MissingLiquidText(need));
                        if (need.SuggestedControl != null)
                            AddSuggestion(suggestions, FacilityKind.Liquids, $"Vätska vid {need.SuggestedControl.Label}", need.SuggestedControl.Location);
                        if (need.SuggestedRoad.HasValue)
                            AddSuggestion(suggestions, FacilityKind.Liquids, $"Vätska vid väg, {p.Course.Name} ca {Km(need.SuggestedRoadKm)}", need.SuggestedRoad.Value);
                    }
                }
                sb.AppendLine();
            }
            return sb.ToString().TrimEnd();
        }
    }

    /// <summary>
    /// Roads and vehicle tracks of the map now loaded (ISOM 502 wide road, 503 road, 504 vehicle
    /// track), for suggesting liquids where a course passes one.
    /// </summary>
    public static class ZoneMapRoads
    {
        static List<PointF[]> current = new List<PointF[]>();
        static int changeNum;

        public static IReadOnlyList<PointF[]> Current => current;
        public static int ChangeNum => changeNum;

        public static void Set(IEnumerable<IReadOnlyList<PointF>> lines)
        {
            List<PointF[]> list = (lines ?? Enumerable.Empty<IReadOnlyList<PointF>>())
                .Where(l => l != null && l.Count >= 2)
                .Select(l => ZoneGeometry.Simplify(l, ZoneMapObstacles.SimplifyTolerance))
                .Where(l => l.Length >= 2).ToList();
            if (list.Count == current.Count && list.Zip(current, (a, b) => a.SequenceEqual(b)).All(x => x))
                return;
            current = list;
            ++changeNum;
        }

        public static void Clear() => Set(null);

        /// <summary>True for road and vehicle track symbols: 502, 503 and 504 (also as "503.0", "504.1").</summary>
        public static bool IsRoadSymbol(string symbolId)
        {
            if (string.IsNullOrWhiteSpace(symbolId))
                return false;
            string number = symbolId.Trim();
            int dot = number.IndexOf('.');
            if (dot >= 0)
                number = number.Substring(0, dot);
            return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int v) && v >= 502 && v <= 504;
        }
    }
}
