using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.MapModel;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class MapObstaclesAndLegsTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        [TestCleanup]
        public void NoMapAreasLeft() => ZoneMapObstacles.Clear();

        [TestMethod]
        public void SegmentLeavesPolygon()
        {
            // An L-shaped corridor: the straight line across the inner corner leaves it.
            PointF[] l = { P(0, 0), P(40, 0), P(40, 10), P(10, 10), P(10, 40), P(0, 40) };
            Assert.IsTrue(ZoneGeometry.SegmentLeavesPolygon(P(35, 5), P(5, 35), l));
            Assert.IsFalse(ZoneGeometry.SegmentLeavesPolygon(P(35, 5), P(5, 5), l));
            Assert.IsFalse(ZoneGeometry.SegmentLeavesPolygon(P(5, 35), P(5, 5), l));
            Assert.IsFalse(ZoneGeometry.SegmentLeavesPolygon(P(0, 0), P(40, 0), l));     // along the edge
            Assert.IsFalse(ZoneGeometry.SegmentLeavesPolygon(P(5, 5), P(10, 10), l));    // to the inner corner
            Assert.IsTrue(ZoneGeometry.SegmentLeavesPolygon(P(5, 5), P(50, 5), l));      // ends outside
        }

        [TestMethod]
        public void LegLeavingTheCorridorIsReported()
        {
            ZoneData data = new ZoneData();
            data.Corridors.Add(new Corridor { Id = 1, Name = "Gul 1", Level = DifficultyLevel.Yellow,
                Points = new[] { P(0, 0), P(40, 0), P(40, 10), P(10, 10), P(10, 40), P(0, 40) } });
            data.Classes.Add(new ZoneClass { Id = 2, Name = "H12", Level = DifficultyLevel.Yellow, CourseId = 7 });

            CheckCourse course = new CheckCourse { CourseId = 7, Name = "Bana 7" };
            course.Controls.Add(new CheckControl { Label = "Start", Location = P(35, 5) });
            course.Controls.Add(new CheckControl { Label = "31", Location = P(5, 35) });
            course.Controls.Add(new CheckControl { Label = "Mål", Location = P(5, 5) });
            course.Legs.Add((0, 1));
            course.Legs.Add((1, 2));

            CollectionAssert.AreEqual(new[] { "Sträckan Start–31 går rakt utanför stråket Gul 1. Kontrollera vägvalen." },
                                      ZoneValidation.Check(data, course));

            // A control outside is reported once, not again for its legs.
            course.Controls[1].Location = P(30, 30);
            CollectionAssert.AreEqual(new[] { "31 ligger utanför stråket Gul 1." }, ZoneValidation.Check(data, course));
        }

        [TestMethod]
        public void SymbolNumbers()
        {
            Assert.IsTrue(ZoneMapObstacles.IsOutOfBoundsSymbol("520"));
            Assert.IsTrue(ZoneMapObstacles.IsOutOfBoundsSymbol("520.0"));
            Assert.IsTrue(ZoneMapObstacles.IsOutOfBoundsSymbol(" 520.1 "));
            Assert.IsFalse(ZoneMapObstacles.IsOutOfBoundsSymbol("521.0"));
            Assert.IsFalse(ZoneMapObstacles.IsOutOfBoundsSymbol("5200"));
            Assert.IsFalse(ZoneMapObstacles.IsOutOfBoundsSymbol("709"));
            Assert.IsFalse(ZoneMapObstacles.IsOutOfBoundsSymbol(""));
            Assert.IsFalse(ZoneMapObstacles.IsOutOfBoundsSymbol(null));
        }

        [TestMethod]
        public void AreasAreSimplifiedAndCounted()
        {
            int before = ZoneMapObstacles.ChangeNum;
            // A square with many points along its sides, closed by repeating the first point.
            List<PointF> square = new List<PointF>();
            for (int i = 0; i < 10; ++i) square.Add(P(i, 0));
            for (int i = 0; i < 10; ++i) square.Add(P(10, i));
            for (int i = 10; i > 0; --i) square.Add(P(i, 10));
            for (int i = 10; i > 0; --i) square.Add(P(0, i));
            square.Add(P(0, 0));
            ZoneMapObstacles.Set(new IReadOnlyList<PointF>[] { square, new[] { P(0, 0), P(1, 1) } });

            Assert.AreEqual(1, ZoneMapObstacles.Current.Count);
            Assert.IsTrue(ZoneMapObstacles.Current[0].Length <= 5, string.Join(" ", ZoneMapObstacles.Current[0]));
            Assert.AreEqual(100, System.Math.Abs(ZoneGeometry.Area(ZoneMapObstacles.Current[0])), 1e-3);
            Assert.AreEqual(before + 1, ZoneMapObstacles.ChangeNum);

            ZoneMapObstacles.Set(new IReadOnlyList<PointF>[] { square });
            Assert.AreEqual(before + 1, ZoneMapObstacles.ChangeNum);   // the same areas: nothing to redraw

            // The zone store's change number follows, so the course view is drawn again.
            ZoneStore store = new ZoneStore(new UndoMgr(5));
            int storeBefore = store.ChangeNum;
            ZoneMapObstacles.Clear();
            Assert.AreNotEqual(storeBefore, store.ChangeNum);
        }

        static ZoneData Corridor()
        {
            ZoneData data = new ZoneData();
            data.Terminals.Add(new CorridorTerminal { Id = 1, Location = P(10, 50) });
            data.Terminals.Add(new CorridorTerminal { Id = 2, IsFinish = true, Location = P(90, 50) });
            data.Corridors.Add(new Corridor { Id = 3, Name = "Svart 1", Level = DifficultyLevel.Black, Points = Rect(0, 0, 100, 100), StartIds = { 1 }, FinishIds = { 2 } });
            data.Classes.Add(new ZoneClass { Id = 4, Name = "H21", Level = DifficultyLevel.Black, CourseId = 7 });
            return data;
        }

        [TestMethod]
        public void RoutesGoAroundTheMapsAreas()
        {
            ZoneData data = Corridor();
            TerminalPairRoute straight = CorridorAnalysis.RoutesForAllPairs(data, data.Corridors[0]).Single();
            Assert.AreEqual(80, straight.Route.LengthMm, 1e-3);

            ZoneMapObstacles.Set(new[] { Rect(40, 30, 60, 70) });
            TerminalPairRoute around = CorridorAnalysis.RoutesForAllPairs(data, data.Corridors[0]).Single();
            Assert.IsTrue(around.Route.LengthMm > 80);
            Assert.IsTrue(around.Route.Points.Any(p => p.Y >= 70 - 1e-3 || p.Y <= 30 + 1e-3));

            // Areas far away aren't in the way.
            ZoneMapObstacles.Set(new[] { Rect(300, 300, 320, 320) });
            Assert.AreEqual(80, CorridorAnalysis.RoutesForAllPairs(data, data.Corridors[0]).Single().Route.LengthMm, 1e-3);

            // An explicit list wins over the map.
            Assert.AreEqual(80, CorridorAnalysis.RoutesForAllPairs(data, data.Corridors[0], new PointF[0][]).Single().Route.LengthMm, 1e-3);
        }

        [TestMethod]
        public void ControlsAndLegsInTheMapsAreasAreReported()
        {
            ZoneData data = Corridor();
            ZoneMapObstacles.Set(new[] { Rect(40, 30, 60, 70) });
            CheckCourse course = new CheckCourse { CourseId = 7, Name = "Bana 7" };
            course.Controls.Add(new CheckControl { Label = "Start", Location = P(10, 50) });
            course.Controls.Add(new CheckControl { Label = "31", Location = P(90, 50) });
            course.Controls.Add(new CheckControl { Label = "32", Location = P(50, 60) });
            course.Legs.Add((0, 1));

            List<string> problems = ZoneValidation.Check(data, course);
            Assert.IsTrue(problems.Contains("32 ligger i ett område som inte får beträdas (520 på kartan)."), string.Join("\n", problems));
            Assert.IsTrue(problems.Contains("Sträckan Start–31 går rakt genom ett område som inte får beträdas (520 på kartan). Kontrollera vägvalen."), string.Join("\n", problems));

            StringAssert.Contains(ZoneValidation.Report(data, new[] { course }), "Kartan har 1 områden med symbol 520");
            ZoneMapObstacles.Clear();
            StringAssert.Contains(ZoneValidation.Report(data, new[] { course }), "Kartan har inga områden med symbol 520");
        }
    }
}
