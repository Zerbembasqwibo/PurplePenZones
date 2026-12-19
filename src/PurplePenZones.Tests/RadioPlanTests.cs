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
    public class RadioPlanTests
    {
        static PointF P(float x, float y) => new PointF(x, y);

        [TestCleanup]
        public void NoMapLeft() { ZoneMapRoads.Clear(); ZoneMapObstacles.Clear(); }

        // A course along the x axis; at 1:10 000, 100 mm is 1 km. Controls: (id, code, x).
        static CheckCourse Course(int courseId, string name, params (int id, string code, float x)[] controls)
        {
            CheckCourse c = new CheckCourse { CourseId = courseId, Name = name };
            c.Controls.Add(new CheckControl { Label = "Start", Location = P(0, 0), Kind = CheckControlKind.Start, ControlId = 1000 + courseId });
            foreach (var k in controls)
                c.Controls.Add(new CheckControl { Label = "Kontroll " + k.code, Code = k.code, Location = P(k.x, 0), ControlId = k.id });
            float end = controls.Max(k => k.x) + 20;
            c.Controls.Add(new CheckControl { Label = "Mål", Location = P(end, 0), Kind = CheckControlKind.Finish, ControlId = 2000 + courseId });
            for (int i = 1; i < c.Controls.Count; ++i)
                c.Legs.Add((i - 1, i));
            return c;
        }

        static ZoneData Data(params (string cls, int course)[] classes)
        {
            ZoneData data = new ZoneData();
            int id = 1;
            foreach (var c in classes)
                data.Classes.Add(new ZoneClass { Id = id++, Name = c.cls, CourseId = c.course, Level = DifficultyLevel.Black });
            return data;
        }

        [TestMethod]
        public void RangesCodesAndClasses()
        {
            Assert.IsTrue(RadioRules.TryParseRange("20-30", out double a, out double b)); Assert.AreEqual(20, a); Assert.AreEqual(30, b);
            Assert.IsTrue(RadioRules.TryParseRange("40", out a, out b)); Assert.AreEqual(35, a); Assert.AreEqual(45, b);
            Assert.IsTrue(RadioRules.TryParseRange("60 \u2013 70 %", out a, out b)); Assert.AreEqual(60, a); Assert.AreEqual(70, b);
            Assert.IsFalse(RadioRules.TryParseRange("", out _, out _));
            Assert.IsFalse(RadioRules.TryParseRange("snart", out _, out _));
            CollectionAssert.AreEqual(new[] { 141, 142, 143, 144, 145 }, RadioRules.ParseCodes("141-145"));
            CollectionAssert.AreEqual(new[] { 64, 71, 92 }, RadioRules.ParseCodes("64, 71 92"));
            CollectionAssert.AreEqual(new[] { "D21E", "H21E" }, RadioRules.ParseClasses(" D21E , H21E,"));
            Assert.IsTrue(ZoneMapRoads.IsRoadSymbol("504.0"));
            Assert.IsTrue(ZoneMapRoads.IsRoadSymbol("502"));
            Assert.IsFalse(ZoneMapRoads.IsRoadSymbol("505"));
            Assert.IsFalse(ZoneMapRoads.IsRoadSymbol("501.1"));
        }

        [TestMethod]
        public void RulesAreSavedAndLoaded()
        {
            ZoneData data = new ZoneData();
            Assert.IsTrue(data.IsEmpty);   // default rules aren't worth saving
            data.RadioRules.Groups[2].Classes = "D14, H14, D15, H15";
            data.RadioRules.LiquidEveryKm = 2.5;
            Assert.IsFalse(data.IsEmpty);

            StringBuilder sb = new StringBuilder();
            using (XmlWriter w = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = true }))
                ZoneXml.Write(w, data);
            ZoneData read;
            using (XmlReader r = XmlReader.Create(new StringReader(sb.ToString()))) {
                r.MoveToContent();
                read = ZoneXml.Read(r);
            }
            Assert.IsTrue(read.RadioRules.SameAs(data.RadioRules));
            Assert.AreEqual("D14, H14, D15, H15", read.RadioRules.Groups[2].Classes);
            Assert.AreEqual(2.5, read.RadioRules.LiquidEveryKm);

            ZoneData clone = data.Clone();
            clone.RadioRules.Groups[0].Online1 = "10-20";
            Assert.AreEqual("20-30", data.RadioRules.Groups[0].Online1);
        }

        [TestMethod]
        public void PositionsAlongTheCourse()
        {
            ZoneData data = Data(("H21E", 1));
            CheckCourse course = Course(1, "Elit", (1, "31", 100), (2, "32", 250), (3, "33", 480));   // finish at 500: 5 km
            CoursePositions p = CoursePositions.Create(data, course, 10000);
            Assert.AreEqual(5, p.TotalKm, 1e-6);
            Assert.AreEqual(5.90, p.KmTime.Value, 1e-9);
            var normal = p.NormalControls().ToList();
            Assert.AreEqual(0.2, p.Fraction(normal[0].km), 1e-6);
            Assert.AreEqual(0.2 * 5.90, p.MinutesToFinish(normal[2].km).Value, 1e-6);
            Assert.AreEqual("Kontroll 33", p.LastControl.Label);

            // A length typed in PurplePen scales the distances.
            course.LengthKm = 6;
            p = CoursePositions.Create(data, course, 10000);
            Assert.AreEqual(6, p.TotalKm, 1e-6);
            Assert.AreEqual(0.2, p.Fraction(p.NormalControls().First().km), 1e-6);
        }

        [TestMethod]
        public void OnlineAndRadioAreSuggested()
        {
            ZoneData data = Data(("H21E", 1), ("D16", 2));
            data.RadioRules.LiquidEveryKm = 0;
            // Elite: 25 % and 65 % have controls; youth: 40 % has one, shared with the elite course.
            CheckCourse elite = Course(1, "Elit", (1, "31", 125), (2, "32", 325), (3, "33", 400), (4, "34", 470), (5, "35", 480));
            CheckCourse youth = Course(2, "Ungdom", (6, "41", 50), (3, "33", 200), (7, "42", 470), (8, "43", 480));
            RadioPlanResult r = RadioPlanner.Plan(data, new[] { elite, youth }, 10000);
            StringAssert.Contains(r.RadioReport, "Online 1 (20\u201330 %): förslag Kontroll 31 vid 25 %");
            StringAssert.Contains(r.RadioReport, "Online 2 (60\u201370 %, om material finns): förslag Kontroll 32 vid 65 %");
            StringAssert.Contains(r.RadioReport, "Radio (35\u201345 %): förslag Kontroll 33 vid 40 % (även Elit)");
            StringAssert.Contains(r.RadioReport, "Sista kontrollen: Kontroll 35.");
            Assert.IsTrue(r.Suggestions.Any(s => s.Kind == FacilityKind.Radio && s.Name.StartsWith("Online 1")));

            // A control with a radio code in the range is accepted.
            elite.Controls[1].Code = "141";
            r = RadioPlanner.Plan(data, new[] { elite, youth }, 10000);
            StringAssert.Contains(r.RadioReport, "Online 1 (20\u201330 %): \u2713 Kontroll 31 vid 25 %");
        }

        [TestMethod]
        public void PrewarningsAreSharedBetweenCourses()
        {
            // H35 (6.58 min/km) and H40 on two courses that share control 9, 0.6 km before the finish.
            ZoneData data = Data(("H35", 1), ("H40", 2));
            data.RadioRules.LiquidEveryKm = 0;
            CheckCourse a = Course(1, "Bana 1", (1, "31", 100), (9, "50", 420), (2, "51", 470));   // finish 490: 0.7 km left at 50
            CheckCourse b = Course(2, "Bana 2", (3, "61", 200), (9, "50", 420), (4, "62", 470));
            RadioPlanResult r = RadioPlanner.Plan(data, new[] { a, b }, 10000);
            StringAssert.Contains(r.RadioReport, "F1: Kontroll 50 \u2013 förslag: ge den kod 64");
            StringAssert.Contains(r.RadioReport, "Totalt 1 förvarningar");
            Assert.IsFalse(r.RadioReport.Contains("Utan förvarning"));

            // An existing prewarning code counts, and is not suggested again.
            a.Controls[2].Code = "71"; b.Controls[2].Code = "71";
            r = RadioPlanner.Plan(data, new[] { a, b }, 10000);
            StringAssert.Contains(r.RadioReport, "F1: Kontroll 50 \u2013 har förvarningskod 71");
        }

        [TestMethod]
        public void LiquidsAtControlsByRoadsOrAlreadyDrawn()
        {
            ZoneData data = Data(("H21", 1));
            CheckCourse course = Course(1, "Lång", (1, "31", 150), (2, "32", 290), (3, "33", 450), (4, "34", 600), (5, "35", 800));   // 8.2 km
            List<CheckCourse> courses = new List<CheckCourse> { course };
            CoursePositions p = CoursePositions.Create(data, course, 10000);

            List<LiquidNeed> needs = RadioPlanner.LiquidNeeds(data, p, new[] { p }, data.RadioRules, 10000);
            Assert.AreEqual(2, needs.Count);   // at 3 and 6 km (not 9: past the finish)
            Assert.AreEqual(3, needs[0].TargetKm, 1e-9);
            Assert.AreEqual("Kontroll 32", needs[0].SuggestedControl.Label);
            Assert.IsTrue(RadioPlanner.MissingLiquidText(needs[0]).StartsWith("Ingen vätska vid ca 3,0 km"), RadioPlanner.MissingLiquidText(needs[0]));

            // A road crossing the course at 3.3 km is suggested too.
            ZoneMapRoads.Set(new[] { new[] { P(330, -50), P(330, 50) } });
            needs = RadioPlanner.LiquidNeeds(data, p, new[] { p }, data.RadioRules, 10000);
            Assert.AreEqual(3.3, needs[0].SuggestedRoadKm, 1e-6);
            Assert.AreEqual(P(330, 0), needs[0].SuggestedRoad.Value);
            StringAssert.Contains(RadioPlanner.MissingLiquidText(needs[0]), "eller vid väg där banan passerar (3,3 km)");

            // A liquid drawn between controls, near the course, counts.
            data.Facilities.Add(new Facility { Id = 50, Kind = FacilityKind.Liquids, Location = P(310, 5), Name = "Vätska skogsväg" });
            needs = RadioPlanner.LiquidNeeds(data, p, new[] { p }, data.RadioRules, 10000);
            Assert.AreEqual("Vätska skogsväg", needs[0].Existing.Name);

            // The check of courses reports the missing one, at its place on the course.
            List<CourseProblem> problems = ZoneValidation.CheckDetailed(data, course, 10000, courses);
            CourseProblem liquid = problems.Single(x => x.Text.StartsWith("Ingen vätska"));
            Assert.IsTrue(liquid.Text.StartsWith("Ingen vätska vid ca 6,0 km"), liquid.Text);
            Assert.IsNotNull(liquid.At);

            RadioPlanResult r = RadioPlanner.Plan(data, courses, 10000);
            StringAssert.Contains(r.LiquidReport, "\u2713 Vätska skogsväg");
            StringAssert.Contains(r.LiquidReport, "Kartan har 1 väg- och körvägslinjer");
        }
    }
}
