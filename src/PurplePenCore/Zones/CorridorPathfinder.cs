// Zones and corridors for PurplePen (PurplePenZones fork).
// Shortest route through a corridor, around out-of-bounds areas.
//
// The shortest route inside a polygon with holes is a "taut string": straight lines that only
// bend at corners of the corridor or of an obstacle. So it is enough to search a visibility
// graph whose nodes are the start, the finish and all corners, and whose edges are straight
// lines that stay inside the corridor and outside every obstacle (Dijkstra's algorithm).

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PurplePen.Zones
{
    public enum RouteStatus
    {
        Ok,
        StartOutsideCorridor,
        FinishOutsideCorridor,
        StartInObstacle,
        FinishInObstacle,
        NoRoute,
    }

    public class CorridorRoute
    {
        public RouteStatus Status;
        public PointF[] Points = new PointF[0];   // start, bends, finish. Empty unless Status is Ok.
        public double LengthMm;                   // length in map millimeters

        public bool Found => Status == RouteStatus.Ok;
    }

    public class CorridorPathfinder
    {
        readonly PointF[] corridor;
        readonly List<PointF[]> obstacles;
        readonly List<(PointF a, PointF b)> edges = new List<(PointF, PointF)>();
        readonly List<PointF> boundaryVertices = new List<PointF>();
        readonly List<PointF> corners = new List<PointF>();

        /// <param name="corridor">The corridor polygon.</param>
        /// <param name="obstacles">Areas that may not be entered: out-of-bounds zones (709) and
        /// map areas that shall not be entered (ISOM 520). Areas that are only partly inside the
        /// corridor are fine.</param>
        public CorridorPathfinder(IReadOnlyList<PointF> corridor, IEnumerable<IReadOnlyList<PointF>> obstacles)
        {
            this.corridor = corridor.ToArray();
            this.obstacles = obstacles.Where(o => o.Count >= 3).Select(o => o.ToArray()).ToList();

            AddBoundary(this.corridor);
            foreach (PointF[] obstacle in this.obstacles)
                AddBoundary(obstacle);

            // Corners worth bending at: boundary vertices that a route can actually stand on.
            foreach (PointF v in boundaryVertices) {
                if (IsFree(v))
                    corners.Add(v);
            }
        }

        void AddBoundary(PointF[] polygon)
        {
            for (int i = 0; i < polygon.Length; ++i) {
                edges.Add((polygon[i], polygon[(i + 1) % polygon.Length]));
                boundaryVertices.Add(polygon[i]);
            }
        }

        /// <summary>True if a point is inside (or on the edge of) the corridor and not strictly inside an obstacle.</summary>
        bool IsFree(PointF p)
        {
            if (ZoneGeometry.Locate(p, corridor) == PointLocation.Outside)
                return false;
            foreach (PointF[] obstacle in obstacles) {
                if (ZoneGeometry.Locate(p, obstacle) == PointLocation.Inside)
                    return false;
            }
            return true;
        }

        /// <summary>True if the straight line from a to b stays in free space.</summary>
        public bool IsVisible(PointF a, PointF b)
        {
            if (ZoneGeometry.Distance(a, b) <= ZoneGeometry.Epsilon)
                return true;

            foreach ((PointF c, PointF d) in edges) {
                if (ZoneGeometry.SegmentsProperlyIntersect(a, b, c, d))
                    return false;
            }

            // The line may touch boundary corners without crossing an edge, for example when it
            // passes exactly through a corner, or runs along an edge. Split it at every corner it
            // touches and check that each piece lies in free space.
            List<double> cuts = new List<double> { 0, 1 };
            double dx = (double)b.X - a.X, dy = (double)b.Y - a.Y, len2 = dx * dx + dy * dy;
            foreach (PointF v in boundaryVertices) {
                if (ZoneGeometry.IsOnSegment(v, a, b)) {
                    double t = (((double)v.X - a.X) * dx + ((double)v.Y - a.Y) * dy) / len2;
                    if (t > 0 && t < 1)
                        cuts.Add(t);
                }
            }
            cuts.Sort();
            for (int i = 1; i < cuts.Count; ++i) {
                double t = (cuts[i - 1] + cuts[i]) / 2;
                PointF mid = new PointF((float)(a.X + t * dx), (float)(a.Y + t * dy));
                if (!IsFree(mid))
                    return false;
            }
            return true;
        }

        /// <summary>Finds the shortest route from start to finish.</summary>
        public CorridorRoute FindRoute(PointF start, PointF finish)
        {
            if (ZoneGeometry.Locate(start, corridor) == PointLocation.Outside)
                return new CorridorRoute { Status = RouteStatus.StartOutsideCorridor };
            if (ZoneGeometry.Locate(finish, corridor) == PointLocation.Outside)
                return new CorridorRoute { Status = RouteStatus.FinishOutsideCorridor };
            if (!IsFree(start))
                return new CorridorRoute { Status = RouteStatus.StartInObstacle };
            if (!IsFree(finish))
                return new CorridorRoute { Status = RouteStatus.FinishInObstacle };

            // Nodes: 0 = start, 1 = finish, then the corners.
            List<PointF> nodes = new List<PointF> { start, finish };
            nodes.AddRange(corners);
            int n = nodes.Count;

            double[] dist = Enumerable.Repeat(double.PositiveInfinity, n).ToArray();
            int[] prev = Enumerable.Repeat(-1, n).ToArray();
            bool[] done = new bool[n];
            dist[0] = 0;

            for (;;) {
                int u = -1;
                for (int i = 0; i < n; ++i) {
                    if (!done[i] && !double.IsPositiveInfinity(dist[i]) && (u < 0 || dist[i] < dist[u]))
                        u = i;
                }
                if (u < 0 || u == 1)
                    break;
                done[u] = true;

                for (int v = 0; v < n; ++v) {
                    if (done[v])
                        continue;
                    double d = dist[u] + ZoneGeometry.Distance(nodes[u], nodes[v]);
                    if (d < dist[v] - 1e-12 && IsVisible(nodes[u], nodes[v])) {
                        dist[v] = d;
                        prev[v] = u;
                    }
                }
            }

            if (double.IsPositiveInfinity(dist[1]))
                return new CorridorRoute { Status = RouteStatus.NoRoute };

            List<PointF> path = new List<PointF>();
            for (int v = 1; v >= 0; v = prev[v])
                path.Add(nodes[v]);
            path.Reverse();

            return new CorridorRoute { Status = RouteStatus.Ok, Points = path.ToArray(), LengthMm = dist[1] };
        }
    }

    /// <summary>The shortest route for one pair of start and finish in a corridor.</summary>
    public class TerminalPairRoute
    {
        public int StartId;
        public int FinishId;
        public CorridorRoute Route;
    }

    public static class CorridorAnalysis
    {
        /// <summary>
        /// Shortest routes for every allowed pair of start and finish of a corridor.
        /// Before courses are laid it is not known which finish a course will use, so all pairs are given.
        /// </summary>
        /// <param name="extraObstacles">Areas from the map that shall not be entered (ISOM 520).
        /// Null means the 520 areas of the map now loaded (ZoneMapObstacles).</param>
        public static List<TerminalPairRoute> RoutesForAllPairs(ZoneData data, Corridor corridor, IEnumerable<IReadOnlyList<PointF>> extraObstacles = null)
        {
            List<IReadOnlyList<PointF>> obstacles = data.OutOfBoundsZones().Select(z => (IReadOnlyList<PointF>)z.Points).ToList();
            if (extraObstacles != null) {
                obstacles.AddRange(extraObstacles);
            }
            else if (corridor.Points.Length >= 3) {
                // Only the map's areas near the corridor can be in the way.
                RectangleF bounds = ZoneGeometry.Bounds(corridor.Points);
                bounds.Inflate(1, 1);
                obstacles.AddRange(ZoneMapObstacles.Within(ZoneMapObstacles.Current, bounds));
            }

            // The same routes are asked for several times each time the map is drawn; remember them.
            string key = CacheKey(data, corridor, obstacles);
            lock (cache) {
                if (cache.TryGetValue(key, out List<TerminalPairRoute> cached))
                    return new List<TerminalPairRoute>(cached);
            }

            CorridorPathfinder finder = new CorridorPathfinder(corridor.Points, obstacles);
            List<TerminalPairRoute> result = new List<TerminalPairRoute>();

            foreach (int startId in corridor.StartIds) {
                CorridorTerminal start = data.FindTerminal(startId);
                if (start == null)
                    continue;
                foreach (int finishId in corridor.FinishIds) {
                    CorridorTerminal finish = data.FindTerminal(finishId);
                    if (finish == null)
                        continue;
                    result.Add(new TerminalPairRoute {
                        StartId = startId, FinishId = finishId,
                        Route = finder.FindRoute(start.Location, finish.Location)
                    });
                }
            }

            lock (cache) {
                if (cache.Count >= MaxCached)
                    cache.Clear();
                cache[key] = new List<TerminalPairRoute>(result);
            }
            return result;
        }

        const int MaxCached = 64;
        static readonly Dictionary<string, List<TerminalPairRoute>> cache = new Dictionary<string, List<TerminalPairRoute>>();

        // Everything the routes depend on: the corridor, its starts and finishes and the obstacles.
        static string CacheKey(ZoneData data, Corridor corridor, List<IReadOnlyList<PointF>> obstacles)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            void Add(IEnumerable<PointF> points)
            {
                foreach (PointF p in points)
                    sb.Append(BitConverter.SingleToInt32Bits(p.X)).Append(',').Append(BitConverter.SingleToInt32Bits(p.Y)).Append(';');
                sb.Append('|');
            }
            Add(corridor.Points);
            foreach (int id in corridor.StartIds) {
                CorridorTerminal t = data.FindTerminal(id);
                sb.Append('s').Append(id);
                if (t != null) Add(new[] { t.Location });
            }
            foreach (int id in corridor.FinishIds) {
                CorridorTerminal t = data.FindTerminal(id);
                sb.Append('f').Append(id);
                if (t != null) Add(new[] { t.Location });
            }
            foreach (IReadOnlyList<PointF> o in obstacles)
                Add(o);
            return sb.ToString();
        }

        /// <summary>The shortest of the routes found, or null if no pair has a route.</summary>
        public static TerminalPairRoute Shortest(IEnumerable<TerminalPairRoute> routes)
        {
            return routes.Where(r => r.Route.Found).OrderBy(r => r.Route.LengthMm).FirstOrDefault();
        }
    }
}
