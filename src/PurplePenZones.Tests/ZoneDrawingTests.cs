using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZoneDrawingTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        [TestMethod]
        public void HorizontalHatchInSquare()
        {
            List<PointF[]> lines = ZoneGeometry.HatchLines(Rect(0, 0, 10, 10), 0, 2, 1);
            // y = 1, 3, 5, 7, 9, each running the full width.
            Assert.AreEqual(5, lines.Count);
            foreach (PointF[] line in lines) {
                Assert.AreEqual(10, ZoneGeometry.Distance(line[0], line[1]), 1e-4);
                Assert.AreEqual(line[0].Y, line[1].Y, 1e-4);
            }
            CollectionAssert.AreEqual(new[] { 1f, 3f, 5f, 7f, 9f }, lines.Select(l => (float)Math.Round(l[0].Y, 3)).ToArray());
        }

        [TestMethod]
        public void DiagonalHatchStaysInsidePolygon()
        {
            PointF[] polygon = { P(0, 0), P(40, 0), P(40, 10), P(10, 10), P(10, 40), P(0, 40) };   // L shape
            List<PointF[]> lines = ZoneGeometry.HatchLines(polygon, 45, 3, 0);
            Assert.IsTrue(lines.Count > 5);
            foreach (PointF[] line in lines) {
                for (int i = 1; i < 10; ++i) {
                    float t = i / 10f;
                    PointF p = new PointF(line[0].X + t * (line[1].X - line[0].X), line[0].Y + t * (line[1].Y - line[0].Y));
                    Assert.AreNotEqual(PointLocation.Outside, ZoneGeometry.Locate(p, polygon), $"{p} outside");
                }
            }
        }

        [TestMethod]
        public void OffsetsPutLevelsSideBySide()
        {
            // Two levels hatched in the same area never draw on top of each other.
            PointF[] square = Rect(0, 0, 20, 20);
            float period = 0.5F * DifficultyLevelInfo.HatchSlotCount;
            var yellow = ZoneGeometry.HatchLines(square, 0, period, 0.5 * DifficultyLevelInfo.HatchSlot(DifficultyLevel.Yellow));
            var orange = ZoneGeometry.HatchLines(square, 0, period, 0.5 * DifficultyLevelInfo.HatchSlot(DifficultyLevel.Orange));
            var yellowYs = yellow.Select(l => Math.Round(l[0].Y, 3)).ToList();
            var orangeYs = orange.Select(l => Math.Round(l[0].Y, 3)).ToList();
            Assert.IsTrue(yellowYs.Count > 3);
            Assert.IsFalse(yellowYs.Intersect(orangeYs).Any());
        }

        [TestMethod]
        public void NothingToDrawForEmptyData()
        {
            Assert.AreEqual(0, ZoneDrawing.Create(new ZoneData()).Count);
        }

        static ZoneData Sample()
        {
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Kind = ZoneKind.GameRefugeTapedContinuous, Points = Rect(40, 40, 60, 60) });
            data.Zones.Add(new Zone { Id = 2, Kind = ZoneKind.Parking, ParkingLayout = ParkingLayout.LineParallel, Points = new[] { P(0, -10), P(50, -10) } });
            data.Terminals.Add(new CorridorTerminal { Id = 3, Location = P(10, 50) });
            data.Terminals.Add(new CorridorTerminal { Id = 4, IsFinish = true, Location = P(90, 50) });
            data.Corridors.Add(new Corridor { Id = 5, Level = DifficultyLevel.Orange, Points = Rect(0, 0, 100, 100), StartIds = { 3 }, FinishIds = { 4 } });
            return data;
        }

        [TestMethod]
        public void ZoneCorridorRouteAndTerminalsAreDrawn()
        {
            List<ZoneDrawingLine> lines = ZoneDrawing.Create(Sample());
            uint purple = ZoneDrawing.ZoneColor(ZoneKind.GameRefugeTapedContinuous);
            uint orange = DifficultyLevelInfo.EdgeColor(DifficultyLevel.Orange);

            // Out-of-bounds zone: not drawn here, because it is drawn as ISOM 709 with the courses.
            Assert.IsFalse(lines.Any(l => l.Color == purple));

            // Parking along a road: one thick line.
            Assert.AreEqual(1, lines.Count(l => l.Color == ZoneDrawing.ZoneColor(ZoneKind.Parking)));

            // Corridor: a dashed closed edge, hatch lines, and the route around the zone.
            List<ZoneDrawingLine> orangeLines = lines.Where(l => l.Color == orange).ToList();
            Assert.IsTrue(orangeLines.Any(l => l.Dashed && l.Points.Length == 5));
            // The hatching is a lighter tint of the edge color, so text and map stay readable.
            Assert.IsTrue(lines.Count(l => l.Color == ZoneDrawing.Tint(orange, 0.35) && !l.Dashed && l.Points.Length == 2) > 5);
            ZoneDrawingLine route = orangeLines.Single(l => l.Dashed && l.Points.Length == 4);
            Assert.AreEqual(P(10, 50), route.Points[0]);
            Assert.AreEqual(P(90, 50), route.Points[3]);

            // A start triangle and a finish double circle.
            Assert.AreEqual(3, lines.Count(l => l.Color == 0xFF444444));
        }

        [TestMethod]
        public void UnmarkedGameRefugeIsDrawnWithDashedEdge()
        {
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Kind = ZoneKind.GameRefugeUnmarked, Points = Rect(0, 0, 20, 20) });
            List<ZoneDrawingLine> lines = ZoneDrawing.Create(data);
            uint color = ZoneDrawing.ZoneColor(ZoneKind.GameRefugeUnmarked);
            Assert.IsTrue(lines.Any(l => l.Color == color && l.Dashed && l.Points.Length == 5));
            Assert.IsTrue(lines.Count(l => l.Color == ZoneDrawing.Tint(color, 0.45) && l.Points.Length == 2) > 5);
        }

        [TestMethod]
        public void HiddenCorridorsAreNotDrawn()
        {
            ZoneData data = Sample();
            uint orange = DifficultyLevelInfo.EdgeColor(DifficultyLevel.Orange);

            var options = new ZoneDrawingOptions();
            options.HiddenLevels.Add(DifficultyLevel.Orange);
            List<ZoneDrawingLine> lines = ZoneDrawing.Create(data, options);
            Assert.IsFalse(lines.Any(l => l.Color == orange));
            Assert.IsFalse(lines.Any(l => l.Color == 0xFF444444));   // its start and finish are hidden too

            data.Corridors[0].Hidden = true;
            Assert.IsFalse(ZoneDrawing.Create(data).Any(l => l.Color == orange));
        }

        [TestMethod]
        public void RoutesCanBeTurnedOff()
        {
            uint orange = DifficultyLevelInfo.EdgeColor(DifficultyLevel.Orange);
            List<ZoneDrawingLine> lines = ZoneDrawing.Create(Sample(), new ZoneDrawingOptions { ShowShortestRoutes = false });
            Assert.IsFalse(lines.Any(l => l.Color == orange && l.Dashed && l.Points.Length == 4));
        }
        [TestMethod]
        public void LabelPointIsInsideEvenForUShape()
        {
            PointF[] square = Rect(0, 0, 10, 10);
            Assert.AreEqual(P(5, 5), ZoneGeometry.LabelPoint(square));

            // A U shape: the centroid falls in the opening, so another point inside is used.
            PointF[] u = { P(0, 0), P(30, 0), P(30, 30), P(20, 30), P(20, 10), P(10, 10), P(10, 30), P(0, 30) };
            PointF p = ZoneGeometry.LabelPoint(u);
            Assert.AreEqual(PointLocation.Inside, ZoneGeometry.Locate(p, u), p.ToString());
        }

        [TestMethod]
        public void PointHalfwayAlongLine()
        {
            Assert.AreEqual(P(10, 5), ZoneGeometry.PointAlongPolyline(new[] { P(0, 0), P(10, 0), P(10, 20) }, 0.5));
            Assert.AreEqual(P(0, 0), ZoneGeometry.PointAlongPolyline(new[] { P(0, 0), P(10, 0) }, 0));
            Assert.AreEqual(P(10, 0), ZoneGeometry.PointAlongPolyline(new[] { P(0, 0), P(10, 0) }, 1));
        }

        [TestMethod]
        public void ParkingZonesGetCarLabels()
        {
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Kind = ZoneKind.Parking, Points = Rect(0, 0, 10, 10) });   // 10 000 m² at 1:10 000
            data.Zones.Add(new Zone { Id = 2, Kind = ZoneKind.Parking, ParkingLayout = ParkingLayout.LinePerpendicular, Points = new[] { P(0, 20), P(10, 20) } });
            data.Zones.Add(new Zone { Id = 3, Kind = ZoneKind.Arena, Points = Rect(20, 0, 30, 10) });

            // Without names: only the numbers of cars.
            ZoneDrawingOptions noNames = new ZoneDrawingOptions { ShowNames = false };
            List<ZoneDrawingLabel> labels = ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings(), noNames);
            Assert.AreEqual(2, labels.Count);
            Assert.AreEqual("\u2248 400 bilar", labels[0].Text);
            Assert.AreEqual(P(5, 5), labels[0].Center);           // too wide to fit inside: in the middle
            Assert.IsTrue(labels[0].Bold);
            Assert.AreEqual("\u2248 40 bilar", labels[1].Text);
            Assert.AreEqual(5, labels[1].Center.X, 1e-4);         // beside the road, not on it
            Assert.IsTrue(labels[1].Center.Y > 21);

            Assert.AreEqual(0, ZoneDrawing.CreateLabels(data, 0, new ParkingSettings()).Count);
            Assert.AreEqual(0, ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings(), new ZoneDrawingOptions { ShowZones = false }).Count);
        }

        [TestMethod]
        public void ZonesGetNamesWithOutline()
        {
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Kind = ZoneKind.Parking, Name = "Åkern", Points = Rect(0, 0, 40, 40) });
            data.Zones.Add(new Zone { Id = 3, Kind = ZoneKind.Arena, Points = Rect(50, 0, 90, 40) });

            List<ZoneDrawingLabel> labels = ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings());
            CollectionAssert.AreEqual(new[] { "Åkern", "\u2248 6400 bilar", "Arena" }, labels.Select(l => l.Text).ToArray());
            Assert.IsTrue(labels.All(l => l.HaloWidth > 0));
            Assert.IsTrue(labels[0].Center.Y > labels[1].Center.Y);   // the name above the number
            Assert.AreEqual(labels[0].Center.X, labels[1].Center.X, 1e-4);
            Assert.IsTrue(labels.Take(2).All(l => ZoneGeometry.Locate(l.Center, data.Zones[0].Points) == PointLocation.Inside));
            Assert.AreEqual(ZoneDrawing.ReadableTextColor(ZoneDrawing.ZoneColor(ZoneKind.Arena)), labels[2].Color);
        }

        [TestMethod]
        public void LabelsAvoidRoutesAndEachOther()
        {
            // A long corridor with its route along the middle: the text goes beside the route.
            ZoneData data = new ZoneData();
            data.Terminals.Add(new CorridorTerminal { Id = 1, Location = P(5, 20) });
            data.Terminals.Add(new CorridorTerminal { Id = 2, IsFinish = true, Location = P(95, 20) });
            data.Corridors.Add(new Corridor { Id = 3, Name = "Gul 1", Level = DifficultyLevel.Yellow, Points = Rect(0, 0, 100, 40), StartIds = { 1 }, FinishIds = { 2 } });

            List<ZoneDrawingLabel> labels = ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings());
            Assert.AreEqual(2, labels.Count);
            Assert.AreEqual("Gul 1", labels[0].Text);
            Assert.IsTrue(labels[0].Bold);
            Assert.AreEqual("kortast 0,9 km", labels[1].Text);
            float textHeight = labels[0].DigitHeight * 2;
            Assert.IsTrue(labels.All(l => Math.Abs(l.Center.Y - 20) > textHeight / 2), "the text must not lie on the route");
            Assert.IsTrue(labels.All(l => ZoneGeometry.Locate(l.Center, data.Corridors[0].Points) == PointLocation.Inside));
        }

        [TestMethod]
        public void ColorsForHatchingAndText()
        {
            Assert.AreEqual(0xFFFFFFFF, ZoneDrawing.Tint(0xFF000000, 1));
            Assert.AreEqual(0xFF000000, ZoneDrawing.Tint(0xFF000000, 0));
            Assert.AreEqual(0xFF808080, ZoneDrawing.Tint(0xFF000000, 128 / 255.0));
            Assert.AreEqual(0xFF444444, ZoneDrawing.ReadableTextColor(0xFF444444));   // dark enough already
            uint yellow = ZoneDrawing.ReadableTextColor(DifficultyLevelInfo.EdgeColor(DifficultyLevel.Yellow));
            Assert.IsTrue(((yellow >> 8) & 0xFF) < ((DifficultyLevelInfo.EdgeColor(DifficultyLevel.Yellow) >> 8) & 0xFF));
        }
    }
}
