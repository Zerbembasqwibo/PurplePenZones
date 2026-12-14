using System;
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
    public class ZoneDataTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Square(float size) => new[] { P(0, 0), P(size, 0), P(size, size), P(0, size) };

        [TestMethod]
        public void PrintingRulesForGameRefuges()
        {
            Assert.IsFalse(ZoneKindInfo.IsPrintedOnCompetitionMap(ZoneKind.GameRefugeUnmarked));
            Assert.IsTrue(ZoneKindInfo.IsPrintedOnCompetitionMap(ZoneKind.GameRefugeOnMap));
            Assert.AreEqual(OutOfBoundsBoundary.None, ZoneKindInfo.PrintedBoundary(ZoneKind.GameRefugeOnMap));
            Assert.AreEqual(OutOfBoundsBoundary.Solid, ZoneKindInfo.PrintedBoundary(ZoneKind.GameRefugeTapedContinuous));
            Assert.AreEqual(OutOfBoundsBoundary.Dashed, ZoneKindInfo.PrintedBoundary(ZoneKind.GameRefugeTapedIntermittent));
            Assert.IsFalse(ZoneKindInfo.IsPrintedOnCompetitionMap(ZoneKind.Parking));
            Assert.IsFalse(ZoneKindInfo.IsPrintedOnCompetitionMap(ZoneKind.AvoidControls));
            Assert.IsTrue(ZoneKindInfo.BlocksCourses(ZoneKind.GameRefugeUnmarked));
            Assert.IsFalse(ZoneKindInfo.IsOutOfBounds(ZoneKind.GameRefugeUnmarked));
        }

        [TestMethod]
        public void HatchSlotsAreDistinct()
        {
            var slots = DifficultyLevelInfo.AllLevels.Select(DifficultyLevelInfo.HatchSlot).ToList();
            Assert.AreEqual(DifficultyLevelInfo.HatchSlotCount, slots.Distinct().Count());
            Assert.IsTrue(slots.All(s => s >= 0 && s < DifficultyLevelInfo.HatchSlotCount));
        }

        [TestMethod]
        public void ParkingEstimates()
        {
            ParkingSettings settings = new ParkingSettings();
            // 10 mm at 1:10 000 is 100 m.
            Zone area = new Zone { Kind = ZoneKind.Parking, ParkingLayout = ParkingLayout.Area, Points = Square(10) };
            Assert.AreEqual(400, ParkingEstimate.EstimateCars(area, 10000, settings));   // 10 000 m² / 25

            Zone parallel = new Zone { Kind = ZoneKind.Parking, ParkingLayout = ParkingLayout.LineParallel, Points = new[] { P(0, 0), P(6, 0), P(6, 4) } };
            Assert.AreEqual(16, ParkingEstimate.EstimateCars(parallel, 10000, settings));   // 100 m / 6

            Zone perpendicular = new Zone { Kind = ZoneKind.Parking, ParkingLayout = ParkingLayout.LinePerpendicular, Points = new[] { P(0, 0), P(10, 0) } };
            Assert.AreEqual(40, ParkingEstimate.EstimateCars(perpendicular, 10000, settings));   // 100 m / 2.5

            Zone arena = new Zone { Kind = ZoneKind.Arena, Points = Square(10) };
            Assert.AreEqual(0, ParkingEstimate.EstimateCars(arena, 10000, settings));
        }

        [TestMethod]
        public void TapeListAddsZoneBoundariesAndManualItems()
        {
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Kind = ZoneKind.GameRefugeTapedContinuous, TapeType = "blå/gul", Points = Square(10) });
            data.Zones.Add(new Zone { Id = 2, Kind = ZoneKind.GameRefugeOnMap, TapeType = "blå/gul", Points = Square(10) });   // not taped
            var manual = new[] {
                new ManualTapeItem { Description = "Spurtfålla", TapeType = "röd/vit", Meters = 120 },
                new ManualTapeItem { Description = "Extra", TapeType = "blå/gul", Meters = 50 },
            };
            var lines = TapeList.Compute(data, 10000, manual);
            Assert.AreEqual(2, lines.Count);
            TapeListLine blueYellow = lines.Single(l => l.TapeType == "blå/gul");
            Assert.AreEqual(400, blueYellow.MetersFromZones, 1e-6);
            Assert.AreEqual(450, blueYellow.TotalMeters, 1e-6);
            Assert.AreEqual(120, lines.Single(l => l.TapeType == "röd/vit").TotalMeters, 1e-6);
        }

        static ZoneData SampleData()
        {
            ZoneData data = new ZoneData();
            data.Terminals.Add(new CorridorTerminal { Id = 1, Location = P(1.5f, 2.25f), ControlPointId = 7, Name = "S1" });
            data.Terminals.Add(new CorridorTerminal { Id = 2, IsFinish = true, Location = P(80, 90) });
            data.Zones.Add(new Zone { Id = 3, Kind = ZoneKind.GameRefugeTapedIntermittent, Name = "Viltzon norr", TapeType = "blå/gul", Comment = "Kontakt: jaktlaget", Points = Square(10) });
            data.Zones.Add(new Zone { Id = 4, Kind = ZoneKind.Parking, ParkingLayout = ParkingLayout.LinePerpendicular, Points = new[] { P(0, 0), P(10, 0) } });
            data.Corridors.Add(new Corridor { Id = 5, Name = "Orange 1", Level = DifficultyLevel.Orange, Points = Square(100), StartIds = { 1 }, FinishIds = { 2 }, Hidden = true });
            return data;
        }

        static string WriteToString(ZoneData data)
        {
            StringBuilder sb = new StringBuilder();
            using (XmlWriter writer = XmlWriter.Create(sb, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true }))
                ZoneXml.Write(writer, data);
            return sb.ToString();
        }

        static ZoneData ReadFromString(string xml)
        {
            using (XmlReader reader = XmlReader.Create(new StringReader(xml))) {
                reader.MoveToContent();
                return ZoneXml.Read(reader);
            }
        }

        [TestMethod]
        public void XmlRoundTrip()
        {
            ZoneData data = ReadFromString(WriteToString(SampleData()));

            Assert.AreEqual(2, data.Terminals.Count);
            Assert.AreEqual(7, data.Terminals[0].ControlPointId);
            Assert.AreEqual(P(1.5f, 2.25f), data.Terminals[0].Location);
            Assert.IsTrue(data.Terminals[1].IsFinish);

            Assert.AreEqual(2, data.Zones.Count);
            Zone z = data.Zones[0];
            Assert.AreEqual(ZoneKind.GameRefugeTapedIntermittent, z.Kind);
            Assert.AreEqual("Viltzon norr", z.Name);
            Assert.AreEqual("blå/gul", z.TapeType);
            Assert.AreEqual("Kontakt: jaktlaget", z.Comment);
            CollectionAssert.AreEqual(Square(10), z.Points);
            Assert.AreEqual(ParkingLayout.LinePerpendicular, data.Zones[1].ParkingLayout);
            Assert.IsTrue(data.Zones[1].IsLine);

            Corridor c = data.Corridors.Single();
            Assert.AreEqual(DifficultyLevel.Orange, c.Level);
            Assert.AreEqual("Orange 1", c.Name);
            Assert.IsTrue(c.Hidden);
            CollectionAssert.AreEqual(new[] { 1 }, c.StartIds);
            CollectionAssert.AreEqual(new[] { 2 }, c.FinishIds);
        }

        [TestMethod]
        public void EmptyDataWritesNothing()
        {
            Assert.AreEqual("", WriteToString(new ZoneData()));
        }

        [TestMethod]
        public void UnknownKindsAndElementsAreSkipped()
        {
            string xml =
                "<zones-and-corridors version='2'>" +
                "  <zone id='1' kind='something-new'><location x='0' y='0'/></zone>" +
                "  <zone id='2' kind='arena'><location x='0' y='0'/><future-thing a='b'><x/></future-thing><location x='1' y='0'/><location x='1' y='1'/></zone>" +
                "  <corridor id='3' level='purple-ish'><location x='0' y='0'/></corridor>" +
                "  <new-element><child/></new-element>" +
                "</zones-and-corridors>";
            ZoneData data = ReadFromString(xml);
            Assert.AreEqual(1, data.Zones.Count);
            Assert.AreEqual(ZoneKind.Arena, data.Zones[0].Kind);
            Assert.AreEqual(3, data.Zones[0].Points.Length);
            Assert.AreEqual(0, data.Corridors.Count);
        }

        [TestMethod]
        public void ReaderIsLeftAfterTheElement()
        {
            string xml = "<root><zones-and-corridors version='1'><zone id='1' kind='arena'/></zones-and-corridors><after/></root>";
            using (XmlReader reader = XmlReader.Create(new StringReader(xml))) {
                reader.MoveToContent();
                reader.Read();
                ZoneXml.Read(reader);
                reader.MoveToContent();
                Assert.AreEqual("after", reader.Name);
            }
        }

        [TestMethod]
        public void CloneIsDeep()
        {
            ZoneData data = SampleData();
            ZoneData copy = data.Clone();
            copy.Zones[0].Points[0] = P(99, 99);
            copy.Corridors[0].StartIds.Add(42);
            Assert.AreEqual(P(0, 0), data.Zones[0].Points[0]);
            Assert.AreEqual(1, data.Corridors[0].StartIds.Count);
            Assert.AreEqual(6, data.NextId());
        }
    }
}
