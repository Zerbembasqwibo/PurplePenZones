using System.Drawing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZoneInfoTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        static ZoneData Sample()
        {
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Kind = ZoneKind.GameRefugeTapedContinuous, TapeType = "blå/gul", Points = Rect(40, 40, 60, 60) });
            data.Zones.Add(new Zone { Id = 2, Kind = ZoneKind.Parking, ParkingLayout = ParkingLayout.LineParallel, Name = "Vägkant", Points = new[] { P(0, 0), P(12, 0) } });
            data.Terminals.Add(new CorridorTerminal { Id = 3, Location = P(10, 50), Name = "Start A" });
            data.Terminals.Add(new CorridorTerminal { Id = 4, IsFinish = true, Location = P(90, 50) });
            data.Corridors.Add(new Corridor { Id = 5, Name = "Gul 1", Level = DifficultyLevel.Yellow, Points = Rect(0, 0, 100, 100), StartIds = { 3 }, FinishIds = { 4 } });
            return data;
        }

        [TestMethod]
        public void Formatting()
        {
            Assert.AreEqual("850 m", ZoneInfo.FormatMeters(849.6));
            Assert.AreEqual("2 350 m", ZoneInfo.FormatMeters(2347));
            Assert.AreEqual("400 m²", ZoneInfo.FormatArea(400));
            Assert.AreEqual("2,4 ha", ZoneInfo.FormatArea(24000));
        }

        [TestMethod]
        public void Names()
        {
            ZoneData data = Sample();
            Assert.AreEqual("Viltzon, snitslad hela vägen runt", ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Zone, 1)));
            Assert.AreEqual("Vägkant", ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Zone, 2)));
            Assert.AreEqual("Gul 1", ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Corridor, 5)));
            Assert.AreEqual("Start A", ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Terminal, 3)));
            Assert.AreEqual("Mål 4", ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Terminal, 4)));
        }

        [TestMethod]
        public void DescribeZoneAndParking()
        {
            ZoneData data = Sample();
            Assert.IsTrue(ZoneInfo.Describe(data, new ZoneObjectRef(ZoneObjectKind.Zone, 1), 10000, new ParkingSettings(), out string title, out string text));
            StringAssert.Contains(text, "Yta: 4,0 ha");          // 200 m x 200 m
            StringAssert.Contains(text, "Omkrets: 800 m");
            StringAssert.Contains(text, "Snitsel: blå/gul");

            Assert.IsTrue(ZoneInfo.Describe(data, new ZoneObjectRef(ZoneObjectKind.Zone, 2), 10000, new ParkingSettings(), out title, out text));
            StringAssert.Contains(text, "Längd: 120 m");
            StringAssert.Contains(text, "Uppskattat antal bilar: 20");
        }

        [TestMethod]
        public void DescribeCorridorGivesRouteLengths()
        {
            ZoneData data = Sample();
            Assert.IsTrue(ZoneInfo.Describe(data, new ZoneObjectRef(ZoneObjectKind.Corridor, 5), 10000, new ParkingSettings(), out string title, out string text));
            Assert.AreEqual("Gul 1", title);
            // Around the zone: 2 * sqrt(30² + 10²) + 20 mm = 83.25 mm = 832 m at 1:10 000.
            StringAssert.Contains(text, "Start A → Mål 4: 830 m");
        }

        [TestMethod]
        public void DescribeTerminalAndMissing()
        {
            ZoneData data = Sample();
            Assert.IsTrue(ZoneInfo.Describe(data, new ZoneObjectRef(ZoneObjectKind.Terminal, 4), 10000, new ParkingSettings(), out _, out string text));
            StringAssert.Contains(text, "Används av: Gul 1");
            Assert.IsFalse(ZoneInfo.Describe(data, new ZoneObjectRef(ZoneObjectKind.Zone, 99), 10000, new ParkingSettings(), out _, out _));
        }

        [TestMethod]
        public void ViewSettingsBecomeDrawingOptions()
        {
            try {
                ZoneViewSettings.ShowShortestRoutes = false;
                ZoneViewSettings.HiddenLevels.Add(DifficultyLevel.Red);
                ZoneDrawingOptions options = ZoneViewSettings.CreateDrawingOptions();
                Assert.IsFalse(options.ShowShortestRoutes);
                Assert.IsTrue(options.HiddenLevels.Contains(DifficultyLevel.Red));
            }
            finally {
                ZoneViewSettings.ShowShortestRoutes = true;
                ZoneViewSettings.HiddenLevels.Clear();
            }
        }
    }
}
