// Zones and corridors for PurplePen (PurplePenZones fork).
// Basic plane geometry used by zones and corridors. Self-contained (no external library),
// so the fork adds no new package dependencies.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PurplePen.Zones
{
    public enum PointLocation { Outside, OnBoundary, Inside }

    public static class ZoneGeometry
    {
        /// <summary>Tolerance in map millimeters for "on the line" tests.</summary>
        public const double Epsilon = 1e-6;

        public static double Cross(PointF o, PointF a, PointF b)
        {
            return ((double)a.X - o.X) * ((double)b.Y - o.Y) - ((double)a.Y - o.Y) * ((double)b.X - o.X);
        }

        public static double Distance(PointF a, PointF b)
        {
            double dx = (double)a.X - b.X, dy = (double)a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Distance from point p to segment ab.</summary>
        public static double DistanceToSegment(PointF p, PointF a, PointF b)
        {
            double dx = (double)b.X - a.X, dy = (double)b.Y - a.Y;
            double len2 = dx * dx + dy * dy;
            if (len2 == 0)
                return Distance(p, a);
            double t = (((double)p.X - a.X) * dx + ((double)p.Y - a.Y) * dy) / len2;
            t = Math.Max(0, Math.Min(1, t));
            double x = a.X + t * dx - p.X, y = a.Y + t * dy - p.Y;
            return Math.Sqrt(x * x + y * y);
        }

        public static bool IsOnSegment(PointF p, PointF a, PointF b)
        {
            return DistanceToSegment(p, a, b) <= Epsilon;
        }

        /// <summary>
        /// True if segments ab and cd cross at a single point that is strictly inside both.
        /// Touching at an end point, or running along each other, does not count.
        /// </summary>
        public static bool SegmentsProperlyIntersect(PointF a, PointF b, PointF c, PointF d)
        {
            double d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
            double scale1 = Distance(c, d), scale2 = Distance(a, b);
            if (scale1 == 0 || scale2 == 0)
                return false;
            // Normalize to distances from the lines, so the tolerance is in millimeters.
            d1 /= scale1; d2 /= scale1; d3 /= scale2; d4 /= scale2;
            return ((d1 > Epsilon && d2 < -Epsilon) || (d1 < -Epsilon && d2 > Epsilon)) &&
                   ((d3 > Epsilon && d4 < -Epsilon) || (d3 < -Epsilon && d4 > Epsilon));
        }

        /// <summary>Where a point lies relative to a polygon (closing point not repeated).</summary>
        public static PointLocation Locate(PointF p, IReadOnlyList<PointF> polygon)
        {
            int n = polygon.Count;
            if (n < 3)
                return PointLocation.Outside;

            bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++) {
                PointF a = polygon[i], b = polygon[j];
                if (IsOnSegment(p, a, b))
                    return PointLocation.OnBoundary;
                if ((a.Y > p.Y) != (b.Y > p.Y)) {
                    double x = a.X + ((double)p.Y - a.Y) * ((double)b.X - a.X) / ((double)b.Y - a.Y);
                    if (p.X < x)
                        inside = !inside;
                }
            }
            return inside ? PointLocation.Inside : PointLocation.Outside;
        }

        /// <summary>Area of a polygon in square map millimeters (always positive).</summary>
        public static double Area(IReadOnlyList<PointF> polygon)
        {
            double sum = 0;
            int n = polygon.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
                sum += ((double)polygon[j].X * polygon[i].Y) - ((double)polygon[i].X * polygon[j].Y);
            return Math.Abs(sum) / 2;
        }

        /// <summary>Length of an open polyline in map millimeters.</summary>
        public static double PolylineLength(IReadOnlyList<PointF> points)
        {
            double sum = 0;
            for (int i = 1; i < points.Count; ++i)
                sum += Distance(points[i - 1], points[i]);
            return sum;
        }

        /// <summary>Perimeter of a closed polygon in map millimeters.</summary>
        public static double Perimeter(IReadOnlyList<PointF> polygon)
        {
            if (polygon.Count < 2)
                return 0;
            return PolylineLength(polygon) + Distance(polygon[polygon.Count - 1], polygon[0]);
        }

        /// <summary>
        /// Parallel hatch lines inside a polygon. The lines run at angleDegrees (0 = along the x axis,
        /// counterclockwise), spacing apart, and are shifted sideways by offset, so that several
        /// hatch patterns with the same angle and spacing but different offsets lie side by side.
        /// </summary>
        public static List<PointF[]> HatchLines(IReadOnlyList<PointF> polygon, double angleDegrees, double spacing, double offset)
        {
            List<PointF[]> result = new List<PointF[]>();
            int n = polygon.Count;
            if (n < 3 || spacing <= 0)
                return result;

            // Rotate the polygon so that the hatch lines become horizontal lines y = c.
            double angle = angleDegrees * Math.PI / 180;
            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            double[] xs = new double[n], ys = new double[n];
            double minY = double.MaxValue, maxY = double.MinValue;
            for (int i = 0; i < n; ++i) {
                xs[i] = polygon[i].X * cos + polygon[i].Y * sin;
                ys[i] = -polygon[i].X * sin + polygon[i].Y * cos;
                minY = Math.Min(minY, ys[i]);
                maxY = Math.Max(maxY, ys[i]);
            }

            double first = Math.Ceiling((minY - offset) / spacing) * spacing + offset;
            for (double c = first; c <= maxY; c += spacing) {
                // Crossings of y = c with the edges, using half-open intervals so vertices count once.
                List<double> crossings = new List<double>();
                for (int i = 0, j = n - 1; i < n; j = i++) {
                    if ((ys[i] > c) != (ys[j] > c)) {
                        double t = (c - ys[j]) / (ys[i] - ys[j]);
                        crossings.Add(xs[j] + t * (xs[i] - xs[j]));
                    }
                }
                crossings.Sort();
                for (int k = 0; k + 1 < crossings.Count; k += 2) {
                    if (crossings[k + 1] - crossings[k] <= Epsilon)
                        continue;
                    result.Add(new[] { Unrotate(crossings[k], c, cos, sin), Unrotate(crossings[k + 1], c, cos, sin) });
                }
            }
            return result;
        }

        static PointF Unrotate(double x, double y, double cos, double sin)
        {
            return new PointF((float)(x * cos - y * sin), (float)(x * sin + y * cos));
        }

        /// <summary>
        /// True if the straight line from a to b passes through the inside of a polygon.
        /// Touching its edge or running along it doesn't count.
        /// </summary>
        public static bool SegmentEntersPolygon(PointF a, PointF b, IReadOnlyList<PointF> polygon)
        {
            int n = polygon.Count;
            if (n < 3)
                return false;
            for (int i = 0; i < n; ++i) {
                if (SegmentsProperlyIntersect(a, b, polygon[i], polygon[(i + 1) % n]))
                    return true;
            }
            // No crossing: the line is either all inside, all outside, or touches corners.
            // Split it at corners it touches and test the middle of each piece.
            List<double> cuts = new List<double> { 0, 1 };
            double dx = (double)b.X - a.X, dy = (double)b.Y - a.Y, len2 = dx * dx + dy * dy;
            if (len2 == 0)
                return Locate(a, polygon) == PointLocation.Inside;
            foreach (PointF v in polygon) {
                if (IsOnSegment(v, a, b)) {
                    double t = (((double)v.X - a.X) * dx + ((double)v.Y - a.Y) * dy) / len2;
                    if (t > 0 && t < 1)
                        cuts.Add(t);
                }
            }
            cuts.Sort();
            for (int i = 1; i < cuts.Count; ++i) {
                double t = (cuts[i - 1] + cuts[i]) / 2;
                if (Locate(new PointF((float)(a.X + t * dx), (float)(a.Y + t * dy)), polygon) == PointLocation.Inside)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// True if some part of the straight line from a to b lies outside a polygon. Running along
        /// the edge or touching a corner counts as inside, so a leg that follows the corridor's
        /// edge is not reported.
        /// </summary>
        public static bool SegmentLeavesPolygon(PointF a, PointF b, IReadOnlyList<PointF> polygon)
        {
            int n = polygon.Count;
            if (n < 3)
                return true;
            double dx = (double)b.X - a.X, dy = (double)b.Y - a.Y, len2 = dx * dx + dy * dy;
            if (len2 == 0)
                return Locate(a, polygon) == PointLocation.Outside;

            // Cut the line wherever it meets an edge, then test the middle of each piece.
            List<double> cuts = new List<double> { 0, 1 };
            for (int i = 0; i < n; ++i) {
                PointF c = polygon[i], d = polygon[(i + 1) % n];
                double ex = (double)d.X - c.X, ey = (double)d.Y - c.Y;
                double denom = dx * ey - dy * ex;
                if (Math.Abs(denom) > 1e-12) {
                    double t = (((double)c.X - a.X) * ey - ((double)c.Y - a.Y) * ex) / denom;
                    double u = (((double)c.X - a.X) * dy - ((double)c.Y - a.Y) * dx) / denom;
                    if (t > 0 && t < 1 && u >= -1e-9 && u <= 1 + 1e-9)
                        cuts.Add(t);
                }
                foreach (PointF v in new[] { c, d }) {
                    double t = (((double)v.X - a.X) * dx + ((double)v.Y - a.Y) * dy) / len2;
                    if (t > 0 && t < 1 && IsOnSegment(v, a, b))
                        cuts.Add(t);
                }
            }
            cuts.Sort();
            for (int i = 0; i < cuts.Count; ++i) {
                double t = i == 0 ? 0 : (cuts[i - 1] + cuts[i]) / 2;
                if (i > 0 && cuts[i] - cuts[i - 1] < 1e-9)
                    continue;
                PointF p = new PointF((float)(a.X + t * dx), (float)(a.Y + t * dy));
                if (Locate(p, polygon) == PointLocation.Outside)
                    return true;
            }
            return Locate(b, polygon) == PointLocation.Outside;
        }

        /// <summary>The nearest pair of points on two segments, one on each.</summary>
        public static (PointF, PointF) ClosestPoints(PointF a1, PointF a2, PointF b1, PointF b2)
        {
            if (SegmentsIntersect(a1, a2, b1, b2)) {
                // Meeting segments: the meeting point, found as the nearest end or crossing.
                foreach (PointF p in new[] { a1, a2 }) if (IsOnSegment(p, b1, b2)) return (p, p);
                foreach (PointF p in new[] { b1, b2 }) if (IsOnSegment(p, a1, a2)) return (p, p);
                double dx = (double)a2.X - a1.X, dy = (double)a2.Y - a1.Y, ex = (double)b2.X - b1.X, ey = (double)b2.Y - b1.Y;
                double t = (((double)b1.X - a1.X) * ey - ((double)b1.Y - a1.Y) * ex) / (dx * ey - dy * ex);
                PointF x = new PointF((float)(a1.X + t * dx), (float)(a1.Y + t * dy));
                return (x, x);
            }
            // Otherwise the nearest pair always includes an end of one of the segments.
            (PointF, PointF) best = (a1, NearestOnSegment(a1, b1, b2));
            double bestDistance = Distance(best.Item1, best.Item2);
            void Try(PointF p, PointF q)
            {
                double d = Distance(p, q);
                if (d < bestDistance) { bestDistance = d; best = (p, q); }
            }
            Try(a2, NearestOnSegment(a2, b1, b2));
            Try(NearestOnSegment(b1, a1, a2), b1);
            Try(NearestOnSegment(b2, a1, a2), b2);
            return best;
        }

        /// <summary>The point of a segment nearest to p.</summary>
        public static PointF NearestOnSegment(PointF p, PointF a, PointF b)
        {
            double dx = (double)b.X - a.X, dy = (double)b.Y - a.Y, len2 = dx * dx + dy * dy;
            if (len2 == 0)
                return a;
            double t = Math.Max(0, Math.Min(1, (((double)p.X - a.X) * dx + ((double)p.Y - a.Y) * dy) / len2));
            return new PointF((float)(a.X + t * dx), (float)(a.Y + t * dy));
        }

        /// <summary>Bounding rectangle of some points.</summary>
        public static RectangleF Bounds(IReadOnlyList<PointF> points)
        {
            if (points.Count == 0)
                return RectangleF.Empty;
            float minX = points[0].X, maxX = minX, minY = points[0].Y, maxY = minY;
            foreach (PointF p in points) {
                minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
            }
            return RectangleF.FromLTRB(minX, minY, maxX, maxY);
        }

        /// <summary>
        /// Fewer points along the same outline (Douglas–Peucker): no point of the original is
        /// farther than tolerance from the result. Map outlines with many small curves become
        /// much cheaper to route around.
        /// </summary>
        public static PointF[] Simplify(IReadOnlyList<PointF> points, double tolerance)
        {
            int n = points.Count;
            if (n <= 3 || tolerance <= 0)
                return points.ToArray();
            bool[] keep = new bool[n];
            keep[0] = keep[n - 1] = true;
            Stack<(int, int)> stack = new Stack<(int, int)>();
            stack.Push((0, n - 1));
            while (stack.Count > 0) {
                (int first, int last) = stack.Pop();
                double maxDistance = 0;
                int index = -1;
                for (int i = first + 1; i < last; ++i) {
                    double d = DistanceToSegment(points[i], points[first], points[last]);
                    if (d > maxDistance) { maxDistance = d; index = i; }
                }
                if (index >= 0 && maxDistance > tolerance) {
                    keep[index] = true;
                    stack.Push((first, index));
                    stack.Push((index, last));
                }
            }
            List<PointF> result = new List<PointF>();
            for (int i = 0; i < n; ++i) {
                if (keep[i])
                    result.Add(points[i]);
            }
            // A closed outline whose ends meet would otherwise collapse to a line.
            if (result.Count < 3)
                return points.ToArray();
            return result.ToArray();
        }

        /// <summary>True if the segment from a to b touches or crosses the rectangle.</summary>
        public static bool SegmentTouchesRect(PointF a, PointF b, RectangleF rect)
        {
            if (rect.Contains(a) || rect.Contains(b))
                return true;
            PointF tl = new PointF(rect.Left, rect.Top), tr = new PointF(rect.Right, rect.Top);
            PointF br = new PointF(rect.Right, rect.Bottom), bl = new PointF(rect.Left, rect.Bottom);
            return SegmentsIntersect(a, b, tl, tr) || SegmentsIntersect(a, b, tr, br) ||
                   SegmentsIntersect(a, b, br, bl) || SegmentsIntersect(a, b, bl, tl);
        }

        /// <summary>True if two segments share at least one point.</summary>
        public static bool SegmentsIntersect(PointF a, PointF b, PointF c, PointF d)
        {
            double d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
            if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
                return true;
            return IsOnSegment(a, c, d) || IsOnSegment(b, c, d) || IsOnSegment(c, a, b) || IsOnSegment(d, a, b);
        }

        /// <summary>The point a fraction (0 to 1) of the way along a polyline.</summary>
        public static PointF PointAlongPolyline(IReadOnlyList<PointF> points, double fraction)
        {
            if (points.Count == 0)
                return PointF.Empty;
            double target = PolylineLength(points) * Math.Max(0, Math.Min(1, fraction));
            for (int i = 1; i < points.Count; ++i) {
                double d = Distance(points[i - 1], points[i]);
                if (target <= d && d > 0) {
                    double t = target / d;
                    return new PointF((float)(points[i - 1].X + t * (points[i].X - points[i - 1].X)),
                                      (float)(points[i - 1].Y + t * (points[i].Y - points[i - 1].Y)));
                }
                target -= d;
            }
            return points[points.Count - 1];
        }

        /// <summary>
        /// A point inside a polygon to put a label at: its centroid, or, for a shape where the
        /// centroid falls outside (such as a U), the middle of the widest stretch across it.
        /// </summary>
        public static PointF LabelPoint(IReadOnlyList<PointF> polygon)
        {
            int n = polygon.Count;
            double a = 0, cx = 0, cy = 0;
            for (int i = 0, j = n - 1; i < n; j = i++) {
                double f = (double)polygon[j].X * polygon[i].Y - (double)polygon[i].X * polygon[j].Y;
                a += f;
                cx += (polygon[j].X + polygon[i].X) * f;
                cy += (polygon[j].Y + polygon[i].Y) * f;
            }
            PointF centroid = Math.Abs(a) < 1e-12
                ? new PointF(polygon.Average(p => p.X), polygon.Average(p => p.Y))
                : new PointF((float)(cx / (3 * a)), (float)(cy / (3 * a)));
            if (Locate(centroid, polygon) == PointLocation.Inside)
                return centroid;

            // Horizontal line through the centroid's height: take the middle of the longest piece inside.
            float minY = polygon.Min(p => p.Y), maxY = polygon.Max(p => p.Y);
            PointF best = centroid;
            double bestLength = -1;
            for (int k = 1; k < 20; ++k) {
                double y = minY + (maxY - minY) * k / 20.0;
                foreach (PointF[] piece in HatchLines(polygon, 0, maxY - minY + 1, y - Math.Floor(y / (maxY - minY + 1)) * (maxY - minY + 1))) {
                    double len = Distance(piece[0], piece[1]);
                    if (len > bestLength) {
                        bestLength = len;
                        best = new PointF((piece[0].X + piece[1].X) / 2, (piece[0].Y + piece[1].Y) / 2);
                    }
                }
            }
            return best;
        }

        /// <summary>Converts a length in map millimeters to meters in the terrain.</summary>
        public static double MapMmToMeters(double mm, double mapScale) => mm * mapScale / 1000.0;

        /// <summary>Converts an area in square map millimeters to square meters in the terrain.</summary>
        public static double MapMm2ToSquareMeters(double mm2, double mapScale)
        {
            double f = mapScale / 1000.0;
            return mm2 * f * f;
        }
    }
}
