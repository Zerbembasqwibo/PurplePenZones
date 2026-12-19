// Zones and corridors for PurplePen (PurplePenZones fork).
// Start places: which classes start where, and the walk from the arena to each start.
//
// A start place is one of PurplePen's own starts (a control of kind start) with a number
// ("1", "6a"), a name and a list of classes. A course for a class must begin at that start.
// The walk is measured from the nearest edge of an arena zone to the start, as the crow flies
// unless bend points have been added. Each start number has a recommended maximum walk for the
// whole week, and no single stage may be more than a share (30 %) of it.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace PurplePen.Zones
{
    /// <summary>Recommended maximum walks to the start places.</summary>
    public class StartPlaceRules
    {
        public double MaxStagePercent = 30;
        public List<(string number, double meters)> MaxWeekMeters = new List<(string, double)>();

        public static StartPlaceRules CreateDefault()
        {
            return new StartPlaceRules {
                MaxWeekMeters = {
                    ("1", 12000), ("2", 10000), ("3", 9000), ("4", 9000),
                    ("5", 7500), ("6", 7500), ("7", 6000), ("8", 6000),
                }
            };
        }

        public StartPlaceRules Clone()
        {
            StartPlaceRules r = (StartPlaceRules)MemberwiseClone();
            r.MaxWeekMeters = new List<(string, double)>(MaxWeekMeters);
            return r;
        }

        public bool SameAs(StartPlaceRules other)
            => other != null && MaxStagePercent == other.MaxStagePercent && MaxWeekMeters.SequenceEqual(other.MaxWeekMeters);

        public bool IsDefault => SameAs(CreateDefault());

        /// <summary>The week's maximum for a start number; "6a" uses the one for "6". Null if none is set.</summary>
        public double? MaxWeekFor(string startNumber)
        {
            string n = (startNumber ?? "").Trim();
            foreach ((string number, double meters) in MaxWeekMeters)
                if (string.Equals(number.Trim(), n, StringComparison.OrdinalIgnoreCase)) return meters;
            string digits = new string(n.TakeWhile(char.IsDigit).ToArray());
            foreach ((string number, double meters) in MaxWeekMeters)
                if (digits.Length > 0 && number.Trim() == digits) return meters;
            return null;
        }

        /// <summary>The most one stage may have: the share of the week's maximum.</summary>
        public double? MaxStageFor(string startNumber) => MaxWeekFor(startNumber) * MaxStagePercent / 100;
    }

    /// <summary>How the walk to one start place measures up.</summary>
    public class StartWalk
    {
        public StartPlace Start;
        public PointF[] Route;           // null without an arena zone
        public double Meters;
        public double? MaxStageMeters, MaxWeekMeters;
        public bool TooLong;             // longer than allowed for one stage
        public bool WeekTooLong;         // with the other stages, longer than the week's maximum
    }

    public static class StartPlaces
    {
        static readonly CultureInfo swedish = CultureInfo.GetCultureInfo("sv-SE");

        /// <summary>"Start 3 Chalmers" or "Start 3".</summary>
        public static string Title(StartPlace s)
            => "Start " + s.Number.Trim() + (string.IsNullOrWhiteSpace(s.Name) ? "" : " " + s.Name.Trim());

        /// <summary>
        /// The walk from the arena to a start: from the nearest point on the edge of an arena zone
        /// (to the first bend point, or to the start), through the bend points, to the start.
        /// Null if there is no arena zone.
        /// </summary>
        public static PointF[] RouteFor(ZoneData data, StartPlace start)
        {
            List<Zone> arenas = data.Zones.Where(z => z.Kind == ZoneKind.Arena && !z.IsLine && z.Points.Length >= 3).ToList();
            if (arenas.Count == 0)
                return null;
            PointF towards = start.Via.Count > 0 ? start.Via[0] : start.Location;
            PointF best = default;
            double bestDistance = double.MaxValue;
            foreach (Zone arena in arenas) {
                for (int i = 0; i < arena.Points.Length; ++i) {
                    PointF p = ZoneGeometry.NearestOnSegment(towards, arena.Points[i], arena.Points[(i + 1) % arena.Points.Length]);
                    double d = ZoneGeometry.Distance(p, towards);
                    if (d < bestDistance) { bestDistance = d; best = p; }
                }
            }
            List<PointF> route = new List<PointF> { best };
            route.AddRange(start.Via);
            route.Add(start.Location);
            return route.ToArray();
        }

        public static StartWalk Walk(ZoneData data, StartPlace start, double mapScale)
        {
            StartWalk w = new StartWalk { Start = start, Route = RouteFor(data, start) };
            if (w.Route != null && mapScale > 0)
                w.Meters = ZoneGeometry.MapMmToMeters(ZoneGeometry.PolylineLength(w.Route), mapScale);
            w.MaxWeekMeters = data.StartRules.MaxWeekFor(start.Number);
            w.MaxStageMeters = data.StartRules.MaxStageFor(start.Number);
            w.TooLong = w.Route != null && w.MaxStageMeters.HasValue && w.Meters > w.MaxStageMeters.Value;
            w.WeekTooLong = w.Route != null && w.MaxWeekMeters.HasValue && start.OtherStagesMeters.HasValue &&
                            w.Meters + start.OtherStagesMeters.Value > w.MaxWeekMeters.Value;
            return w;
        }

        public static List<StartWalk> Walks(ZoneData data, double mapScale)
            => data.StartPlaces.Where(s => s.HasNumber).OrderBy(s => s.Number, StringComparer.OrdinalIgnoreCase).Select(s => Walk(data, s, mapScale)).ToList();

        static string M(double meters) => Math.Round(meters / 10) * 10 == 0 ? "0 m" : (Math.Round(meters / 10) * 10).ToString("N0", swedish) + " m";

        /// <summary>"1 240 m (högst 3 600 m per etapp)" with a warning if too long.</summary>
        public static string WalkText(StartWalk w)
        {
            if (w.Route == null)
                return "ingen arena inritad, avståndet kan inte mätas";
            string text = M(w.Meters);
            if (w.MaxStageMeters.HasValue)
                text += $" (högst {M(w.MaxStageMeters.Value)} per etapp)";
            if (w.TooLong)
                text += w.MaxWeekMeters.HasValue
                    ? $" \u2013 för långt, mer än {StagePercent(w)} av veckans {M(w.MaxWeekMeters.Value)}"
                    : " \u2013 för långt";
            if (w.WeekTooLong)
                text += $" \u2013 med övriga etapper ({M(w.Start.OtherStagesMeters.Value)}) blir veckan {M(w.Meters + w.Start.OtherStagesMeters.Value)}, mer än {M(w.MaxWeekMeters.Value)}";
            return text;
        }

        static string StagePercent(StartWalk w)
            => w.MaxWeekMeters.HasValue && w.MaxStageMeters.HasValue && w.MaxWeekMeters.Value > 0
                ? Math.Round(100 * w.MaxStageMeters.Value / w.MaxWeekMeters.Value).ToString("0", swedish) + " %"
                : "";

        /// <summary>
        /// True if a class name in a start's list means the class: the same name, the name split in
        /// parts ("H50-1", "D21 Kort-2" for "H50", "D21 Kort"), or the name in a longer entry
        /// ("D Para-I" for "Para-I").
        /// </summary>
        public static bool ClassMatches(string entry, string className)
        {
            string e = (entry ?? "").Trim(), c = (className ?? "").Trim();
            if (e.Length == 0 || c.Length == 0)
                return false;
            if (string.Equals(e, c, StringComparison.CurrentCultureIgnoreCase))
                return true;
            if (Regex.IsMatch(e, "^" + Regex.Escape(c) + @"-\d+$", RegexOptions.IgnoreCase))
                return true;
            // A longer entry that holds the whole name as words, for names that aren't just a sex and an age.
            return !Regex.IsMatch(c, @"^[DH]\d") &&
                   Regex.IsMatch(e, @"(^|\s)" + Regex.Escape(c) + @"($|\s)", RegexOptions.IgnoreCase);
        }

        /// <summary>The start place of a class, or null.</summary>
        public static StartPlace StartOf(ZoneData data, string className)
            => data.StartPlaces.FirstOrDefault(s => Entries(s.Classes).Any(e => ClassMatches(e, className)));

        /// <summary>
        /// The classes of a start's list, separated by "·", ";", a new line or a comma with a space
        /// after it. A comma inside a number ("Blå 2,5") doesn't separate.
        /// </summary>
        public static List<string> Entries(string startClasses)
            => Regex.Split(startClasses ?? "", @"\u00b7|;|\r?\n|,\s+")
                    .Select(s => s.Trim().TrimEnd(',')).Where(s => s.Length > 0).ToList();

        // ---- O-Ringen ----

        /// <summary>O-Ringen's start places: number, name and classes. "5" has no start of its own; "6" is split in 6a–6c.</summary>
        public static List<(string number, string name, string classes)> ORingenStarts()
        {
            return new List<(string, string, string)> {
                ("1", "Bagheera", "D18 Elit · D20 Elit · D21 Elit · H18 Elit · H20 Elit · H21 Elit"),
                ("2", "Audi / Din Bil", "D21 · D21 Lång · H18 · H20 · H21 · H21 Lång · H35 · H40 · H45 · H50-1 · H50-2"),
                ("3", "Chalmers", "D15 · D16 · D18 · D20 · D35 · D40 · D45 · D50 · D55 · H15 · H16 · H55 · H60 · H65 · H70"),
                ("4", "KungSängen", "D17-20 Kort · D21 Kort-1 · D21 Kort-2 · D35 Kort · D40 Kort · D45 Kort · H17-20 Kort · H21 Kort-1 · H21 Kort-2 · H35 Kort · H40 Kort · H45 Kort-1 · H45 Kort-2 · H50 Kort-1 · H50 Kort-2 · H55 Kort · H60 Kort · H65 Kort"),
                ("6a", "SIA Glass", "D21 Motion · D35 Motion · D45 Motion · H21 Motion · H35 Motion · H45 Motion · H55 Motion"),
                ("6b", "Loxam Ramirent", "Gul 5,0 · Gul 10,0 · Orange 4,0 · Orange 5,0 · Orange 6,0 · Svart 5,0 · Svart 7,5"),
                ("6c", "Tork", "D55 Motion · D65 Motion · D75 Motion · H65 Motion · H75 Motion · Orange 2,5 · Orange 3,3 · Blå 2,5 · Blå 3,5"),
                ("7", "Folksam", "D13 · D14 · D50 Kort · D55 Kort · D60 · D60 Kort · D65 · D65 Kort · D70 · D70 Kort · D75 · D80 · D85 · D90 · D95 · H13 · H14 · H70 Kort · H75 · H80 · H85 · H90 · H95"),
                ("8", "AD Bildelar", "D10 · D11 · D12 · D12 Kort · D14 Kort · D16 Kort · H10 · H11 · H12 · H12 Kort · H14 Kort · H16 Kort · Vit 2,5 / Prova på 2,5 · Para-I Etappstart · D Para-I · H Para-I · Inskolning · Gul 2,5 · Gul 3,5"),
            };
        }

        /// <summary>O-Ringen's classes, with a technical difficulty (color) for each. The colors can be changed.</summary>
        public static List<(string name, DifficultyLevel level)> ORingenClasses()
        {
            List<(string, DifficultyLevel)> list = new List<(string, DifficultyLevel)>();
            void Add(string name, DifficultyLevel level) => list.Add((name, level));
            foreach (string s in new[] { "D", "H" }) Add(s + "10", DifficultyLevel.White);
            foreach (string s in new[] { "D", "H" }) Add(s + "11", DifficultyLevel.Yellow);
            foreach (string s in new[] { "D", "H" }) { Add(s + "12", DifficultyLevel.Yellow); Add(s + "12 Kort", DifficultyLevel.White); }
            foreach (string s in new[] { "D", "H" }) Add(s + "13", DifficultyLevel.Orange);
            foreach (string s in new[] { "D", "H" }) { Add(s + "14", DifficultyLevel.Orange); Add(s + "14 Kort", DifficultyLevel.Yellow); }
            foreach (string s in new[] { "D", "H" }) Add(s + "15", DifficultyLevel.Violet);
            foreach (string s in new[] { "D", "H" }) { Add(s + "16", DifficultyLevel.Violet); Add(s + "16 Kort", DifficultyLevel.Orange); }
            Add("D17-20 Kort", DifficultyLevel.Black); Add("H17-20 Kort", DifficultyLevel.Black);
            foreach (int age in new[] { 18, 20 })
                foreach (string s in new[] { "D", "H" }) { Add($"{s}{age}", DifficultyLevel.Black); Add($"{s}{age} Elit", DifficultyLevel.Black); }
            foreach (string s in new[] { "D", "H" }) {
                Add(s + "21", DifficultyLevel.Black); Add(s + "21 Elit", DifficultyLevel.Black); Add(s + "21 Kort", DifficultyLevel.Black);
                Add(s + "21 Lång", DifficultyLevel.Black); Add(s + "21 Motion", DifficultyLevel.Orange);
            }
            foreach (int age in new[] { 35, 40, 45, 50, 55, 60, 65 }) {
                foreach (string s in new[] { "D", "H" }) {
                    Add($"{s}{age}", DifficultyLevel.Black);
                    Add($"{s}{age} Kort", DifficultyLevel.Black);
                    if (age == 35 || age == 45 || age == 55 || age == 65)
                        Add($"{s}{age} Motion", DifficultyLevel.Orange);
                }
            }
            foreach (string s in new[] { "D", "H" }) { Add(s + "70", DifficultyLevel.Blue); Add(s + "70 Kort", DifficultyLevel.Blue); }
            foreach (string s in new[] { "D", "H" }) { Add(s + "75", DifficultyLevel.Blue); Add(s + "75 Motion", DifficultyLevel.Orange); }
            foreach (int age in new[] { 80, 85, 90, 95 })
                foreach (string s in new[] { "D", "H" }) Add($"{s}{age}", DifficultyLevel.Blue);
            Add("Blå 2,5", DifficultyLevel.Blue); Add("Blå 3,5", DifficultyLevel.Blue);
            Add("Gul 2,5", DifficultyLevel.Yellow); Add("Gul 3,5", DifficultyLevel.Yellow); Add("Gul 5,0", DifficultyLevel.Yellow); Add("Gul 10,0", DifficultyLevel.Yellow);
            Add("Inskolning", DifficultyLevel.Green);
            Add("Orange 2,5", DifficultyLevel.Orange); Add("Orange 3,3", DifficultyLevel.Orange); Add("Orange 4,0", DifficultyLevel.Orange);
            Add("Orange 5,0", DifficultyLevel.Orange); Add("Orange 6,0", DifficultyLevel.Orange);
            Add("Para-I", DifficultyLevel.White);
            Add("Svart 5,0", DifficultyLevel.Black); Add("Svart 7,5", DifficultyLevel.Black);
            Add("Vit 2,5 / Prova på 2,5", DifficultyLevel.White);
            return list;
        }

        /// <summary>The start numbers to choose from: O-Ringen's, and those of the limits.</summary>
        public static List<string> NumberChoices(ZoneData data)
        {
            List<string> numbers = new List<string> { "" };
            foreach (string n in ORingenStarts().Select(x => x.number).Concat(data.StartRules.MaxWeekMeters.Select(m => m.number)).Concat(new[] { "5" }))
                if (!numbers.Contains(n, StringComparer.OrdinalIgnoreCase)) numbers.Add(n);
            return numbers.OrderBy(n => n.Length == 0 ? -1 : int.TryParse(new string(n.TakeWhile(char.IsDigit).ToArray()), out int v) ? v : 99)
                          .ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// Gives the start places O-Ringen's names and classes, by start number. Start places without a
        /// number get the free numbers in order. Returns how many were filled.
        /// </summary>
        public static int ApplyORingenStarts(ZoneData data)
        {
            List<(string number, string name, string classes)> template = ORingenStarts();
            HashSet<string> used = new HashSet<string>(data.StartPlaces.Where(s => s.HasNumber).Select(s => s.Number.Trim()), StringComparer.OrdinalIgnoreCase);
            Queue<string> free = new Queue<string>(template.Select(x => x.number).Where(n => !used.Contains(n)));
            foreach (StartPlace s in data.StartPlaces.Where(s => !s.HasNumber)) {
                if (free.Count == 0) break;
                s.Number = free.Dequeue();
            }
            int filled = 0;
            foreach (StartPlace s in data.StartPlaces.Where(s => s.HasNumber)) {
                (string number, string name, string classes) match = template.FirstOrDefault(x => string.Equals(x.number, s.Number.Trim(), StringComparison.OrdinalIgnoreCase));
                if (match.number == null)
                    continue;
                s.Name = match.name;
                s.Classes = match.classes;
                ++filled;
            }
            return filled;
        }

        /// <summary>
        /// Brings the start places in step with PurplePen's starts: one for each start (in the order
        /// given), with its place on the map; start places whose start is gone are dropped. Start place
        /// data that an earlier version kept on corridor starts is moved to the nearest PurplePen start
        /// within nearMm that has none yet. Returns true if anything changed.
        /// </summary>
        public static bool Sync(ZoneData data, IEnumerable<(int controlId, PointF location)> purplePenStarts, double nearMm)
        {
            bool changed = false;
            List<(int controlId, PointF location)> starts = purplePenStarts.ToList();
            List<StartPlace> places = new List<StartPlace>();
            foreach ((int id, PointF location) in starts) {
                StartPlace sp = data.FindStartPlace(id);
                if (sp == null) {
                    sp = new StartPlace { ControlId = id, Location = location };
                    changed = true;
                }
                else if (sp.Location != location) {
                    sp.Location = location;
                    changed = true;
                }
                places.Add(sp);
            }
            if (places.Count != data.StartPlaces.Count || places.Except(data.StartPlaces).Any())
                changed = true;
            data.StartPlaces = places;

            // Move start places from corridor starts (earlier version).
            foreach (CorridorTerminal t in data.Terminals.Where(t => t.HasOldStartPlace)) {
                StartPlace target = places.Where(p => !p.HasNumber && string.IsNullOrWhiteSpace(p.Classes) && ZoneGeometry.Distance(p.Location, t.Location) <= nearMm)
                                          .OrderBy(p => ZoneGeometry.Distance(p.Location, t.Location)).FirstOrDefault();
                if (target == null)
                    continue;
                target.Number = t.StartNumber;
                target.Name = string.IsNullOrWhiteSpace(target.Name) ? t.Name : target.Name;
                target.Classes = t.StartClasses;
                target.Via = new List<PointF>(t.Via);
                target.OtherStagesMeters = t.OtherStagesMeters;
                t.StartNumber = t.StartClasses = "";
                t.Via.Clear();
                t.OtherStagesMeters = null;
                changed = true;
            }
            return changed;
        }

        /// <summary>Keeps the start places' places on the map up to date (they follow PurplePen's starts). Not undoable: it's only a copy.</summary>
        public static void UpdateLocations(ZoneData data, IEnumerable<(int controlId, PointF location)> purplePenStarts)
        {
            foreach ((int id, PointF location) in purplePenStarts) {
                StartPlace sp = data.FindStartPlace(id);
                if (sp != null)
                    sp.Location = location;
            }
        }

        /// <summary>A course's start place problem: its classes start at another start place than the course does.</summary>
        public static IEnumerable<(string text, PointF at)> CheckCourseStart(ZoneData data, CheckCourse course, double mapScale)
        {
            CheckControl start = course.Controls.FirstOrDefault(c => c.Kind == CheckControlKind.Start);
            if (start == null || course.CourseId == 0)
                yield break;
            foreach (ZoneClass c in data.Classes.Where(c => c.CourseId == course.CourseId)) {
                StartPlace place = StartOf(data, c.Name);
                if (place == null)
                    continue;
                bool same = start.ControlId != 0 ? start.ControlId == place.ControlId : ZoneGeometry.Distance(place.Location, start.Location) < 0.5;
                if (!same) {
                    StartPlace actual = data.FindStartPlace(start.ControlId);
                    string where = actual != null && actual.HasNumber ? $"vid {Title(actual)}" : "vid en annan start";
                    yield return ($"{c.Name} ska starta vid {Title(place)}, men banan startar {where}.", start.Location);
                }
            }
        }

        /// <summary>The start place at (or very near) a corridor start, for showing in its information.</summary>
        public static StartPlace At(ZoneData data, PointF location, double nearMm)
            => data.StartPlaces.Where(s => s.HasNumber && ZoneGeometry.Distance(s.Location, location) <= nearMm)
                               .OrderBy(s => ZoneGeometry.Distance(s.Location, location)).FirstOrDefault();
    }
}
