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
    public class CourseLengthsTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        static ZoneClass Class(int id, string name, int courseId = 0, DifficultyLevel level = DifficultyLevel.Black)
            => new ZoneClass { Id = id, Name = name, CourseId = courseId, Level = level };

        [TestMethod]
        public void ClassNamesAreParsed()
        {
            Assert.IsTrue(CourseLengths.TryParseClass("H21", out Sex sex, out int age));
            Assert.AreEqual(Sex.Men, sex); Assert.AreEqual(21, age);
            Assert.IsTrue(CourseLengths.TryParseClass("d45", out sex, out age));
            Assert.AreEqual(Sex.Women, sex); Assert.AreEqual(45, age);
            Assert.IsTrue(CourseLengths.TryParseClass("H21K", out _, out age));
            Assert.AreEqual(21, age);
            Assert.IsTrue(CourseLengths.TryParseClass("W 35", out sex, out age));
            Assert.AreEqual(Sex.Women, sex);
            Assert.IsFalse(CourseLengths.TryParseClass("Öppen 3", out _, out _));
            Assert.IsFalse(CourseLengths.TryParseClass("Inskolning", out _, out _));
            Assert.IsFalse(CourseLengths.TryParseClass("H123", out _, out _));
        }

        [TestMethod]
        public void MiddleDistanceFromDefaultTable()
        {
            KmTimeTable table = CourseLengths.TableFor(new KmTimeSettings());
            ClassLength h21 = CourseLengths.For(Class(1, "H21"), table, RaceDistance.Middle);
            Assert.AreEqual(5.90, h21.KmTime.Value, 1e-9);
            Assert.AreEqual(33, h21.WinningTime.Value, 1e-9);
            Assert.AreEqual(33 / 5.90, h21.TargetKm.Value, 1e-9);   // 5,6 km
            Assert.IsFalse(h21.IsOwnTarget);

            ClassLength h12 = CourseLengths.For(Class(2, "H12"), table, RaceDistance.Middle);
            Assert.IsNull(h12.KmTime);
            Assert.IsNull(h12.TargetKm);
        }

        [TestMethod]
        public void KmTimeOfOneClassScalesAll()
        {
            KmTimeSettings settings = new KmTimeSettings { ReferenceClass = "D45", ReferenceKmTime = 9.76 * 1.1 };
            KmTimeTable table = CourseLengths.TableFor(settings);
            Assert.AreEqual(5.90 * 1.1, table.KmTime(Sex.Men, 21).Value, 1e-9);
            ClassLength h21 = CourseLengths.For(Class(1, "H21"), table, RaceDistance.Middle);
            Assert.AreEqual(33 / (5.90 * 1.1), h21.TargetKm.Value, 1e-9);
        }

        [TestMethod]
        public void LongDistanceKeepsWinningTime()
        {
            // At the table's own terrain the long course length is the table's.
            ClassLength atBase = CourseLengths.For(Class(1, "H21"), CourseLengths.TableFor(new KmTimeSettings { Distance = RaceDistance.Long }), RaceDistance.Long);
            Assert.AreEqual(10.0, atBase.TargetKm.Value, 1e-9);
            Assert.AreEqual(59.0, atBase.WinningTime.Value, 1e-9);

            // 25 % slower terrain: same winning time, shorter course.
            KmTimeTable slow = CourseLengths.TableFor(new KmTimeSettings { ReferenceKmTime = 5.90 * 1.25, Distance = RaceDistance.Long });
            ClassLength h21 = CourseLengths.For(Class(1, "H21"), slow, RaceDistance.Long);
            Assert.AreEqual(8.0, h21.TargetKm.Value, 1e-9);
            Assert.AreEqual(59.0, h21.WinningTime.Value, 1e-9);
        }

        [TestMethod]
        public void OwnTargetWins()
        {
            KmTimeTable table = CourseLengths.TableFor(new KmTimeSettings());
            ZoneClass open = Class(1, "Öppen 3");
            open.TargetKm = 3.5;
            ClassLength length = CourseLengths.For(open, table, RaceDistance.Middle);
            Assert.AreEqual(3.5, length.TargetKm.Value);
            Assert.IsTrue(length.IsOwnTarget);
            Assert.IsNull(length.WinningTime);

            ZoneClass h21 = Class(2, "H21");
            h21.TargetKm = 6.0;
            ClassLength l2 = CourseLengths.For(h21, table, RaceDistance.Middle);
            Assert.AreEqual(6.0, l2.TargetKm.Value);
            Assert.AreEqual(6.0 * 5.90, l2.WinningTime.Value, 1e-9);
        }

        [TestMethod]
        public void RangesPerCourseAndLevel()
        {
            ZoneData data = new ZoneData();
            data.Classes.Add(Class(1, "H21", 7));
            data.Classes.Add(Class(2, "H35", 7));
            data.Classes.Add(Class(3, "H12", 7, DifficultyLevel.Yellow));
            var range = CourseLengths.TargetRangeOfCourse(data, 7).Value;
            Assert.AreEqual(33 / 6.58, range.min, 1e-9);
            Assert.AreEqual(33 / 5.90, range.max, 1e-9);
            Assert.AreEqual("5,0–5,6 km", CourseLengths.FormatRange(range));
            Assert.IsNull(CourseLengths.TargetRangeOfCourse(data, 8));
            Assert.IsNull(CourseLengths.TargetRangeOfCourse(data, 0));
            Assert.IsNull(CourseLengths.TargetRangeOfLevel(data, DifficultyLevel.Yellow));
            Assert.IsNotNull(CourseLengths.TargetRangeOfLevel(data, DifficultyLevel.Black));
        }

        [TestMethod]
        public void ParsingAndFormatting()
        {
            Assert.IsTrue(CourseLengths.TryParseKmTime("6:24", out double t)); Assert.AreEqual(6.4, t, 1e-9);
            Assert.IsTrue(CourseLengths.TryParseKmTime("6,4", out t)); Assert.AreEqual(6.4, t, 1e-9);
            Assert.IsTrue(CourseLengths.TryParseKmTime(" 6.40 ", out t)); Assert.AreEqual(6.4, t, 1e-9);
            Assert.IsFalse(CourseLengths.TryParseKmTime("6:75", out _));
            Assert.IsFalse(CourseLengths.TryParseKmTime("", out _));
            Assert.IsFalse(CourseLengths.TryParseKmTime("snabbt", out _));
            Assert.IsFalse(CourseLengths.TryParseKmTime("0", out _));

            Assert.IsTrue(CourseLengths.TryParseKm("", out double? km)); Assert.IsNull(km);
            Assert.IsTrue(CourseLengths.TryParseKm("3,5 km", out km)); Assert.AreEqual(3.5, km);
            Assert.IsFalse(CourseLengths.TryParseKm("x", out _));

            Assert.AreEqual("6,40", CourseLengths.FormatKmTime(6.4));
            Assert.AreEqual("33 min", CourseLengths.FormatMinutes(32.6));
            Assert.AreEqual("5,6 km", CourseLengths.FormatKm(5.593));
            Assert.AreEqual("+8 %", CourseLengths.FormatPercent(0.08));
            Assert.AreEqual("−10 %", CourseLengths.FormatPercent(-0.1));
        }

        [TestMethod]
        public void DeviationAndCompareText()
        {
            Assert.AreEqual(0.0, CourseLengths.Deviation(4.7, (4.5, 4.8)).Value, 1e-9);
            Assert.AreEqual(0.4 / 4.8, CourseLengths.Deviation(5.2, (4.5, 4.8)).Value, 1e-9);
            Assert.AreEqual(-0.5 / 4.5, CourseLengths.Deviation(4.0, (4.5, 4.8)).Value, 1e-9);
            Assert.IsNull(CourseLengths.Deviation(null, (4.5, 4.8)));
            Assert.IsNull(CourseLengths.Deviation(5.0, null));

            Assert.AreEqual("5,2 km, riktlängd 4,5–4,8 km (+8 %)", CourseLengths.CompareText(5.2, (4.5, 4.8)));
            Assert.AreEqual("4,7 km, riktlängd 4,5–4,8 km", CourseLengths.CompareText(4.7, (4.5, 4.8)));
            Assert.AreEqual("4,7 km", CourseLengths.CompareText(4.7, null));
            Assert.AreEqual("", CourseLengths.CompareText(null, null));
        }

        [TestMethod]
        public void KmTimeAndOwnTargetAreSavedAndLoaded()
        {
            ZoneData data = new ZoneData();
            Assert.IsTrue(data.IsEmpty);
            data.KmTime = new KmTimeSettings { ReferenceClass = "D21", ReferenceKmTime = 8.1, Distance = RaceDistance.Long };
            Assert.IsFalse(data.IsEmpty);   // a km-time alone is worth saving
            data.Classes.Add(new ZoneClass { Id = 1, Name = "Öppen 3", Level = DifficultyLevel.Orange, TargetKm = 3.5 });

            ZoneData read = RoundTrip(data);
            Assert.AreEqual("D21", read.KmTime.ReferenceClass);
            Assert.AreEqual(8.1, read.KmTime.ReferenceKmTime, 1e-9);
            Assert.AreEqual(RaceDistance.Long, read.KmTime.Distance);
            Assert.AreEqual(3.5, read.Classes.Single().TargetKm);

            ZoneData clone = data.Clone();
            clone.KmTime.ReferenceKmTime = 7;
            Assert.AreEqual(8.1, data.KmTime.ReferenceKmTime, 1e-9);   // a real copy

            // Default settings aren't written, so files look as before.
            ZoneData plain = new ZoneData();
            plain.Classes.Add(new ZoneClass { Id = 1, Name = "H21", Level = DifficultyLevel.Black });
            Assert.IsFalse(Write(plain).Contains("km-time") || Write(plain).Contains("target-km"));
            Assert.IsTrue(RoundTrip(plain).KmTime.IsDefault);
        }

        static string Write(ZoneData data)
        {
            StringBuilder sb = new StringBuilder();
            using (XmlWriter w = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = true }))
                ZoneXml.Write(w, data);
            return sb.ToString();
        }

        static ZoneData RoundTrip(ZoneData data)
        {
            using (XmlReader r = XmlReader.Create(new StringReader(Write(data)))) {
                r.MoveToContent();
                return ZoneXml.Read(r);
            }
        }

        // ---- Use in the check of courses, the corridor's information and the map ----

        static ZoneData Corridor()
        {
            // 1:10 000, so 1 mm on the map is 10 m. Start and finish 400 mm apart = 4 km.
            ZoneData data = new ZoneData();
            data.Terminals.Add(new CorridorTerminal { Id = 1, Location = P(10, 50) });
            data.Terminals.Add(new CorridorTerminal { Id = 2, IsFinish = true, Location = P(410, 50) });
            data.Corridors.Add(new Corridor { Id = 3, Name = "Svart 1", Level = DifficultyLevel.Black, Points = Rect(0, 0, 420, 100), StartIds = { 1 }, FinishIds = { 2 } });
            data.Classes.Add(Class(4, "H21", 7));
            data.RadioRules.LiquidEveryKm = 0;   // these tests are about lengths only
            return data;
        }

        static CheckCourse Course(double? km)
        {
            CheckCourse course = new CheckCourse { CourseId = 7, Name = "Bana 7", LengthKm = km };
            course.Controls.Add(new CheckControl { Label = "Start", Location = P(10, 50) });
            course.Controls.Add(new CheckControl { Label = "Mål", Location = P(410, 50) });
            course.Legs.Add((0, 1));
            return course;
        }

        [TestMethod]
        public void CheckReportsCourseLengthOutsideTarget()
        {
            ZoneData data = Corridor();   // H21 middle: 5,6 km
            Assert.AreEqual(0, ZoneValidation.Check(data, Course(5.9), 10000).Count);   // +5 %, within 10 %
            List<string> problems = ZoneValidation.Check(data, Course(6.5), 10000);
            CollectionAssert.AreEqual(new[] { "Banan är 6,5 km, riktlängden är 5,6 km (+16 %)." }, problems);
            Assert.AreEqual(1, ZoneValidation.Check(data, Course(4.5), 10000).Count);

            string report = ZoneValidation.Report(data, new[] { Course(5.9) }, 10000);
            StringAssert.Contains(report, "Bana 7 (Svart) – 5,9 km, riktlängd 5,6 km (+5 %)");
        }

        [TestMethod]
        public void CheckReportsCorridorLongerThanTarget()
        {
            ZoneData data = Corridor();
            data.Classes[0].TargetKm = 3.0;   // the corridor's shortest way is 4 km
            List<string> problems = ZoneValidation.Check(data, Course(null), 10000);
            CollectionAssert.AreEqual(new[] { "Stråkets kortaste väg från start till mål är 4,0 km, längre än riktlängden 3,0 km." }, problems);
            Assert.AreEqual(0, ZoneValidation.Check(data, Course(null), 0).Count);   // no scale, no check
        }

        [TestMethod]
        public void CorridorInfoAndMapLabelShowTarget()
        {
            ZoneData data = Corridor();
            Assert.IsTrue(ZoneInfo.Describe(data, new ZoneObjectRef(ZoneObjectKind.Corridor, 3), 10000, new ParkingSettings(), out _, out string text));
            StringAssert.Contains(text, "Riktlängd för klasser i svart: 5,6 km");

            List<ZoneDrawingLabel> labels = ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings());
            CollectionAssert.AreEqual(new[] { "Svart 1", "kortast 4,0 km \u00b7 rikt 5,6 km" }, labels.Select(l => l.Text).ToArray());
            Assert.AreEqual(ZoneDrawing.ReadableTextColor(DifficultyLevelInfo.EdgeColor(DifficultyLevel.Black)), labels[1].Color);

            // Without routes the target is still shown under the name; without names, only with a route.
            CollectionAssert.AreEqual(new[] { "Svart 1", "rikt 5,6 km" },
                ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings(), new ZoneDrawingOptions { ShowShortestRoutes = false }).Select(l => l.Text).ToArray());
            CollectionAssert.AreEqual(new[] { "kortast 4,0 km \u00b7 rikt 5,6 km" },
                ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings(), new ZoneDrawingOptions { ShowNames = false }).Select(l => l.Text).ToArray());
            Assert.AreEqual(0, ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings(), new ZoneDrawingOptions { ShowNames = false, ShowShortestRoutes = false }).Count);
            ZoneDrawingOptions hidden = new ZoneDrawingOptions();
            hidden.HiddenLevels.Add(DifficultyLevel.Black);
            Assert.AreEqual(0, ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings(), hidden).Count);

            data.Classes.Clear();
            Assert.AreEqual("kortast 4,0 km", ZoneDrawing.CreateLabels(data, 10000, new ParkingSettings())[1].Text);
        }
    }
}
