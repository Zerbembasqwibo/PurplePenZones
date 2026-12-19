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
    public class StartPlacesTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        // Arena 0–20 x 0–20 mm; PurplePen start 2 at (20, 300): 280 mm = 2 800 m at 1:10 000, as the crow flies.
        static ZoneData Event()
        {
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Name = "Arena", Kind = ZoneKind.Arena, Points = Rect(0, 0, 20, 20) });
            data.StartPlaces.Add(new StartPlace { ControlId = 2, Location = P(20, 300), Number = "1", Name = "Bagheera", Classes = "D21 Elit · H21 Elit" });
            data.StartPlaces.Add(new StartPlace { ControlId = 3, Location = P(10, 450), Number = "2", Name = "Audi / Din Bil", Classes = "D21 · H50-1 · H50-2" });
            return data;
        }

        [TestMethod]
        public void ClassesAreMatched()
        {
            Assert.IsTrue(StartPlaces.ClassMatches("H50-1", "H50"));
            Assert.IsTrue(StartPlaces.ClassMatches("D21 Kort-2", "D21 Kort"));
            Assert.IsTrue(StartPlaces.ClassMatches("D Para-I", "Para-I"));
            Assert.IsTrue(StartPlaces.ClassMatches("d21", "D21"));
            Assert.IsFalse(StartPlaces.ClassMatches("D21 Elit", "D21"));
            Assert.IsFalse(StartPlaces.ClassMatches("H50 Kort-1", "H50"));
            Assert.IsFalse(StartPlaces.ClassMatches("H21", "H2"));
            CollectionAssert.AreEqual(new[] { "D21", "H50-1", "H50-2" }, StartPlaces.Entries("D21 · H50-1 · H50-2"));

            ZoneData data = Event();
            Assert.AreEqual(3, StartPlaces.StartOf(data, "H50").ControlId);
            Assert.AreEqual(2, StartPlaces.StartOf(data, "H21 Elit").ControlId);
            Assert.IsNull(StartPlaces.StartOf(data, "H21"));
        }

        [TestMethod]
        public void WalkFromTheArenaAndItsLimits()
        {
            ZoneData data = Event();
            StartPlace start1 = data.FindStartPlace(2);
            PointF[] route = StartPlaces.RouteFor(data, start1);
            CollectionAssert.AreEqual(new[] { P(20, 20), P(20, 300) }, route);   // the arena's nearest edge point

            StartWalk walk = StartPlaces.Walk(data, start1, 10000);
            Assert.AreEqual(2800, walk.Meters, 1e-3);
            Assert.AreEqual(12000, walk.MaxWeekMeters);
            Assert.AreEqual(3600, walk.MaxStageMeters.Value, 1e-9);   // 30 %
            Assert.IsFalse(walk.TooLong);
            Assert.AreEqual("2 800 m (högst 3 600 m per etapp)", StartPlaces.WalkText(walk).Replace('\u00a0', ' ').Replace('\u202f', ' '));

            // A bend makes it longer: (20,20) -> (220,20) -> (20,300).
            start1.Via.Add(P(220, 20));
            walk = StartPlaces.Walk(data, start1, 10000);
            Assert.AreEqual(2000 + 10 * System.Math.Sqrt(200 * 200 + 280 * 280), walk.Meters, 1e-2);
            Assert.IsTrue(walk.TooLong);
            StringAssert.Contains(StartPlaces.WalkText(walk), "för långt, mer än 30 % av veckans");

            // The other stages of the week.
            start1.Via.Clear();
            start1.OtherStagesMeters = 9500;
            Assert.IsTrue(StartPlaces.Walk(data, start1, 10000).WeekTooLong);

            Assert.AreEqual(7500, data.StartRules.MaxWeekFor("6b"));
            Assert.IsNull(data.StartRules.MaxWeekFor("9"));

            data.Zones.Clear();
            Assert.IsNull(StartPlaces.RouteFor(data, start1));
            StringAssert.Contains(StartPlaces.WalkText(StartPlaces.Walk(data, start1, 10000)), "ingen arena");
        }

        [TestMethod]
        public void WalksCanBeBentAndStraightened()
        {
            ZoneData data = Event();
            ZoneObjectRef walk = new ZoneObjectRef(ZoneObjectKind.StartRoute, 2);
            Assert.AreEqual(walk, data.FindObjectAt(P(20, 150), 1).Value);

            Assert.AreEqual(1, data.FindEdge(walk, P(20, 150), 1));
            Assert.IsTrue(data.InsertCorner(walk, 1, P(60, 150)));
            CollectionAssert.AreEqual(new[] { P(60, 150) }, data.FindStartPlace(2).Via);
            Assert.IsTrue(data.MoveCorner(walk, 1, P(70, 150)));
            Assert.IsFalse(data.MoveCorner(walk, 0, P(0, 0)));    // the ends follow the arena and the start
            Assert.IsFalse(data.MoveCorner(walk, 2, P(0, 0)));
            Assert.AreEqual(P(20, 20), data.GetPoints(walk)[0]);

            Assert.IsTrue(data.Remove(walk));
            Assert.AreEqual(0, data.FindStartPlace(2).Via.Count);
            Assert.AreEqual(1, data.StartPlaces.Count(t => t.ControlId == 2));   // the start place itself stays

            // Zones get corners by their edges too.
            ZoneObjectRef arena = new ZoneObjectRef(ZoneObjectKind.Zone, 1);
            Assert.AreEqual(4, data.FindEdge(arena, P(0, 10), 0.5F));   // the closing edge
            Assert.IsTrue(data.InsertCorner(arena, 4, P(-5, 10)));
            Assert.AreEqual(5, data.Zones[0].Points.Length);
        }

        [TestMethod]
        public void StartPlacesAreSavedAndLoaded()
        {
            ZoneData data = Event();
            data.FindStartPlace(2).Via.Add(P(60.5F, 150.25F));
            data.FindStartPlace(2).OtherStagesMeters = 4200;
            data.StartRules.MaxStagePercent = 25;

            StringBuilder sb = new StringBuilder();
            using (XmlWriter w = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = true }))
                ZoneXml.Write(w, data);
            ZoneData read;
            using (XmlReader r = XmlReader.Create(new StringReader(sb.ToString()))) {
                r.MoveToContent();
                read = ZoneXml.Read(r);
            }
            StartPlace t = read.FindStartPlace(2);
            Assert.AreEqual("1", t.Number);
            Assert.AreEqual("D21 Elit · H21 Elit", t.Classes);
            Assert.AreEqual(4200, t.OtherStagesMeters);
            Assert.AreEqual(P(20, 300), t.Location);
            CollectionAssert.AreEqual(new[] { P(60.5F, 150.25F) }, t.Via);
            Assert.IsTrue(read.StartRules.SameAs(data.StartRules));

            ZoneData clone = data.Clone();
            clone.FindStartPlace(2).Via.Clear();
            Assert.AreEqual(1, data.FindStartPlace(2).Via.Count);
        }

        [TestMethod]
        public void ORingenTemplates()
        {
            List<(string name, DifficultyLevel level)> classes = StartPlaces.ORingenClasses();
            Assert.AreEqual(classes.Count, classes.Select(c => c.name).Distinct().Count());
            // Exactly O-Ringen's list of classes.
            CollectionAssert.AreEquivalent(new[] { "D10", "H10", "D11", "H11", "D12", "D12 Kort", "H12", "H12 Kort", "D13", "H13", "D14", "D14 Kort", "H14", "H14 Kort", "D15", "H15", "D16", "D16 Kort", "H16", "H16 Kort", "D17-20 Kort", "H17-20 Kort", "D18", "D18 Elit", "H18", "H18 Elit", "D20", "D20 Elit", "H20", "H20 Elit", "D21", "D21 Elit", "D21 Kort", "D21 Lång", "D21 Motion", "H21", "H21 Elit", "H21 Kort", "H21 Lång", "H21 Motion", "D35", "D35 Kort", "D35 Motion", "H35", "H35 Kort", "H35 Motion", "D40", "D40 Kort", "H40", "H40 Kort", "D45", "D45 Kort", "D45 Motion", "H45", "H45 Kort", "H45 Motion", "D50", "D50 Kort", "H50", "H50 Kort", "D55", "D55 Kort", "D55 Motion", "H55", "H55 Kort", "H55 Motion", "D60", "D60 Kort", "H60", "H60 Kort", "D65", "D65 Kort", "D65 Motion", "H65", "H65 Kort", "H65 Motion", "D70", "D70 Kort", "H70", "H70 Kort", "D75", "D75 Motion", "H75", "H75 Motion", "D80", "H80", "D85", "H85", "D90", "H90", "D95", "H95", "Blå 2,5", "Blå 3,5", "Gul 10,0", "Gul 2,5", "Gul 3,5", "Gul 5,0", "Inskolning", "Orange 2,5", "Orange 3,3", "Orange 4,0", "Orange 5,0", "Orange 6,0", "Para-I", "Svart 5,0", "Svart 7,5", "Vit 2,5 / Prova på 2,5" }, classes.Select(c => c.name).ToArray());
            Assert.AreEqual(DifficultyLevel.White, classes.Single(c => c.name == "D10").level);
            Assert.AreEqual(DifficultyLevel.Black, classes.Single(c => c.name == "H21 Elit").level);
            Assert.IsTrue(classes.Any(c => c.name == "Vit 2,5 / Prova på 2,5"));

            // Every class has a start place, except none.
            ZoneData data = new ZoneData();
            for (int i = 0; i < 10; ++i)
                data.StartPlaces.Add(new StartPlace { ControlId = i + 1, Location = P(i * 10, 0) });
            data.StartPlaces[0].Number = "3";
            Assert.AreEqual(9, StartPlaces.ApplyORingenStarts(data));   // 1–4, 6a–6c, 7, 8; 5 has no start of its own
            Assert.AreEqual("", data.StartPlaces[9].Number);
            Assert.AreEqual("Chalmers", data.StartPlaces[0].Name);
            Assert.AreEqual("1", data.StartPlaces[1].Number);   // the others in order
            Assert.AreEqual("Bagheera", data.StartPlaces[1].Name);
            CollectionAssert.AreEqual(new[] { "", "1", "2", "3", "4", "5", "6", "6a", "6b", "6c", "7", "8" }, StartPlaces.NumberChoices(data));
            foreach ((string name, DifficultyLevel level) in classes)
                Assert.IsNotNull(StartPlaces.StartOf(data, name), name);
        }

        [TestMethod]
        public void CourseStartsAtItsClassesStartPlace()
        {
            ZoneData data = Event();
            data.Classes.Add(new ZoneClass { Id = 10, Name = "H21 Elit", CourseId = 7, Level = DifficultyLevel.Black });
            data.RadioRules.LiquidEveryKm = 0;
            CheckCourse course = new CheckCourse { CourseId = 7, Name = "Elit" };
            course.Controls.Add(new CheckControl { Label = "Start", Kind = CheckControlKind.Start, Location = P(20, 300), ControlId = 2 });
            course.Controls.Add(new CheckControl { Label = "Mål", Kind = CheckControlKind.Finish, Location = P(20, 310) });
            course.Legs.Add((0, 1));
            List<string> StartProblems() => ZoneValidation.Check(data, course, 10000).Where(t => t.Contains("ska starta")).ToList();
            Assert.AreEqual(0, StartProblems().Count);

            course.Controls[0].ControlId = 3;   // at start 2
            CollectionAssert.AreEqual(new[] { "H21 Elit ska starta vid Start 1 Bagheera, men banan startar vid Start 2 Audi / Din Bil." }, StartProblems());
            StringAssert.Contains(ZoneValidation.Report(data, new[] { course }, 10000), "\u2713 Start 1 Bagheera:");
        }

        [TestMethod]
        public void SyncFollowsPurplePenStartsAndMovesOldData()
        {
            ZoneData data = Event();
            // An old start place on a corridor start, 20 m from PurplePen start 7.
            data.Terminals.Add(new CorridorTerminal { Id = 9, Location = P(302, 0), StartNumber = "3", Name = "Chalmers", StartClasses = "D15", Via = { P(100, 50) } });
            Assert.IsTrue(data.Terminals[0].HasOldStartPlace);

            // PurplePen has start 2 (moved), start 7 (new); start 3 is gone.
            bool changed = StartPlaces.Sync(data, new[] { (2, P(25, 300)), (7, P(300, 0)) }, 5);
            Assert.IsTrue(changed);
            CollectionAssert.AreEqual(new[] { 2, 7 }, data.StartPlaces.Select(s => s.ControlId).ToArray());
            Assert.AreEqual(P(25, 300), data.FindStartPlace(2).Location);
            StartPlace moved = data.FindStartPlace(7);
            Assert.AreEqual("3", moved.Number);
            Assert.AreEqual("Chalmers", moved.Name);
            Assert.AreEqual("D15", moved.Classes);
            Assert.AreEqual(1, moved.Via.Count);
            Assert.IsFalse(data.Terminals[0].HasOldStartPlace);

            Assert.IsFalse(StartPlaces.Sync(data, new[] { (2, P(25, 300)), (7, P(300, 0)) }, 5));   // nothing new
            StartPlaces.UpdateLocations(data, new[] { (7, P(310, 0)) });
            Assert.AreEqual(P(310, 0), data.FindStartPlace(7).Location);
            Assert.AreEqual(7, StartPlaces.At(data, P(311, 1), 5).ControlId);
        }

        [TestMethod]
        public void WalksAreDrawnWithLabels()
        {
            ZoneData data = Event();
            List<ZoneDrawingLine> lines = ZoneDrawing.Create(data);
            Assert.AreEqual(2, lines.Count(l => l.Color == ZoneDrawing.StartWalkColor && l.Dashed));
            List<ZoneDrawingLabel> labels = ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings());
            ZoneDrawingLabel label = labels.Single(l => l.Text.StartsWith("Start 1"));
            StringAssert.Contains(label.Text, "Bagheera \u00b7 2");
            Assert.AreEqual(ZoneDrawing.StartWalkColor, label.Color);

            data.FindStartPlace(3).Location = P(10, 700);   // 6 800 m: far more than 30 % of 10 000 m
            label = ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings()).Single(l => l.Text.StartsWith("Start 2"));
            Assert.AreEqual(ZoneDrawing.WarningColor, label.Color);

            Assert.AreEqual(0, ZoneDrawing.Create(data, new ZoneDrawingOptions { ShowStartWalks = false }).Count(l => l.Color == ZoneDrawing.StartWalkColor));
        }
    }
}
