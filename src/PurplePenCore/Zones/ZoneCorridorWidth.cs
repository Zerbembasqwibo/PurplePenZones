// Zones and corridors for PurplePen (PurplePenZones fork).
// Narrow passages in corridors: places where the runners' way goes through a part of the
// corridor narrower than a set width, which can become a bottleneck or force a route choice.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PurplePen.Zones
{
    /// <summary>A cross-section of a corridor from edge to edge.</summary>
    public class NarrowPassage
    {
        public PointF A, B;           // where the cross-section meets the two edges
        public double WidthMm;
        public PointF Middle => new PointF((A.X + B.X) / 2, (A.Y + B.Y) / 2);
    }

    public static class CorridorWidth
    {
        /// <summary>Narrower than this in the terrain is reported: 50 m.</summary>
        public const double NarrowMeters = 50;

        /// <summary>
        /// Cross-sections of the corridor narrower than maxWidthMm that the routes pass through,
        /// narrowest first, at most one per place. With no routes, every narrow cross-section counts.
        /// </summary>
        public static List<NarrowPassage> NarrowPassages(IReadOnlyList<PointF> polygon, IEnumerable<IReadOnlyList<PointF>> routes, double maxWidthMm)
        {
            List<NarrowPassage> found = CrossSections(polygon, routes).Where(p => p.WidthMm < maxWidthMm).OrderBy(p => p.WidthMm).ToList();

            // Neighbouring edges give several cross-sections of the same narrow place: keep the narrowest.
            List<NarrowPassage> result = new List<NarrowPassage>();
            foreach (NarrowPassage p in found) {
                if (!result.Any(r => ZoneGeometry.Distance(r.Middle, p.Middle) < Math.Max(maxWidthMm, 2 * r.WidthMm)))
                    result.Add(p);
            }
            return result;
        }

        /// <summary>The narrowest cross-section the routes pass through, or null if there is none.</summary>
        public static NarrowPassage Narrowest(IReadOnlyList<PointF> polygon, IEnumerable<IReadOnlyList<PointF>> routes)
        {
            return CrossSections(polygon, routes).OrderBy(p => p.WidthMm).FirstOrDefault();
        }

        // The shortest line between each pair of edges that aren't neighbours, if it runs through the
        // inside of the corridor (so it measures its width, not the gap across a bay) and, when there
        // are routes, a route passes through it.
        static IEnumerable<NarrowPassage> CrossSections(IReadOnlyList<PointF> polygon, IEnumerable<IReadOnlyList<PointF>> routes)
        {
            int n = polygon.Count;
            if (n < 4)
                yield break;
            List<IReadOnlyList<PointF>> routeList = routes?.Where(r => r != null && r.Count >= 2).ToList() ?? new List<IReadOnlyList<PointF>>();

            for (int i = 0; i < n; ++i) {
                for (int j = i + 2; j < n; ++j) {
                    if (i == 0 && j == n - 1)
                        continue;   // neighbours across the closing edge
                    PointF a1 = polygon[i], a2 = polygon[(i + 1) % n], b1 = polygon[j], b2 = polygon[(j + 1) % n];
                    (PointF p, PointF q) = ZoneGeometry.ClosestPoints(a1, a2, b1, b2);
                    double d = ZoneGeometry.Distance(p, q);
                    if (d < 1e-6)
                        continue;
                    PointF mid = new PointF((p.X + q.X) / 2, (p.Y + q.Y) / 2);
                    if (ZoneGeometry.Locate(mid, polygon) != PointLocation.Inside)
                        continue;
                    if (ZoneGeometry.SegmentLeavesPolygon(p, q, polygon))
                        continue;
                    if (routeList.Count > 0 && !routeList.Any(r => Crosses(p, q, r)))
                        continue;
                    yield return new NarrowPassage { A = p, B = q, WidthMm = d };
                }
            }
        }

        static bool Crosses(PointF p, PointF q, IReadOnlyList<PointF> route)
        {
            for (int k = 0; k + 1 < route.Count; ++k) {
                if (ZoneGeometry.SegmentsIntersect(p, q, route[k], route[k + 1]))
                    return true;
            }
            return false;
        }
    }
}
