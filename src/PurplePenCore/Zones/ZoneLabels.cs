// Zones and corridors for PurplePen (PurplePenZones fork).
// Texts on the map for zones and corridors, placed so they can be read.
//
// Each corridor gets its name in bold and, below it, the length of its shortest route and the
// target length of its classes. Each zone gets its name (or kind), and parkings their estimated
// number of cars. A text is placed inside its area where it covers as few lines (edges, routes,
// starts and finishes) and other texts as possible, as close to the middle as that allows. All
// texts get a white outline and a color dark enough to read on the map.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace PurplePen.Zones
{
    public static class ZoneLabels
    {
        public const float NameDigitHeight = 1.5F;
        public const float TitleDigitHeight = 1.8F;   // corridor names and numbers of cars
        public const float FacilityDigitHeight = 1.9F;
        public const float HaloWidth = 0.15F;   // thin: enough to part letters from lines, covering little
        const int MaxNameLength = 32;

        // Rough text metrics for Roboto: digit height is 0.71 em, average letter width ~0.53 em.
        const float EmPerDigitHeight = 1 / 0.71F;
        const float LetterWidthEm = 0.53F, BoldLetterWidthEm = 0.57F, LineHeightEm = 1.15F;

        class Line
        {
            public string Text;
            public float DigitHeight;
            public bool Bold;
            public float Width => Text.Length * DigitHeight * EmPerDigitHeight * (Bold ? BoldLetterWidthEm : LetterWidthEm);
            public float Height => DigitHeight * EmPerDigitHeight * LineHeightEm;
        }

        public static List<ZoneDrawingLabel> Create(ZoneData data, double mapScale, ParkingSettings parking, ZoneDrawingOptions options)
        {
            List<ZoneDrawingLabel> labels = new List<ZoneDrawingLabel>();
            if (mapScale <= 0)
                return labels;

            List<Corridor> corridors = options.ShowCorridors
                ? data.Corridors.Where(c => !c.Hidden && !options.HiddenLevels.Contains(c.Level) && c.Points.Length >= 3).ToList()
                : new List<Corridor>();
            List<Zone> zones = options.ShowZones
                ? data.Zones.Where(z => z.Points.Length >= (z.IsLine ? 2 : 3)).ToList()
                : new List<Zone>();

            // Shortest route of each corridor, once.
            Dictionary<int, TerminalPairRoute> shortest = new Dictionary<int, TerminalPairRoute>();
            foreach (Corridor corridor in corridors)
                shortest[corridor.Id] = CorridorAnalysis.Shortest(CorridorAnalysis.RoutesForAllPairs(data, corridor, options.MapObstacles?.Select(o => (IReadOnlyList<PointF>)o)));

            List<Facility> facilities = options.ShowFacilities ? data.Facilities.ToList() : new List<Facility>();
            Placer placer = new Placer(LinesToAvoid(data, corridors, zones, options));
            foreach (Facility f in facilities)
                placer.Reserve(new RectangleF(f.Location.X - ZoneDrawing.FacilityRadius, f.Location.Y - ZoneDrawing.FacilityRadius,
                                              2 * ZoneDrawing.FacilityRadius, 2 * ZoneDrawing.FacilityRadius));
            float halo = options.TextOutline ? HaloWidth : 0;

            foreach (Corridor corridor in corridors) {
                List<Line> lines = new List<Line>();
                double? routeKm = null;
                if (options.ShowShortestRoutes && shortest[corridor.Id] is TerminalPairRoute route && route.Route.Points.Length >= 2)
                    routeKm = ZoneGeometry.MapMmToMeters(route.Route.LengthMm, mapScale) / 1000.0;
                if (options.ShowNames)
                    lines.Add(new Line { Text = Shorten(CorridorName(corridor)), DigitHeight = TitleDigitHeight, Bold = true });
                string lengths = options.ShowNames || options.ShowShortestRoutes
                    ? ZoneDrawing.RouteLabel(data, corridor, routeKm) : "";
                if (!options.ShowNames && !routeKm.HasValue)
                    lengths = "";   // without names, only corridors with a route get a text, as before
                if (lengths.Length > 0)
                    lines.Add(new Line { Text = lengths, DigitHeight = NameDigitHeight });
                if (lines.Count == 0)
                    continue;

                // Not inside another corridor or a zone, where it could be read as theirs.
                List<PointF[]> others = corridors.Where(c => c != corridor).Select(c => c.Points)
                    .Concat(zones.Where(z => !z.IsLine).Select(z => z.Points)).ToList();
                RectangleF box = placer.PlaceInside(Size(lines), corridor.Points, ZoneGeometry.LabelPoint(corridor.Points), others);
                AddLines(labels, lines, box, ZoneDrawing.ReadableTextColor(DifficultyLevelInfo.EdgeColor(corridor.Level)), halo);
            }

            foreach (Zone zone in zones) {
                List<Line> lines = new List<Line>();
                if (options.ShowNames)
                    lines.Add(new Line { Text = Shorten(ZoneName(zone)), DigitHeight = NameDigitHeight });
                if (zone.Kind == ZoneKind.Parking) {
                    int cars = ParkingEstimate.EstimateCars(zone, mapScale, parking);
                    lines.Add(new Line {
                        Text = "\u2248 " + cars.ToString(CultureInfo.InvariantCulture) + (cars == 1 ? " bil" : " bilar"),
                        DigitHeight = TitleDigitHeight, Bold = true
                    });
                }
                if (lines.Count == 0)
                    continue;

                SizeF size = Size(lines);
                List<PointF[]> others = zones.Where(z => z != zone && !z.IsLine).Select(z => z.Points).ToList();
                RectangleF box = zone.IsLine
                    ? placer.PlaceBesideLine(size, zone.Points, others)
                    : placer.PlaceInside(size, zone.Points, ZoneGeometry.LabelPoint(zone.Points), others);
                AddLines(labels, lines, box, ZoneDrawing.ReadableTextColor(ZoneDrawing.ZoneColor(zone.Kind)), halo);
            }

            // Start places: "Start 3 Chalmers · 1 240 m" beside the walk from the arena (red if too long).
            if (options.ShowStartWalks) {
                foreach (StartWalk walk in StartPlaces.Walks(data, mapScale)) {
                    string text = StartPlaces.Title(walk.Start) + (walk.Route != null ? " \u00b7 " + ShortMeters(walk.Meters) : "");
                    List<Line> lines = new List<Line> { new Line { Text = Shorten(text), DigitHeight = NameDigitHeight, Bold = walk.TooLong || walk.WeekTooLong } };
                    SizeF size = Size(lines);
                    RectangleF box = walk.Route != null
                        ? placer.PlaceBesideLine(size, walk.Route, new List<PointF[]>())
                        : placer.PlaceBesidePoint(size, walk.Start.Location, 3.5F);
                    uint color = walk.TooLong || walk.WeekTooLong ? ZoneDrawing.WarningColor : ZoneDrawing.StartWalkColor;
                    AddLines(labels, lines, box, color, halo);
                }
            }

            // Function places: the letter in the ring, and the name beside it.
            foreach (Facility f in facilities) {
                uint color = ZoneDrawing.FacilityColor(f.Kind);
                labels.Add(new ZoneDrawingLabel {
                    Text = ZoneDrawing.FacilityLetter(f.Kind), Center = f.Location, DigitHeight = FacilityDigitHeight,
                    Color = color, Bold = true, HaloWidth = 0
                });
                if (options.ShowNames && !string.IsNullOrWhiteSpace(f.Name)) {
                    List<Line> lines = new List<Line> { new Line { Text = Shorten(f.Name.Trim()), DigitHeight = NameDigitHeight } };
                    SizeF size = Size(lines);
                    RectangleF box = placer.PlaceBesidePoint(size, f.Location, ZoneDrawing.FacilityRadius + 0.6F);
                    AddLines(labels, lines, box, color, halo);
                }
            }

            return labels;
        }

        public static string CorridorName(Corridor corridor)
            => string.IsNullOrWhiteSpace(corridor.Name) ? "Stråk " + ZoneInfo.LevelName(corridor.Level).ToLower(CultureInfo.GetCultureInfo("sv-SE")) : corridor.Name.Trim();

        public static string ZoneName(Zone zone)
        {
            if (!string.IsNullOrWhiteSpace(zone.Name))
                return zone.Name.Trim();
            return zone.IsLine ? ZoneInfo.ParkingLayoutName(zone.ParkingLayout) : ZoneInfo.KindName(zone.Kind);
        }

        static string ShortMeters(double meters)
            => (Math.Round(meters / 10) * 10).ToString("N0", CultureInfo.GetCultureInfo("sv-SE")) + " m";

        static string Shorten(string text) => text.Length <= MaxNameLength ? text : text.Substring(0, MaxNameLength - 1).TrimEnd() + "\u2026";

        static SizeF Size(List<Line> lines) => new SizeF(lines.Max(l => l.Width), lines.Sum(l => l.Height));

        // Lines of text in a box; map y grows upwards, so the first line is at the top.
        static void AddLines(List<ZoneDrawingLabel> labels, List<Line> lines, RectangleF box, uint color, float halo)
        {
            float top = box.Bottom;   // RectangleF "Bottom" is the larger y, which is the top on the map
            float cx = box.X + box.Width / 2;
            foreach (Line line in lines) {
                labels.Add(new ZoneDrawingLabel {
                    Text = line.Text,
                    Center = new PointF(cx, top - line.Height / 2),
                    DigitHeight = line.DigitHeight,
                    Color = color,
                    Bold = line.Bold,
                    HaloWidth = halo
                });
                top -= line.Height;
            }
        }

        // Edges, routes and starts/finishes that texts should not cover.
        static List<(PointF a, PointF b)> LinesToAvoid(ZoneData data, List<Corridor> corridors, List<Zone> zones, ZoneDrawingOptions options)
        {
            List<(PointF, PointF)> segments = new List<(PointF, PointF)>();
            void AddPolyline(IReadOnlyList<PointF> points, bool closed)
            {
                for (int i = 0; i + 1 < points.Count; ++i)
                    segments.Add((points[i], points[i + 1]));
                if (closed && points.Count >= 3)
                    segments.Add((points[points.Count - 1], points[0]));
            }

            foreach (Corridor corridor in corridors) {
                AddPolyline(corridor.Points, true);
                if (options.ShowShortestRoutes) {
                    foreach (TerminalPairRoute route in CorridorAnalysis.RoutesForAllPairs(data, corridor, options.MapObstacles?.Select(o => (IReadOnlyList<PointF>)o)))
                        if (route.Route.Found)
                            AddPolyline(route.Route.Points, false);
                }
                foreach (int id in corridor.StartIds.Concat(corridor.FinishIds)) {
                    CorridorTerminal t = data.FindTerminal(id);
                    if (t != null) {
                        PointF p = t.Location;
                        const float r = 3F;
                        AddPolyline(new[] { new PointF(p.X - r, p.Y - r), new PointF(p.X + r, p.Y - r), new PointF(p.X + r, p.Y + r), new PointF(p.X - r, p.Y + r) }, true);
                        segments.Add((new PointF(p.X - r, p.Y - r), new PointF(p.X + r, p.Y + r)));   // so a box inside it is covered too
                    }
                }
            }
            foreach (Zone zone in zones)
                AddPolyline(zone.Points, !zone.IsLine);
            return segments;
        }

        class Placer
        {
            readonly List<(PointF a, PointF b, RectangleF bounds)> segments;
            readonly List<RectangleF> placed = new List<RectangleF>();
            const float Margin = 0.4F;
            const int MaxCandidates = 900;

            public Placer(List<(PointF a, PointF b)> lines)
            {
                segments = lines.Select(s => (s.a, s.b, ZoneGeometry.Bounds(new[] { s.a, s.b }))).ToList();
            }

            /// <summary>Best place for a box inside a polygon; the box's center is as near preferred as possible.</summary>
            public RectangleF PlaceInside(SizeF size, IReadOnlyList<PointF> polygon, PointF preferred, List<PointF[]> others)
            {
                RectangleF bounds = ZoneGeometry.Bounds(polygon);
                List<PointF> candidates = new List<PointF> { preferred };
                float spanX = Math.Max(0, bounds.Width - size.Width), spanY = Math.Max(0, bounds.Height - size.Height);
                float step = (float)Math.Max(0.5, Math.Sqrt(Math.Max(spanX, 1) * Math.Max(spanY, 1) / MaxCandidates));
                for (float y = bounds.Top + size.Height / 2; y <= bounds.Bottom - size.Height / 2 + 1e-3; y += step)
                    for (float x = bounds.Left + size.Width / 2; x <= bounds.Right - size.Width / 2 + 1e-3; x += step)
                        candidates.Add(new PointF(x, y));

                return Best(candidates, size, preferred, polygon, others);
            }

            /// <summary>Keeps later texts off an area, e.g. a function place's ring.</summary>
            public void Reserve(RectangleF rect) => placed.Add(rect);

            /// <summary>Best place for a box beside a point: right, left, above or below it.</summary>
            public RectangleF PlaceBesidePoint(SizeF size, PointF p, float gap)
            {
                List<PointF> candidates = new List<PointF> {
                    new PointF(p.X + gap + size.Width / 2, p.Y),
                    new PointF(p.X - gap - size.Width / 2, p.Y),
                    new PointF(p.X, p.Y + gap + size.Height / 2),
                    new PointF(p.X, p.Y - gap - size.Height / 2),
                };
                return Best(candidates, size, candidates[0], null, new List<PointF[]>());
            }

            /// <summary>Best place for a box beside a line (parking along a road), on either side.</summary>
            public RectangleF PlaceBesideLine(SizeF size, IReadOnlyList<PointF> line, List<PointF[]> others)
            {
                List<PointF> candidates = new List<PointF>();
                float offset = size.Height / 2 + 1.2F;
                foreach (double f in new[] { 0.5, 0.4, 0.6, 0.3, 0.7, 0.2, 0.8 }) {
                    PointF p = ZoneGeometry.PointAlongPolyline(line, f);
                    PointF p1 = ZoneGeometry.PointAlongPolyline(line, Math.Max(0, f - 0.02)), p2 = ZoneGeometry.PointAlongPolyline(line, Math.Min(1, f + 0.02));
                    double dx = p2.X - p1.X, dy = p2.Y - p1.Y, len = Math.Sqrt(dx * dx + dy * dy);
                    if (len == 0) { dx = 1; dy = 0; len = 1; }
                    float nx = (float)(-dy / len), ny = (float)(dx / len);
                    // Above or below a road running across, else to either side.
                    float extra = Math.Abs(nx) > 0.5F ? size.Width / 2 * Math.Abs(nx) : 0;
                    candidates.Add(new PointF(p.X + nx * (offset + extra), p.Y + ny * (offset + extra)));
                    candidates.Add(new PointF(p.X - nx * (offset + extra), p.Y - ny * (offset + extra)));
                }
                return Best(candidates, size, candidates[0], null, others);
            }

            RectangleF Best(List<PointF> candidates, SizeF size, PointF preferred, IReadOnlyList<PointF> polygon, List<PointF[]> others)
            {
                // Other areas whose inside the text should stay out of, unless it lies inside them anyway.
                // (A corridor inside a bigger one can't keep its text out of the bigger one.)
                List<PointF[]> avoid = others.Where(o => polygon == null || !Contains(polygon, o)).ToList();
                RectangleF best = RectangleF.Empty;
                double bestCost = double.MaxValue, bestDistance = double.MaxValue;
                foreach (PointF c in candidates) {
                    RectangleF rect = new RectangleF(c.X - size.Width / 2, c.Y - size.Height / 2, size.Width, size.Height);
                    double cost = 0;
                    if (polygon != null && !Inside(rect, polygon))
                        cost += 1000;
                    if (cost >= bestCost)
                        continue;
                    RectangleF wide = RectangleF.Inflate(rect, Margin, Margin);
                    foreach (RectangleF other in placed)
                        if (other.IntersectsWith(wide))
                            cost += 50;
                    if (cost > bestCost)
                        continue;
                    foreach ((PointF a, PointF b, RectangleF bounds) in segments) {
                        if (bounds.Right < wide.Left || bounds.Left > wide.Right || bounds.Bottom < wide.Top || bounds.Top > wide.Bottom)
                            continue;
                        if (ZoneGeometry.SegmentTouchesRect(a, b, wide)) {
                            cost += 10;
                            if (cost > bestCost)
                                break;
                        }
                    }
                    foreach (PointF[] other in avoid)
                        if (ZoneGeometry.Locate(c, other) != PointLocation.Outside)
                            cost += 5;
                    double distance = ZoneGeometry.Distance(c, preferred);
                    if (cost < bestCost || (cost == bestCost && distance < bestDistance)) {
                        best = rect;
                        bestCost = cost;
                        bestDistance = distance;
                    }
                }
                placed.Add(best);
                return best;
            }

            // True if the polygon "inner" lies inside "outer" (all its corners), e.g. a corridor inside a bigger one.
            static bool Contains(IReadOnlyList<PointF> inner, IReadOnlyList<PointF> outer)
                => inner.All(p => ZoneGeometry.Locate(p, outer) != PointLocation.Outside);

            // The whole box lies inside the polygon: its corners are inside and no edge crosses it.
            static bool Inside(RectangleF rect, IReadOnlyList<PointF> polygon)
            {
                PointF[] corners = {
                    new PointF(rect.Left, rect.Top), new PointF(rect.Right, rect.Top),
                    new PointF(rect.Right, rect.Bottom), new PointF(rect.Left, rect.Bottom)
                };
                if (corners.Any(p => ZoneGeometry.Locate(p, polygon) != PointLocation.Inside))
                    return false;
                int n = polygon.Count;
                for (int i = 0; i < n; ++i) {
                    if (ZoneGeometry.SegmentTouchesRect(polygon[i], polygon[(i + 1) % n], rect))
                        return false;
                }
                return true;
            }
        }
    }
}
