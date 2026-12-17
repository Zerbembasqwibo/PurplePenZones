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

        public override string ToString() => $"\"{Text}\" at {Center}";
    }

    public class ZoneDrawingOptions
    {
        public bool ShowZones = true;
        public bool ShowCorridors = true;
        public bool ShowShortestRoutes = true;
        public HashSet<DifficultyLevel> HiddenLevels = new HashSet<DifficultyLevel>();

        /// <summary>Areas from the map that shall not be entered (ISOM 520), as extra obstacles for routes.</summary>
        public List<PointF[]> MapObstacles = new List<PointF[]>();
    }

    public static class ZoneDrawing
    {
        // Zones
        const float ZoneEdgeWidth = 0.3F;
        const float ZoneHatchWidth = 0.12F;
        const float ZoneHatchSpacing = 1.5F;
        const float ParkingLineWidth = 0.8F;

        // Corridors
        const float CorridorEdgeWidth = 0.45F;
        const float CorridorEdgeDash = 2.0F;
        const float CorridorEdgeGap = 0.8F;
        const float CorridorHatchWidth = 0.25F;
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

            if (options.ShowZones) {
                foreach (Zone zone in data.Zones)
                    AddZone(lines, zone);
            }

            if (options.ShowCorridors) {
                List<Corridor> visible = data.Corridors.Where(c => !c.Hidden && !options.HiddenLevels.Contains(c.Level) && c.Points.Length >= 3).ToList();
                foreach (Corridor corridor in visible)
                    AddCorridor(lines, corridor);

                if (options.ShowShortestRoutes) {
                    foreach (Corridor corridor in visible)
                        AddRoutes(lines, data, corridor, options.MapObstacles);
                }

                AddTerminals(lines, data, visible);
            }

            return lines;
        }

        const float LabelDigitHeight = 2.0F;

        /// <summary>
        /// Texts to show on the map, so they can be read without clicking: the estimated number of
        /// cars at each parking zone, and the length of each corridor's shortest route with the
        /// target length of the classes in its color. No labels without a map scale.
        /// </summary>
        public static List<ZoneDrawingLabel> CreateLabels(ZoneData data, double mapScale, ParkingSettings parking, ZoneDrawingOptions options = null)
        {
            options = options ?? new ZoneDrawingOptions();
            List<ZoneDrawingLabel> labels = new List<ZoneDrawingLabel>();
            if (mapScale <= 0)
                return labels;

            if (options.ShowZones) {
                foreach (Zone zone in data.Zones) {
                    if (zone.Kind != ZoneKind.Parking || zone.Points.Length < (zone.IsLine ? 2 : 3))
                        continue;
                    int cars = ParkingEstimate.EstimateCars(zone, mapScale, parking);
                    labels.Add(new ZoneDrawingLabel {
                        Text = "\u2248 " + cars.ToString(System.Globalization.CultureInfo.InvariantCulture) + (cars == 1 ? " bil" : " bilar"),
                        Center = zone.IsLine ? ZoneGeometry.PointAlongPolyline(zone.Points, 0.5) : ZoneGeometry.LabelPoint(zone.Points),
                        DigitHeight = LabelDigitHeight,
                        Color = ZoneColor(ZoneKind.Parking)
                    });
                }
            }

            if (options.ShowCorridors && options.ShowShortestRoutes) {
                foreach (Corridor corridor in data.Corridors.Where(c => !c.Hidden && !options.HiddenLevels.Contains(c.Level) && c.Points.Length >= 3)) {
                    TerminalPairRoute shortest = CorridorAnalysis.Shortest(CorridorAnalysis.RoutesForAllPairs(data, corridor, options.MapObstacles));
                    if (shortest == null || shortest.Route.Points.Length < 2)
                        continue;
                    labels.Add(new ZoneDrawingLabel {
                        Text = RouteLabel(data, corridor, ZoneGeometry.MapMmToMeters(shortest.Route.LengthMm, mapScale) / 1000.0),
                        Center = ZoneGeometry.PointAlongPolyline(shortest.Route.Points, 0.5),
                        DigitHeight = LabelDigitHeight,
                        Color = DifficultyLevelInfo.EdgeColor(corridor.Level)
                    });
                }
            }
            return labels;
        }

        /// <summary>"2,4 km" or "2,4 km (rikt 3,2–3,6 km)" for the shortest route of a corridor.</summary>
        public static string RouteLabel(ZoneData data, Corridor corridor, double routeKm)
        {
            string text = CourseLengths.FormatKm(routeKm);
            (double min, double max)? target = CourseLengths.TargetRangeOfLevel(data, corridor.Level);
            if (target.HasValue)
                text += " (rikt " + CourseLengths.FormatRange(target.Value) + ")";
            return text;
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

            foreach (PointF[] hatch in ZoneGeometry.HatchLines(zone.Points, 135, ZoneHatchSpacing, 0))
                lines.Add(new ZoneDrawingLine { Points = hatch, Color = color, Width = ZoneHatchWidth });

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

            foreach (PointF[] hatch in ZoneGeometry.HatchLines(corridor.Points, CorridorHatchAngle, period, offset))
                lines.Add(new ZoneDrawingLine { Points = hatch, Color = color, Width = CorridorHatchWidth });

            lines.Add(new ZoneDrawingLine {
                Points = Closed(corridor.Points), Color = color, Width = CorridorEdgeWidth,
                Dashed = true, DashLength = CorridorEdgeDash, GapLength = CorridorEdgeGap
            });
        }

        static void AddRoutes(List<ZoneDrawingLine> lines, ZoneData data, Corridor corridor, List<PointF[]> mapObstacles)
        {
            uint color = DifficultyLevelInfo.EdgeColor(corridor.Level);
            IEnumerable<IReadOnlyList<PointF>> obstacles = mapObstacles.Select(o => (IReadOnlyList<PointF>)o);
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
