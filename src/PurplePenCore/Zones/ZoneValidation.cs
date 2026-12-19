// Zones and corridors for PurplePen (PurplePenZones fork).
// The Swedish class template, and checking courses against corridors and zones.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace PurplePen.Zones
{
    public static class ZoneClassTemplate
    {
        /// <summary>
        /// Usual Swedish classes with their difficulty levels, from Svensk Orientering's document on
        /// classes, difficulty levels and course lengths (2022-03-25). All of it can be changed.
        /// </summary>
        public static List<(string name, DifficultyLevel level)> Swedish()
        {
            var list = new List<(string, DifficultyLevel)> {
                ("Inskolning", DifficultyLevel.Green),
                ("D10", DifficultyLevel.White), ("H10", DifficultyLevel.White),
                ("D12", DifficultyLevel.Yellow), ("H12", DifficultyLevel.Yellow),
                ("D14", DifficultyLevel.Orange), ("H14", DifficultyLevel.Orange),
                ("D16", DifficultyLevel.Violet), ("H16", DifficultyLevel.Violet),
            };
            foreach (int age in new[] { 18, 20, 21, 35, 40, 45, 50, 55, 60, 65 }) {
                list.Add(("D" + age.ToString(CultureInfo.InvariantCulture), DifficultyLevel.Black));
                list.Add(("H" + age.ToString(CultureInfo.InvariantCulture), DifficultyLevel.Black));
            }
            foreach (int age in new[] { 70, 75, 80, 85, 90, 95 }) {
                list.Add(("D" + age.ToString(CultureInfo.InvariantCulture), DifficultyLevel.Blue));
                list.Add(("H" + age.ToString(CultureInfo.InvariantCulture), DifficultyLevel.Blue));
            }
            list.Add(("Öppen mycket lätt", DifficultyLevel.White));
            list.Add(("Öppen lätt", DifficultyLevel.Yellow));
            list.Add(("Öppen medelsvår", DifficultyLevel.Orange));
            list.Add(("Öppen svår kort", DifficultyLevel.Blue));
            list.Add(("Öppen svår", DifficultyLevel.Black));
            return list;
        }

        /// <summary>Adds the template classes whose names aren't used yet. Returns how many were added.</summary>
        public static int AddMissing(ZoneData data)
        {
            int added = 0;
            foreach ((string name, DifficultyLevel level) in Swedish()) {
                if (data.Classes.Any(c => string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase)))
                    continue;
                data.Classes.Add(new ZoneClass { Id = data.NextId(), Name = name, Level = level });
                ++added;
            }
            return added;
        }
    }

    public enum CheckControlKind { Normal, Start, Finish, Other }

    /// <summary>A control (or start or finish) of a course, for checking.</summary>
    public class CheckControl
    {
        public string Label = "";      // e.g. "31", "Start", "Mål"
        public PointF Location;
        public int ControlId;          // the same control in several courses has the same id; 0 if unknown
        public string Code = "";       // control code, e.g. "141"; empty for start and finish
        public CheckControlKind Kind = CheckControlKind.Normal;
    }

    /// <summary>A course to check: its controls, and its legs as pairs of indexes into Controls.</summary>
    public class CheckCourse
    {
        public int CourseId;
        public string Name = "";
        public double? LengthKm;      // the course's length, null if not known (e.g. score courses)
        public List<CheckControl> Controls = new List<CheckControl>();
        public List<(int from, int to)> Legs = new List<(int, int)>();
    }

    /// <summary>A problem found when checking a course, with where it is on the map if it has a place.</summary>
    public class CourseProblem
    {
        public string Text = "";
        public PointF? At;               // a control, the middle of a leg, ...
        public PointF? LineFrom, LineTo; // a line to mark, e.g. across a narrow passage
        public bool IsTip;               // a suggestion rather than an error

        public override string ToString() => Text;
    }

    public static class ZoneValidation
    {
        /// <summary>How far outside the target length a course may be before it is reported: 10 %.</summary>
        public const double LengthTolerance = 0.10;

        /// <summary>
        /// Checks one course against the corridors of its classes' level and against the zones.
        /// Returns the problems found, as readable lines; empty if all is well.
        /// </summary>
        /// <param name="mapScale">Scale of the map, for the length of the corridor's shortest route; 0 to skip that check.</param>
        public static List<string> Check(ZoneData data, CheckCourse course, double mapScale = 0)
            => CheckDetailed(data, course, mapScale).Select(p => p.Text).ToList();

        /// <summary>As Check, with where each problem is, for marking it on the map.</summary>
        /// <param name="allCourses">All courses, so a suggested liquid control can be shared; may be null.</param>
        public static List<CourseProblem> CheckDetailed(ZoneData data, CheckCourse course, double mapScale = 0, IReadOnlyList<CheckCourse> allCourses = null)
        {
            List<CourseProblem> problems = new List<CourseProblem>();
            void Add(string text, PointF? at = null) => problems.Add(new CourseProblem { Text = text, At = at });
            PointF Middle(CheckControl a, CheckControl b) => new PointF((a.Location.X + b.Location.X) / 2, (a.Location.Y + b.Location.Y) / 2);

            // Level of the course, from its classes.
            List<DifficultyLevel> levels = data.LevelsOfCourse(course.CourseId);
            Corridor corridor = null;
            if (levels.Count == 0) {
                Add("Ingen klass med färg är kopplad till banan, så den kan inte kontrolleras mot stråk.");
            }
            else if (levels.Count > 1) {
                Add("Banan har klasser med olika färger: " + string.Join(", ", levels.Select(ZoneInfo.LevelName)) + ".");
            }
            else {
                DifficultyLevel level = levels[0];
                List<Corridor> candidates = data.CorridorsOfLevel(level).Where(c => c.Points.Length >= 3).ToList();
                if (candidates.Count == 0) {
                    Add($"Det finns inget stråk i färgen {ZoneInfo.LevelName(level).ToLower(CultureInfo.GetCultureInfo("sv-SE"))}.");
                }
                else {
                    // The corridor this course belongs to: the one that holds most of its controls.
                    corridor = candidates
                        .OrderByDescending(c => course.Controls.Count(k => ZoneGeometry.Locate(k.Location, c.Points) != PointLocation.Outside))
                        .First();
                    string corridorName = ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Corridor, corridor.Id));
                    foreach (CheckControl k in course.Controls) {
                        if (ZoneGeometry.Locate(k.Location, corridor.Points) == PointLocation.Outside)
                            Add($"{k.Label} ligger utanför stråket {corridorName}.", k.Location);
                    }

                    // Straight legs that leave the corridor although both ends are in it.
                    // (A leg to a control outside is already reported through that control.)
                    foreach ((int from, int to) in course.Legs) {
                        if (from < 0 || to < 0 || from >= course.Controls.Count || to >= course.Controls.Count)
                            continue;
                        CheckControl a = course.Controls[from], b = course.Controls[to];
                        if (ZoneGeometry.Locate(a.Location, corridor.Points) == PointLocation.Outside ||
                            ZoneGeometry.Locate(b.Location, corridor.Points) == PointLocation.Outside)
                            continue;
                        if (ZoneGeometry.SegmentLeavesPolygon(a.Location, b.Location, corridor.Points))
                            Add($"Sträckan {a.Label}–{b.Label} går rakt utanför stråket {corridorName}. Kontrollera vägvalen.", Middle(a, b));
                    }

                    // A corridor whose shortest way from start to finish is already longer than the target.
                    (double min, double max)? target = CourseLengths.TargetRangeOfCourse(data, course.CourseId);
                    List<TerminalPairRoute> routes = CorridorAnalysis.RoutesForAllPairs(data, corridor);
                    if (target.HasValue && mapScale > 0) {
                        TerminalPairRoute shortest = CorridorAnalysis.Shortest(routes);
                        if (shortest != null) {
                            double routeKm = ZoneGeometry.MapMmToMeters(shortest.Route.LengthMm, mapScale) / 1000.0;
                            if (Math.Round(routeKm, 1) > Math.Round(target.Value.max, 1))
                                Add($"Stråkets kortaste väg från start till mål är {CourseLengths.FormatKm(routeKm)}, längre än riktlängden {CourseLengths.FormatRange(target.Value)}.");
                        }
                    }

                    // Narrow passages where the runners' way goes through the corridor.
                    if (mapScale > 0) {
                        double maxWidthMm = CorridorWidth.NarrowMeters * 1000 / mapScale;
                        IEnumerable<IReadOnlyList<PointF>> ways = routes.Where(r => r.Route.Found).Select(r => (IReadOnlyList<PointF>)r.Route.Points);
                        foreach (NarrowPassage narrow in CorridorWidth.NarrowPassages(corridor.Points, ways, maxWidthMm)) {
                            problems.Add(new CourseProblem {
                                Text = $"Stråket {corridorName} är bara {Math.Round(ZoneGeometry.MapMmToMeters(narrow.WidthMm, mapScale)):0} m brett där vägen passerar " +
                                       $"(under {CorridorWidth.NarrowMeters:0} m). Det kan bli en flaskhals.",
                                At = narrow.Middle, LineFrom = narrow.A, LineTo = narrow.B
                            });
                        }
                    }
                }
            }

            // Course length against the target length of its classes.
            (double min, double max)? targetRange = CourseLengths.TargetRangeOfCourse(data, course.CourseId);
            double? deviation = CourseLengths.Deviation(course.LengthKm, targetRange);
            if (deviation.HasValue && Math.Abs(deviation.Value) > LengthTolerance) {
                Add($"Banan är {CourseLengths.FormatKm(course.LengthKm.Value)}, riktlängden är {CourseLengths.FormatRange(targetRange.Value)} " +
                             $"({CourseLengths.FormatPercent(deviation.Value)}).");
            }

            // Controls in zones where they don't belong.
            foreach (CheckControl k in course.Controls) {
                foreach (Zone zone in data.Zones.Where(z => !z.IsLine && z.Points.Length >= 3)) {
                    if (ZoneGeometry.Locate(k.Location, zone.Points) == PointLocation.Outside)
                        continue;
                    string zoneName = ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Zone, zone.Id));
                    if (ZoneKindInfo.IsOutOfBounds(zone.Kind))
                        Add($"{k.Label} ligger i förbjudet område ({zoneName}).", k.Location);
                    else if (zone.Kind == ZoneKind.GameRefugeUnmarked)
                        Add($"{k.Label} ligger i en omarkerad viltzon ({zoneName}).", k.Location);
                    else if (zone.Kind == ZoneKind.AvoidControls)
                        Add($"{k.Label} ligger i en zon där kontroller ska undvikas ({zoneName}).", k.Location);
                }
            }

            // Controls and straight legs in areas of the map that shall not be entered (520).
            IReadOnlyList<PointF[]> mapAreas = ZoneMapObstacles.Current;
            if (mapAreas.Count > 0) {
                foreach (CheckControl k in course.Controls) {
                    if (ZoneMapObstacles.AreaAt(k.Location, mapAreas) != null)
                        Add($"{k.Label} ligger i ett område som inte får beträdas (520 på kartan).", k.Location);
                }
                foreach ((int from, int to) in course.Legs) {
                    if (from < 0 || to < 0 || from >= course.Controls.Count || to >= course.Controls.Count)
                        continue;
                    CheckControl a = course.Controls[from], b = course.Controls[to];
                    RectangleF legBounds = ZoneGeometry.Bounds(new[] { a.Location, b.Location });
                    if (ZoneMapObstacles.Within(mapAreas, legBounds).Any(area => ZoneGeometry.SegmentEntersPolygon(a.Location, b.Location, area)))
                        Add($"Sträckan {a.Label}–{b.Label} går rakt genom ett område som inte får beträdas (520 på kartan). Kontrollera vägvalen.", Middle(a, b));
                }
            }

            // Straight legs through zones that competitors may not, or should not, enter.
            foreach ((int from, int to) in course.Legs) {
                if (from < 0 || to < 0 || from >= course.Controls.Count || to >= course.Controls.Count)
                    continue;
                CheckControl a = course.Controls[from], b = course.Controls[to];
                foreach (Zone zone in data.ZonesCoursesMustAvoid()) {
                    if (!ZoneGeometry.SegmentEntersPolygon(a.Location, b.Location, zone.Points))
                        continue;
                    string zoneName = ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Zone, zone.Id));
                    string what = ZoneKindInfo.IsOutOfBounds(zone.Kind) ? "förbjudet område" : "en omarkerad viltzon";
                    Add($"Sträckan {a.Label}–{b.Label} går rakt genom {what} ({zoneName}). Kontrollera vägvalen.", Middle(a, b));
                }
            }

            // The course starts where its classes' start place is.
            foreach ((string text, PointF at) in StartPlaces.CheckCourseStart(data, course, mapScale))
                Add(text, at);

            // Liquids about every few km: one drawn near the course, at a control or between controls.
            if (mapScale > 0 && data.RadioRules.LiquidEveryKm > 0) {
                CoursePositions positions = CoursePositions.Create(data, course, mapScale);
                if (positions.TotalKm > 0) {
                    List<CoursePositions> others = (allCourses ?? new[] { course })
                        .Select(c => c == course ? positions : CoursePositions.Create(data, c, mapScale)).ToList();
                    if (!others.Contains(positions))
                        others.Add(positions);
                    foreach (LiquidNeed need in RadioPlanner.LiquidNeeds(data, positions, others, data.RadioRules, mapScale)) {
                        if (need.Existing == null)
                            Add(RadioPlanner.MissingLiquidText(need), need.At);
                    }
                }
            }

            // Tips: zones where controls should be placed, in this course's corridor, without a control.
            if (corridor != null) {
                foreach (Zone zone in data.Zones.Where(z => z.Kind == ZoneKind.PreferControls && !z.IsLine && z.Points.Length >= 3)) {
                    if (!Overlaps(zone.Points, corridor.Points))
                        continue;
                    if (course.Controls.Any(k => ZoneGeometry.Locate(k.Location, zone.Points) != PointLocation.Outside))
                        continue;
                    string zoneName = ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Zone, zone.Id));
                    problems.Add(new CourseProblem {
                        Text = $"Tips: banan har ingen kontroll i zonen där kontroller ska läggas ({zoneName}).",
                        At = ZoneGeometry.LabelPoint(zone.Points), IsTip = true
                    });
                }
            }

            return problems;
        }

        // True if two polygons share some area: a corner of one inside the other, or crossing edges.
        static bool Overlaps(IReadOnlyList<PointF> a, IReadOnlyList<PointF> b)
        {
            if (a.Any(p => ZoneGeometry.Locate(p, b) == PointLocation.Inside) || b.Any(p => ZoneGeometry.Locate(p, a) == PointLocation.Inside))
                return true;
            for (int i = 0; i < a.Count; ++i)
                for (int j = 0; j < b.Count; ++j)
                    if (ZoneGeometry.SegmentsProperlyIntersect(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count]))
                        return true;
            return false;
        }

        /// <summary>A report for several courses: a heading per course, then its problems or "Inga problem".</summary>
        public static string Report(ZoneData data, IEnumerable<CheckCourse> courses, double mapScale = 0)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            int total = 0;
            int mapAreas = ZoneMapObstacles.Current.Count;
            sb.AppendLine(mapAreas == 0
                ? "Kartan har inga områden med symbol 520 (eller ingen OCAD- eller OOM-karta är laddad)."
                : $"Kartan har {mapAreas} områden med symbol 520. Kortaste vägarna går runt dem och sträckor genom dem rapporteras.");
            sb.AppendLine();

            List<StartWalk> walks = StartPlaces.Walks(data, mapScale);
            if (walks.Count > 0) {
                sb.AppendLine("Startplatser, väg från arenan:");
                foreach (StartWalk w in walks) {
                    sb.AppendLine($"  {(w.TooLong || w.WeekTooLong ? "\u2022" : "\u2713")} {StartPlaces.Title(w.Start)}: {StartPlaces.WalkText(w)}");
                    if (w.TooLong || w.WeekTooLong) ++total;
                }
                sb.AppendLine();
            }
            List<CheckCourse> courseList = courses.ToList();
            foreach (CheckCourse course in courseList) {
                List<string> problems = CheckDetailed(data, course, mapScale, courseList).Select(p => p.Text).ToList();
                total += problems.Count;
                List<DifficultyLevel> levels = data.LevelsOfCourse(course.CourseId);
                string levelText = levels.Count == 1 ? " (" + ZoneInfo.LevelName(levels[0]) + ")" : "";
                string lengthText = CourseLengths.CompareText(course.LengthKm, CourseLengths.TargetRangeOfCourse(data, course.CourseId));
                sb.AppendLine(course.Name + levelText + (lengthText.Length > 0 ? " \u2013 " + lengthText : ""));
                if (problems.Count == 0)
                    sb.AppendLine("  Inga problem.");
                foreach (string p in problems)
                    sb.AppendLine("  • " + p);
                sb.AppendLine();
            }
            sb.Append(total == 0 ? "Inga problem hittades." : $"{total} saker att titta på.");
            return sb.ToString();
        }
    }
}
