// Zones and corridors for PurplePen (PurplePenZones fork).
// Works out what to draw on screen for zones and corridors, as plain colored lines:
// edges, hatching, the shortest routes and the starts and finishes. ZoneFormatter hands
// the lines to PurplePen's drawing. Kept separate so that it can be tested on its own.
//
// Zones are hatched rather than filled, so the map stays readable underneath. Corridors get
// a dashed edge and a sparse hatch at 45°, where every difficulty level has its own fixed
// slot in the pattern: where corridors overlap, their lines lie side by side.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PurplePen.Zones
{
    /// <summary>One line to draw. Sizes are in map millimeters.</summary>
    public class ZoneDrawingLine
    {
        public PointF[] Points;     // an open polyline; closed shapes repeat the first point at the end
        public uint Color;          // ARGB
        public float Width;
        public bool Dashed;
        public float DashLength;
        public float GapLength;

        public override string ToString() => $"{Points.Length} points, color {Color:X8}, width {Width}, dashed {Dashed}";
    }

    /// <summary>A text to draw, centered on a point. Sizes are in map millimeters.</summary>
    public class ZoneDrawingLabel
    {
        public string Text;
        public PointF Center;
        public float DigitHeight;
        public uint Color;          // ARGB
        public bool Bold;
        public float HaloWidth;     // width of a white outline around the letters, mm; 0 for none

        public override string ToString() => $"\"{Text}\" at {Center}";
    }

    public class ZoneDrawingOptions
    {
        public bool ShowZones = true;
        public bool ShowCorridors = true;
        public bool ShowShortestRoutes = true;
        public bool ShowNames = true;       // names of zones and corridors, and the corridors' lengths
        public bool ShowWarnings = true;    // problems of the shown course, marked on the map
        public bool ShowFacilities = false; // function places (liquids, radio, ...)
        public bool ZonesOnTop = false;     // zones drawn over corridors; normally corridors are on top
        public bool TextOutline = true;     // thin white outline around texts
        public bool ShowStartWalks = true;  // start places and the walk to them from the arena
        public HashSet<DifficultyLevel> HiddenLevels = new HashSet<DifficultyLevel>();

        /// <summary>
        /// Areas from the map that shall not be entered (ISOM 520), as obstacles for routes.
        /// Null for the areas of the map now loaded (ZoneMapObstacles).
        /// </summary>
        public List<PointF[]> MapObstacles = null;
    }

    public static class ZoneDrawing
    {
        // Zones
        const float ZoneEdgeWidth = 0.3F;
        const float ZoneHatchWidth = 0.12F;
        const float ZoneHatchSpacing = 2.0F;
        const double ZoneHatchTint = 0.45;        // hatch lines lighter than the edge, so text and map stay readable
        const float ParkingLineWidth = 0.8F;

        // Corridors
        const float CorridorEdgeWidth = 0.45F;
        const float CorridorEdgeDash = 2.0F;
        const float CorridorEdgeGap = 0.8F;
        const float CorridorHatchWidth = 0.18F;
        const double CorridorHatchTint = 0.35;
        const float CorridorHatchSlot = 0.5F;      // one slot per level; the pattern repeats every 8 slots
        const float CorridorHatchAngle = 45F;

        // Routes, starts and finishes
        const float RouteWidth = 0.3F;
        const float RouteDash = 1.0F;
        const float RouteGap = 0.5F;
        const float TerminalWidth = 0.3F;
        const uint TerminalColor = 0xFF444444;

        /// <summary>Screen color (ARGB) of a zone kind.</summary>
        public static uint ZoneColor(ZoneKind kind)
        {
            switch (kind) {
                case ZoneKind.GameRefugeUnmarked: return 0xFF6B8E23;
                case ZoneKind.GameRefugeOnMap:
                case ZoneKind.GameRefugeTapedContinuous:
                case ZoneKind.GameRefugeTapedIntermittent: return 0xFFA03AA0;
                case ZoneKind.Parking: return 0xFF5B7290;
                case ZoneKind.Arena: return 0xFFA07A30;
                case ZoneKind.Transport: return 0xFF777777;
                case ZoneKind.NatureConsideration: return 0xFF4A8A3A;
                case ZoneKind.AvoidControls: return 0xFFD84315;
                case ZoneKind.PreferControls: return 0xFF00897B;
                case ZoneKind.GoodMobileCoverage: return 0xFF1E88E5;
                case ZoneKind.PoorMobileCoverage: return 0xFF6D4C41;
                default: return 0xFF000000;
            }
        }

        public static List<ZoneDrawingLine> Create(ZoneData data, ZoneDrawingOptions options = null)
        {
            options = options ?? new ZoneDrawingOptions();
            List<ZoneDrawingLine> lines = new List<ZoneDrawingLine>();

            // Later lines are drawn on top. Normally corridors lie over zones; ZonesOnTop turns that round.
            List<ZoneDrawingLine> zoneLines = new List<ZoneDrawingLine>();
            if (options.ShowZones) {
                foreach (Zone zone in data.Zones)
                    AddZone(zoneLines, zone);
            }

            List<ZoneDrawingLine> corridorLines = new List<ZoneDrawingLine>();
            if (options.ShowCorridors) {
                List<Corridor> visible = data.Corridors.Where(c => !c.Hidden && !options.HiddenLevels.Contains(c.Level) && c.Points.Length >= 3).ToList();
                foreach (Corridor corridor in visible)
                    AddCorridor(corridorLines, corridor);

                if (options.ShowShortestRoutes) {
                    foreach (Corridor corridor in visible)
                        AddRoutes(corridorLines, data, corridor, options.MapObstacles);
                }

                AddTerminals(corridorLines, data, visible);
            }

            if (options.ZonesOnTop) {
                lines.AddRange(corridorLines);
                lines.AddRange(zoneLines);
            }
            else {
                lines.AddRange(zoneLines);
                lines.AddRange(corridorLines);
            }

            // The walk from the arena to each start place.
            if (options.ShowStartWalks) {
                foreach (CorridorTerminal t in data.Terminals.Where(t => t.IsStartPlace)) {
                    PointF[] route = StartPlaces.RouteFor(data, t);
                    if (route != null)
                        lines.Add(new ZoneDrawingLine { Points = route, Color = StartWalkColor, Width = 0.35F, Dashed = true, DashLength = 2.0F, GapLength = 0.8F });
                }
            }

            // Function places on top of everything, as they are points.
            if (options.ShowFacilities) {
                foreach (Facility f in data.Facilities)
                    lines.Add(new ZoneDrawingLine { Points = Circle(f.Location, FacilityRadius), Color = FacilityColor(f.Kind), Width = 0.3F });
            }

            return lines;
        }

        /// <summary>
        /// Texts to show on the map, so they can be read without clicking: the name of each zone,
        /// the estimated number of cars at each parking, and for each corridor its name, the length
        /// of its shortest route and the target length of the classes in its color. The texts are
        /// placed where they cover as few lines as possible and get a white outline.
        /// No labels without a map scale.
        /// </summary>
        public static List<ZoneDrawingLabel> CreateLabels(ZoneData data, double mapScale, ParkingSettings parking, ZoneDrawingOptions options = null)
        {
            return ZoneLabels.Create(data, mapScale, parking, options ?? new ZoneDrawingOptions());
        }

        /// <summary>The second line of a corridor's label: "kortast 2,4 km · rikt 3,2–3,6 km". Empty if neither is known.</summary>
        public static string RouteLabel(ZoneData data, Corridor corridor, double? routeKm)
        {
            List<string> parts = new List<string>();
            if (routeKm.HasValue)
                parts.Add("kortast " + CourseLengths.FormatKm(routeKm.Value));
            (double min, double max)? target = CourseLengths.TargetRangeOfLevel(data, corridor.Level);
            if (target.HasValue)
                parts.Add("rikt " + CourseLengths.FormatRange(target.Value));
            return string.Join(" \u00b7 ", parts);
        }

        public const float FacilityRadius = 2.2F;
        public const uint StartWalkColor = 0xFF303030;

        /// <summary>Color of a function place's ring and letter.</summary>
        public static uint FacilityColor(FacilityKind kind)
        {
            switch (kind) {
                case FacilityKind.Liquids: return 0xFF0070C0;     // blue
                case FacilityKind.Radio: return 0xFF404040;       // dark grey
                case FacilityKind.MapExchange: return 0xFF2E7D32; // green
                case FacilityKind.FirstAid: return 0xFFD00000;    // red
                default: return 0xFF6A4C93;
            }
        }

        /// <summary>The letter in a function place's ring.</summary>
        public static string FacilityLetter(FacilityKind kind)
        {
            switch (kind) {
                case FacilityKind.Liquids: return "V";
                case FacilityKind.Radio: return "R";
                case FacilityKind.MapExchange: return "K";
                case FacilityKind.FirstAid: return "+";
                default: return "F";
            }
        }

        public const uint WarningColor = 0xFFE00000;
        public const uint TipColor = 0xFF1F6FD0;
        const float WarningRadius = 4.5F, WarningWidth = 0.35F;

        /// <summary>
        /// Marks for the problems of a course: a red ring where a problem is (a control, the middle
        /// of a leg), a red line across a narrow passage, and a blue dashed ring for tips.
        /// Problems without a place get no mark.
        /// </summary>
        public static List<ZoneDrawingLine> CreateWarningLines(IEnumerable<CourseProblem> problems)
        {
            List<ZoneDrawingLine> lines = new List<ZoneDrawingLine>();
            HashSet<(float, float, bool)> marked = new HashSet<(float, float, bool)>();
            foreach (CourseProblem problem in problems) {
                uint color = problem.IsTip ? TipColor : WarningColor;
                if (problem.LineFrom.HasValue && problem.LineTo.HasValue)
                    lines.Add(new ZoneDrawingLine { Points = new[] { problem.LineFrom.Value, problem.LineTo.Value }, Color = color, Width = WarningWidth + 0.1F });
                // One ring per place, even when a control has several problems.
                if (problem.At.HasValue && marked.Add((problem.At.Value.X, problem.At.Value.Y, problem.IsTip))) {
                    lines.Add(new ZoneDrawingLine {
                        Points = Circle(problem.At.Value, WarningRadius), Color = color, Width = WarningWidth,
                        Dashed = problem.IsTip, DashLength = 1.2F, GapLength = 0.6F
                    });
                }
            }
            return lines;
        }

        /// <summary>A color mixed with white: fraction 0 gives the color, 1 gives white.</summary>
        public static uint Tint(uint argb, double fraction)
        {
            uint Mix(int shift)
            {
                double v = (argb >> shift) & 0xFF;
                return (uint)Math.Round(v + (255 - v) * fraction) << shift;
            }
            return (argb & 0xFF000000) | Mix(16) | Mix(8) | Mix(0);
        }

        /// <summary>
        /// A color dark enough to read as thin text on a light map: lighter colors such as yellow
        /// are darkened, keeping their hue. Dark colors are returned as they are.
        /// </summary>
        public static uint ReadableTextColor(uint argb)
        {
            double r = (argb >> 16) & 0xFF, g = (argb >> 8) & 0xFF, b = argb & 0xFF;
            for (int i = 0; i < 20 && Luminance(r, g, b) > 0.30; ++i) {
                r *= 0.88; g *= 0.88; b *= 0.88;
            }
            return (argb & 0xFF000000) | ((uint)Math.Round(r) << 16) | ((uint)Math.Round(g) << 8) | (uint)Math.Round(b);
        }

        // Relative luminance (WCAG) of an sRGB color with components 0–255.
        static double Luminance(double r, double g, double b)
        {
            double Lin(double c) { c /= 255; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
            return 0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(b);
        }

        static void AddZone(List<ZoneDrawingLine> lines, Zone zone)
        {
            uint color = ZoneColor(zone.Kind);

            if (zone.IsLine) {
                if (zone.Points.Length >= 2)
                    lines.Add(new ZoneDrawingLine { Points = zone.Points.ToArray(), Color = color, Width = ParkingLineWidth });
                return;
            }
            if (zone.Points.Length < 3)
                return;

            // Out-of-bounds zones are drawn as real ISOM 709 with the courses (ZonePrintFormatter),
            // exactly as they will be printed, so they aren't drawn here as well.
            if (ZoneKindInfo.IsOutOfBounds(zone.Kind))
                return;

            uint hatchColor = Tint(color, ZoneHatchTint);
            foreach (PointF[] hatch in ZoneGeometry.HatchLines(zone.Points, 135, ZoneHatchSpacing, 0))
                lines.Add(new ZoneDrawingLine { Points = hatch, Color = hatchColor, Width = ZoneHatchWidth });

            bool dashedEdge = zone.Kind == ZoneKind.GameRefugeUnmarked;
            lines.Add(new ZoneDrawingLine {
                Points = Closed(zone.Points), Color = color, Width = ZoneEdgeWidth,
                Dashed = dashedEdge, DashLength = 1.0F, GapLength = 0.8F
            });
        }

        static void AddCorridor(List<ZoneDrawingLine> lines, Corridor corridor)
        {
            uint color = DifficultyLevelInfo.EdgeColor(corridor.Level);
            float period = CorridorHatchSlot * DifficultyLevelInfo.HatchSlotCount;
            float offset = CorridorHatchSlot * DifficultyLevelInfo.HatchSlot(corridor.Level);

            uint hatchColor = Tint(color, CorridorHatchTint);
            foreach (PointF[] hatch in ZoneGeometry.HatchLines(corridor.Points, CorridorHatchAngle, period, offset))
                lines.Add(new ZoneDrawingLine { Points = hatch, Color = hatchColor, Width = CorridorHatchWidth });

            lines.Add(new ZoneDrawingLine {
                Points = Closed(corridor.Points), Color = color, Width = CorridorEdgeWidth,
                Dashed = true, DashLength = CorridorEdgeDash, GapLength = CorridorEdgeGap
            });
        }

        static void AddRoutes(List<ZoneDrawingLine> lines, ZoneData data, Corridor corridor, List<PointF[]> mapObstacles)
        {
            uint color = DifficultyLevelInfo.EdgeColor(corridor.Level);
            IEnumerable<IReadOnlyList<PointF>> obstacles = mapObstacles?.Select(o => (IReadOnlyList<PointF>)o);
            foreach (TerminalPairRoute pair in CorridorAnalysis.RoutesForAllPairs(data, corridor, obstacles)) {
                if (pair.Route.Found && pair.Route.Points.Length >= 2) {
                    lines.Add(new ZoneDrawingLine {
                        Points = pair.Route.Points.ToArray(), Color = color, Width = RouteWidth,
                        Dashed = true, DashLength = RouteDash, GapLength = RouteGap
                    });
                }
            }
        }

        static void AddTerminals(List<ZoneDrawingLine> lines, ZoneData data, List<Corridor> visibleCorridors)
        {
            HashSet<int> used = new HashSet<int>(visibleCorridors.SelectMany(c => c.StartIds.Concat(c.FinishIds)));
            foreach (CorridorTerminal terminal in data.Terminals) {
                if (!used.Contains(terminal.Id))
                    continue;
                PointF p = terminal.Location;
                if (terminal.IsFinish) {
                    lines.Add(new ZoneDrawingLine { Points = Circle(p, 2.0F), Color = TerminalColor, Width = TerminalWidth });
                    lines.Add(new ZoneDrawingLine { Points = Circle(p, 2.8F), Color = TerminalColor, Width = TerminalWidth });
                }
                else {
                    // Triangle pointing up (map y grows upwards), side about 4.5 mm.
                    const float r = 2.6F;
                    PointF[] triangle = Enumerable.Range(0, 4).Select(i => {
                        double a = (90 + 120 * i) * Math.PI / 180;
                        return new PointF(p.X + (float)(r * Math.Cos(a)), p.Y + (float)(r * Math.Sin(a)));
                    }).ToArray();
                    lines.Add(new ZoneDrawingLine { Points = triangle, Color = TerminalColor, Width = TerminalWidth });
                }
            }
        }

        static PointF[] Closed(PointF[] polygon)
        {
            PointF[] result = new PointF[polygon.Length + 1];
            Array.Copy(polygon, result, polygon.Length);
            result[polygon.Length] = polygon[0];
            return result;
        }

        static PointF[] Circle(PointF center, float radius)
        {
            const int segments = 24;
            PointF[] result = new PointF[segments + 1];
            for (int i = 0; i <= segments; ++i) {
                double a = 2 * Math.PI * i / segments;
                result[i] = new PointF(center.X + (float)(radius * Math.Cos(a)), center.Y + (float)(radius * Math.Sin(a)));
            }
            return result;
        }
    }
}
