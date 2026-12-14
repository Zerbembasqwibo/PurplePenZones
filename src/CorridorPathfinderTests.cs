using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class CorridorPathfinderTests
    {
        static PointF P(float x, float y) => new PointF(x, y);

        static PointF[] Rect(float x1, float y1, float x2, float y2) =>
            new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        static double Dist(float x1, float y1, float x2, float y2) =>
            Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));

        const double Tol = 1e-4;

        [TestMethod]
        public void StraightLineInOpenCorridor()
        {
            var finder = new CorridorPathfinder(Rect(0, 0, 100, 50), new PointF[0][]);
            CorridorRoute route = finder.FindRoute(P(10, 10), P(90, 40));
            Assert.AreEqual(RouteStatus.Ok, route.Status);
            Assert.AreEqual(2, route.Points.Length);
            Assert.AreEqual(Dist(10, 10, 90, 40), route.LengthMm, Tol);
        }

        [TestMethod]
        public void ObstacleNearbyButNotInTheWayIsIgnored()
        {
            // An out-of-bounds area beside the straight line must not cause a detour.
            var finder = new CorridorPathfinder(Rect(0, 0, 100, 100), new[] { Rect(40, 5, 70, 35) });
            CorridorRoute route = finder.FindRoute(P(10, 50), P(90, 60));
            Assert.AreEqual(RouteStatus.Ok, route.Status);
            Assert.AreEqual(2, route.Points.Length);
            Assert.AreEqual(Dist(10, 50, 90, 60), route.LengthMm, Tol);
        }

        [TestMethod]
        public void GoesAroundObstacleCorners()
        {
            var finder = new CorridorPathfinder(Rect(0, 0, 100, 100), new[] { Rect(40, 30, 60, 70) });
            CorridorRoute route = finder.FindRoute(P(10, 50), P(90, 50));
            Assert.AreEqual(RouteStatus.Ok, route.Status);
            // Over or under the obstacle: start -> corner -> corner -> finish.
            double expected = 2 * Dist(10, 50, 40, 30) + 20;
            Assert.AreEqual(expected, route.LengthMm, Tol);
            Assert.AreEqual(4, route.Points.Length);
        }

        [TestMethod]
        public void BendsAtInnerCornerOfCorridor()
        {
            // An L-shaped corridor: the route is a taut string around the inner corner (30,30).
            PointF[] l = { P(0, 0), P(100, 0), P(100, 30), P(30, 30), P(30, 100), P(0, 100) };
            var finder = new CorridorPathfinder(l, new PointF[0][]);
            CorridorRoute route = finder.FindRoute(P(90, 15), P(15, 90));
            Assert.AreEqual(RouteStatus.Ok, route.Status);
            CollectionAssert.AreEqual(new[] { P(90, 15), P(30, 30), P(15, 90) }, route.Points);
            Assert.AreEqual(Dist(90, 15, 30, 30) + Dist(30, 30, 15, 90), route.LengthMm, Tol);
        }

        [TestMethod]
        public void RouteAlongObstacleEdgeIsAllowed()
        {
            // The straight line runs exactly along the edge of an out-of-bounds area.
            var finder = new CorridorPathfinder(Rect(0, 0, 100, 100), new[] { Rect(30, 50, 70, 80) });
            CorridorRoute route = finder.FindRoute(P(10, 50), P(90, 50));
            Assert.AreEqual(RouteStatus.Ok, route.Status);
            Assert.AreEqual(80, route.LengthMm, Tol);
        }

        [TestMethod]
        public void LineThroughObstacleCornerIntoObstacleIsNotAllowed()
        {
            // A diagonal from one corner of the obstacle to the opposite corner crosses its inside.
            var finder = new CorridorPathfinder(Rect(0, 0, 100, 100), new[] { Rect(40, 40, 60, 60) });
            Assert.IsFalse(finder.IsVisible(P(30, 30), P(70, 70)));
            Assert.IsTrue(finder.IsVisible(P(30, 30), P(40, 40)));
            Assert.IsTrue(finder.IsVisible(P(40, 40), P(60, 40)));
        }

        [TestMethod]
        public void NoRouteWhenObstacleCutsCorridor()
        {
            var finder = new CorridorPathfinder(Rect(0, 0, 100, 20), new[] { Rect(40, -10, 60, 30) });
            Assert.AreEqual(RouteStatus.NoRoute, finder.FindRoute(P(10, 10), P(90, 10)).Status);
        }

        [TestMethod]
        public void StartOrFinishInWrongPlace()
        {
            var finder = new CorridorPathfinder(Rect(0, 0, 100, 100), new[] { Rect(40, 40, 60, 60) });
            Assert.AreEqual(RouteStatus.StartOutsideCorridor, finder.FindRoute(P(-5, 10), P(90, 10)).Status);
            Assert.AreEqual(RouteStatus.FinishOutsideCorridor, finder.FindRoute(P(5, 10), P(190, 10)).Status);
            Assert.AreEqual(RouteStatus.StartInObstacle, finder.FindRoute(P(50, 50), P(90, 10)).Status);
            Assert.AreEqual(RouteStatus.FinishInObstacle, finder.FindRoute(P(5, 10), P(45, 45)).Status);
        }

        [TestMethod]
        public void StartAndFinishOnCorridorEdgeAreAllowed()
        {
            var finder = new CorridorPathfinder(Rect(0, 0, 100, 100), new PointF[0][]);
            CorridorRoute route = finder.FindRoute(P(0, 50), P(100, 50));
            Assert.AreEqual(RouteStatus.Ok, route.Status);
            Assert.AreEqual(100, route.LengthMm, Tol);
        }

        static ZoneData TwoStartsTwoFinishes()
        {
            ZoneData data = new ZoneData();
            data.Terminals.Add(new CorridorTerminal { Id = 1, Location = P(10, 50) });
            data.Terminals.Add(new CorridorTerminal { Id = 2, Location = P(10, 10) });
            data.Terminals.Add(new CorridorTerminal { Id = 3, IsFinish = true, Location = P(90, 50) });
            data.Terminals.Add(new CorridorTerminal { Id = 4, IsFinish = true, Location = P(50, 90) });
            data.Corridors.Add(new Corridor {
                Id = 5, Level = DifficultyLevel.Orange, Points = Rect(0, 0, 100, 100),
                StartIds = { 1, 2 }, FinishIds = { 3, 4 }
            });
            return data;
        }

        [TestMethod]
        public void RoutesForEveryPairOfStartAndFinish()
        {
            ZoneData data = TwoStartsTwoFinishes();
            List<TerminalPairRoute> routes = CorridorAnalysis.RoutesForAllPairs(data, data.Corridors[0]);
            Assert.AreEqual(4, routes.Count);
            Assert.IsTrue(routes.All(r => r.Route.Found));

            TerminalPairRoute shortest = CorridorAnalysis.Shortest(routes);
            // (10,50)->(50,90) and (10,50)->(90,50): sqrt(3200)=56.6 < 80.
            Assert.AreEqual(1, shortest.StartId);
            Assert.AreEqual(4, shortest.FinishId);
            Assert.AreEqual(Dist(10, 50, 50, 90), shortest.Route.LengthMm, Tol);
        }

        [TestMethod]
        public void OnlyMarkedGameRefugesBlockTheRoute()
        {
            ZoneData data = TwoStartsTwoFinishes();
            data.Corridors[0].StartIds = new List<int> { 1 };
            data.Corridors[0].FinishIds = new List<int> { 3 };

            // An unmarked game refuge across the straight line: competitors don't know about it.
            data.Zones.Add(new Zone { Id = 10, Kind = ZoneKind.GameRefugeUnmarked, Points = Rect(40, 40, 60, 60) });
            TerminalPairRoute r = CorridorAnalysis.RoutesForAllPairs(data, data.Corridors[0]).Single();
            Assert.AreEqual(80, r.Route.LengthMm, Tol);

            // A taped one has to be run around.
            data.Zones[0].Kind = ZoneKind.GameRefugeTapedContinuous;
            r = CorridorAnalysis.RoutesForAllPairs(data, data.Corridors[0]).Single();
            Assert.AreEqual(2 * Dist(10, 50, 40, 40) + 20, r.Route.LengthMm, Tol);
        }

        [TestMethod]
        public void MapAreasThatShallNotBeEnteredBlockTheRoute()
        {
            // ISOM 520 areas from the map are passed in as extra obstacles.
            ZoneData data = TwoStartsTwoFinishes();
            data.Corridors[0].StartIds = new List<int> { 1 };
            data.Corridors[0].FinishIds = new List<int> { 3 };
            TerminalPairRoute r = CorridorAnalysis.RoutesForAllPairs(data, data.Corridors[0], new[] { Rect(40, 40, 60, 60) }).Single();
            Assert.AreEqual(2 * Dist(10, 50, 40, 40) + 20, r.Route.LengthMm, Tol);
        }
    }
}
