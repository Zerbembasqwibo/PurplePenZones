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
    public class RoundFTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        static ZoneData WithFacilities()
        {
            ZoneData data = new ZoneData();
            data.Facilities.Add(new Facility { Id = 1, Kind = FacilityKind.Liquids, Location = P(10, 10), Name = "Vätska 1" });
            data.Facilities.Add(new Facility { Id = 2, Kind = FacilityKind.FirstAid, Location = P(50, 10) });
            return data;
        }

        [TestMethod]
        public void FacilitiesAreSavedAndLoaded()
        {
            ZoneData data = WithFacilities();
            Assert.IsFalse(data.IsEmpty);
            Assert.AreEqual(3, data.NextId());
            StringBuilder sb = new StringBuilder();
            using (XmlWriter w = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = true }))
                ZoneXml.Write(w, data);
            ZoneData read;
            using (XmlReader r = XmlReader.Create(new StringReader(sb.ToString()))) {
                r.MoveToContent();
                read = ZoneXml.Read(r);
            }
            Assert.AreEqual(2, read.Facilities.Count);
            Assert.AreEqual(FacilityKind.Liquids, read.Facilities[0].Kind);
            Assert.AreEqual("Vätska 1", read.Facilities[0].Name);
            Assert.AreEqual(P(50, 10), read.Facilities[1].Location);
            Assert.AreEqual(FacilityKind.FirstAid, read.Facilities[1].Kind);
            foreach (FacilityKind k in ZoneInfo.FacilityKinds)
                Assert.AreEqual(k, Facility.ParseFileText(Facility.FileText(k)));
        }

        [TestMethod]
        public void FacilitiesCanBeFoundMovedAndRemoved()
        {
            ZoneData data = WithFacilities();
            ZoneObjectRef? hit = data.FindObjectAt(P(11, 11), 0.1F);   // inside the ring, though the tolerance is small
            Assert.AreEqual(new ZoneObjectRef(ZoneObjectKind.Facility, 1), hit.Value);
            Assert.IsNull(data.FindObjectAt(P(11, 11), 0.1F, includeFacilities: false));

            Assert.IsTrue(data.MoveCorner(hit.Value, 0, P(20, 20)));
            Assert.AreEqual(P(20, 20), data.GetPoints(hit.Value)[0]);
            Assert.AreEqual("Vätska 1", ZoneInfo.ObjectName(data, hit.Value));
            Assert.AreEqual("Sjukvård", ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Facility, 2)));
            Assert.IsTrue(ZoneInfo.Describe(data, hit.Value, 10000, new ParkingSettings(), out string title, out string text));
            StringAssert.Contains(text, "Funktionsplats: vätska");

            Assert.IsTrue(data.Remove(hit.Value));
            Assert.AreEqual(1, data.Facilities.Count);
            ZoneData clone = data.Clone();
            clone.Facilities[0].Name = "x";
            Assert.AreEqual("", data.Facilities[0].Name);
        }

        [TestMethod]
        public void FacilitiesAreDrawnOnlyWhenShown()
        {
            ZoneData data = WithFacilities();
            Assert.AreEqual(0, ZoneDrawing.Create(data).Count);   // hidden from the start
            Assert.AreEqual(0, ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings()).Count);

            ZoneDrawingOptions show = new ZoneDrawingOptions { ShowFacilities = true };
            List<ZoneDrawingLine> lines = ZoneDrawing.Create(data, show);
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual(ZoneDrawing.FacilityColor(FacilityKind.Liquids), lines[0].Color);

            List<ZoneDrawingLabel> labels = ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings(), show);
            CollectionAssert.AreEqual(new[] { "V", "Vätska 1", "+" }, labels.Select(l => l.Text).ToArray());
            Assert.AreEqual(P(10, 10), labels[0].Center);
            Assert.IsTrue(labels[1].Center.X > 10 + ZoneDrawing.FacilityRadius);   // the name beside the ring
        }

        [TestMethod]
        public void LayerOrderAndTextOutline()
        {
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Kind = ZoneKind.Arena, Points = Rect(0, 0, 10, 10) });
            data.Corridors.Add(new Corridor { Id = 2, Level = DifficultyLevel.Orange, Points = Rect(0, 0, 20, 20) });
            uint arena = ZoneDrawing.ZoneColor(ZoneKind.Arena);
            uint orange = DifficultyLevelInfo.EdgeColor(DifficultyLevel.Orange);

            List<ZoneDrawingLine> normal = ZoneDrawing.Create(data);
            Assert.IsTrue(normal.FindIndex(l => l.Color == arena) < normal.FindIndex(l => l.Color == orange));   // corridors on top
            List<ZoneDrawingLine> zonesOnTop = ZoneDrawing.Create(data, new ZoneDrawingOptions { ZonesOnTop = true });
            Assert.IsTrue(zonesOnTop.FindIndex(l => l.Color == orange) < zonesOnTop.FindIndex(l => l.Color == arena));

            Assert.IsTrue(ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings()).All(l => l.HaloWidth == ZoneLabels.HaloWidth));
            Assert.IsTrue(ZoneLabels.HaloWidth <= 0.2F);   // thin, so it covers little
            Assert.IsTrue(ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings(), new ZoneDrawingOptions { TextOutline = false }).All(l => l.HaloWidth == 0));
        }

        [TestMethod]
        public void OnlyCoursesHidesEverythingAndBringsItBack()
        {
            try {
                ZoneViewSettings.ShowFacilities = true;
                ZoneViewSettings.ShowNames = false;
                ZoneViewSettings.SetOnlyCourses(true);
                Assert.IsTrue(ZoneViewSettings.OnlyCourses);
                ZoneDrawingOptions o = ZoneViewSettings.CreateDrawingOptions();
                Assert.IsFalse(o.ShowZones || o.ShowCorridors || o.ShowShortestRoutes || o.ShowNames || o.ShowWarnings || o.ShowFacilities);

                ZoneViewSettings.SetOnlyCourses(false);
                Assert.IsFalse(ZoneViewSettings.OnlyCourses);
                Assert.IsTrue(ZoneViewSettings.ShowZones && ZoneViewSettings.ShowCorridors && ZoneViewSettings.ShowFacilities);
                Assert.IsFalse(ZoneViewSettings.ShowNames);   // as it was before
            }
            finally {
                ZoneViewSettings.SetOnlyCourses(false);
                ZoneViewSettings.ShowFacilities = false;
                ZoneViewSettings.ShowNames = true;
            }
        }
    }
}
