using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class RoundETests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        // ---- Narrow passages ----

        // An hourglass: 100 mm long, 40 mm wide at the ends and 4 mm wide in the middle.
        static PointF[] Hourglass() => new[] { P(0, 0), P(48, 18), P(52, 18), P(100, 0), P(100, 40), P(52, 22), P(48, 22), P(0, 40) };

        [TestMethod]
        public void ClosestPointsOfSegments()
        {
            (PointF p, PointF q) = ZoneGeometry.ClosestPoints(P(0, 0), P(10, 0), P(5, 3), P(5, 10));
            Assert.AreEqual(P(5, 0), p);
            Assert.AreEqual(P(5, 3), q);
            (p, q) = ZoneGeometry.ClosestPoints(P(0, 0), P(10, 10), P(0, 10), P(10, 0));
            Assert.AreEqual(5, p.X, 1e-4); Assert.AreEqual(p, q);
        }

        [TestMethod]
        public void NarrowPassageWhereTheRouteGoes()
        {
            PointF[] corridor = Hourglass();
            PointF[] route = { P(5, 20), P(95, 20) };
            NarrowPassage narrowest = CorridorWidth.Narrowest(corridor, new[] { route });
            Assert.AreEqual(4, narrowest.WidthMm, 1e-3);
            Assert.AreEqual(20, narrowest.Middle.Y, 1e-3);

            List<NarrowPassage> narrow = CorridorWidth.NarrowPassages(corridor, new[] { route }, 10);
            Assert.AreEqual(1, narrow.Count);   // one place, even though several edges meet there
            Assert.AreEqual(0, CorridorWidth.NarrowPassages(corridor, new[] { route }, 3).Count);

            // A route that doesn't pass the narrow part (here: none through it) gives nothing.
            Assert.IsNull(CorridorWidth.Narrowest(corridor, new[] { new[] { P(5, 20), P(10, 20) } }));
        }

        [TestMethod]
        public void ABayIsNotANarrowPassage()
        {
            // A U shape: the gap across the opening is outside the corridor and must not count.
            PointF[] u = { P(0, 0), P(100, 0), P(100, 100), P(60, 100), P(60, 20), P(40, 20), P(40, 100), P(0, 100) };
            NarrowPassage narrowest = CorridorWidth.Narrowest(u, null);
            Assert.IsTrue(narrowest.WidthMm >= 20 - 1e-3, narrowest.WidthMm.ToString());
        }

        static ZoneData HourglassCorridor()
        {
            ZoneData data = new ZoneData();
            data.Terminals.Add(new CorridorTerminal { Id = 1, Location = P(5, 20) });
            data.Terminals.Add(new CorridorTerminal { Id = 2, IsFinish = true, Location = P(95, 20) });
            data.Corridors.Add(new Corridor { Id = 3, Name = "Gul 1", Level = DifficultyLevel.Yellow, Points = Hourglass(), StartIds = { 1 }, FinishIds = { 2 } });
            data.Classes.Add(new ZoneClass { Id = 4, Name = "H12", Level = DifficultyLevel.Yellow, CourseId = 7 });
            return data;
        }

        static CheckCourse Course(params (string label, float x, float y)[] controls)
        {
            CheckCourse course = new CheckCourse { CourseId = 7, Name = "Bana 7" };
            foreach (var c in controls)
                course.Controls.Add(new CheckControl { Label = c.label, Location = P(c.x, c.y) });
            for (int i = 1; i < controls.Length; ++i)
                course.Legs.Add((i - 1, i));
            return course;
        }

        [TestMethod]
        public void CheckReportsNarrowPassageWithPlace()
        {
            // 1:10 000: 4 mm is 40 m, narrower than 50 m.
            List<CourseProblem> problems = ZoneValidation.CheckDetailed(HourglassCorridor(), Course(("Start", 5, 20), ("Mål", 95, 20)), 10000);
            CourseProblem narrow = problems.Single();
            Assert.AreEqual("Stråket Gul 1 är bara 40 m brett där vägen passerar (under 50 m). Det kan bli en flaskhals.", narrow.Text);
            Assert.IsTrue(narrow.At.Value.X >= 48 && narrow.At.Value.X <= 52);   // anywhere along the narrow part
            Assert.IsTrue(narrow.LineFrom.HasValue && narrow.LineTo.HasValue);

            // Without a map scale, widths are not checked.
            Assert.AreEqual(0, ZoneValidation.CheckDetailed(HourglassCorridor(), Course(("Start", 5, 20), ("Mål", 95, 20)), 0).Count);

            ZoneInfo.Describe(HourglassCorridor(), new ZoneObjectRef(ZoneObjectKind.Corridor, 3), 10000, new ParkingSettings(), out _, out string text);
            StringAssert.Contains(text, "Smalast där vägen passerar: 40 m (smalt)");
        }

        [TestMethod]
        public void ProblemsHavePlaces()
        {
            ZoneData data = HourglassCorridor();
            data.Corridors[0].Points = Rect(0, 0, 100, 40);
            data.Zones.Add(new Zone { Id = 5, Name = "Viltzon", Kind = ZoneKind.GameRefugeTapedContinuous, Points = Rect(40, 10, 60, 30) });
            List<CourseProblem> problems = ZoneValidation.CheckDetailed(data, Course(("Start", 5, 20), ("31", 120, 20), ("32", 50, 25)));
            CourseProblem outside = problems.Single(p => p.Text.StartsWith("31 ligger utanför"));
            Assert.AreEqual(P(120, 20), outside.At);
            CourseProblem inZone = problems.Single(p => p.Text.StartsWith("32 ligger i förbjudet"));
            Assert.AreEqual(P(50, 25), inZone.At);
            CourseProblem leg = problems.Single(p => p.Text.StartsWith("Sträckan 31–32"));
            Assert.AreEqual(P(85, 22.5F), leg.At);

            // Check gives the same texts.
            CollectionAssert.AreEqual(problems.Select(p => p.Text).ToList(), ZoneValidation.Check(data, Course(("Start", 5, 20), ("31", 120, 20), ("32", 50, 25))));
        }

        [TestMethod]
        public void TipWhenPlaceControlsZoneHasNoControl()
        {
            ZoneData data = HourglassCorridor();
            data.Corridors[0].Points = Rect(0, 0, 100, 40);
            data.Zones.Add(new Zone { Id = 5, Name = "Bra kontrollområde", Kind = ZoneKind.PreferControls, Points = Rect(60, 5, 80, 35) });
            data.Zones.Add(new Zone { Id = 6, Name = "Långt bort", Kind = ZoneKind.PreferControls, Points = Rect(300, 300, 320, 320) });

            List<CourseProblem> problems = ZoneValidation.CheckDetailed(data, Course(("Start", 5, 20), ("Mål", 95, 20)));
            CourseProblem tip = problems.Single();
            Assert.IsTrue(tip.IsTip);
            Assert.AreEqual("Tips: banan har ingen kontroll i zonen där kontroller ska läggas (Bra kontrollområde).", tip.Text);
            Assert.IsNotNull(tip.At);

            Assert.AreEqual(0, ZoneValidation.CheckDetailed(data, Course(("Start", 5, 20), ("31", 70, 20), ("Mål", 95, 20))).Count);
        }

        [TestMethod]
        public void WarningMarks()
        {
            List<CourseProblem> problems = new List<CourseProblem> {
                new CourseProblem { Text = "a", At = P(10, 10) },
                new CourseProblem { Text = "b", At = P(10, 10) },                 // same place: one ring
                new CourseProblem { Text = "c" },                                  // no place: no mark
                new CourseProblem { Text = "d", At = P(50, 20), LineFrom = P(50, 18), LineTo = P(50, 22) },
                new CourseProblem { Text = "e", At = P(70, 20), IsTip = true },
            };
            List<ZoneDrawingLine> lines = ZoneDrawing.CreateWarningLines(problems);
            Assert.AreEqual(4, lines.Count);
            Assert.AreEqual(3, lines.Count(l => l.Color == ZoneDrawing.WarningColor));   // two rings and the line across
            ZoneDrawingLine tip = lines.Single(l => l.Color == ZoneDrawing.TipColor);
            Assert.IsTrue(tip.Dashed);
            Assert.IsTrue(lines.Any(l => l.Points.Length == 2 && l.Points[0] == P(50, 18)));
        }

        // ---- Tape list ----

        [TestMethod]
        public void TapeListReport()
        {
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Name = "Viltzon norr", Kind = ZoneKind.GameRefugeTapedContinuous, TapeType = "blå/gul", Points = Rect(0, 0, 10, 10) });     // 400 m at 1:10 000
            data.Zones.Add(new Zone { Id = 2, Name = "Viltzon syd", Kind = ZoneKind.GameRefugeTapedIntermittent, TapeType = "blå/gul", Points = Rect(0, 0, 5, 5) });       // 200 m
            data.Zones.Add(new Zone { Id = 3, Name = "Omarkerad", Kind = ZoneKind.GameRefugeUnmarked, Points = Rect(0, 0, 50, 50) });
            ManualTapeItem funnel = new ManualTapeItem { Description = "Spurtfålla", TapeType = "röd/vit", Meters = 120 };

            List<(Zone zone, double meters)> perZone = TapeList.PerZone(data, 10000);
            Assert.AreEqual(2, perZone.Count);
            Assert.AreEqual(400, perZone[0].meters, 1e-6);

            string report = TapeList.Report(data, 10000, new[] { funnel }, "Zonringen");
            StringAssert.Contains(report, "Materiallista snitsel \u2013 Zonringen");
            StringAssert.Contains(report, "Viltzon norr: 400 m, blå/gul");
            StringAssert.Contains(report, "Viltzon syd: 200 m, blå/gul (glest snitslad, hela omkretsen räknad)");
            StringAssert.Contains(report, "Spurtfålla: 120 m, röd/vit");
            StringAssert.Contains(report, "blå/gul: 600 m \u2013 beställ 700 m");    // 660 rounded up to 700
            StringAssert.Contains(report, "röd/vit: 120 m \u2013 beställ 150 m");
            Assert.IsFalse(report.Contains("Omarkerad"));

            Assert.AreEqual(0, TapeList.MetersToOrder(0));
            Assert.AreEqual(50, TapeList.MetersToOrder(10));
            Assert.AreEqual(550, TapeList.MetersToOrder(500));
        }

        [TestMethod]
        public void ManualTapeIsSavedAndLoaded()
        {
            ZoneData data = new ZoneData();
            data.ManualTape.Add(new ManualTapeItem { Description = "Spurtfålla", TapeType = "röd/vit", Meters = 120.5 });
            Assert.IsFalse(data.IsEmpty);
            StringBuilder sb = new StringBuilder();
            using (XmlWriter w = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = true }))
                ZoneXml.Write(w, data);
            ZoneData read;
            using (XmlReader r = XmlReader.Create(new StringReader(sb.ToString()))) {
                r.MoveToContent();
                read = ZoneXml.Read(r);
            }
            ManualTapeItem item = read.ManualTape.Single();
            Assert.AreEqual("Spurtfålla", item.Description);
            Assert.AreEqual("röd/vit", item.TapeType);
            Assert.AreEqual(120.5, item.Meters);

            ZoneData clone = data.Clone();
            clone.ManualTape[0].Meters = 1;
            Assert.AreEqual(120.5, data.ManualTape[0].Meters);
        }
    }
}
