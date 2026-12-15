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
    public class ZoneValidationTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        static ZoneData Sample()
        {
            ZoneData data = new ZoneData();
            data.Corridors.Add(new Corridor { Id = 1, Name = "Orange 1", Level = DifficultyLevel.Orange, Points = Rect(0, 0, 100, 100) });
            data.Zones.Add(new Zone { Id = 2, Name = "Viltzon", Kind = ZoneKind.GameRefugeTapedContinuous, Points = Rect(40, 40, 60, 60) });
            data.Zones.Add(new Zone { Id = 3, Name = "Tomt", Kind = ZoneKind.AvoidControls, Points = Rect(80, 80, 90, 90) });
            data.Classes.Add(new ZoneClass { Id = 4, Name = "D14", Level = DifficultyLevel.Orange, CourseId = 7 });
            data.Classes.Add(new ZoneClass { Id = 5, Name = "H14", Level = DifficultyLevel.Orange, CourseId = 7 });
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
        public void GoodCourseHasNoProblems()
        {
            CheckCourse course = Course(("Start", 10, 10), ("31", 30, 20), ("32", 70, 20), ("Mål", 90, 10));
            Assert.AreEqual(0, ZoneValidation.Check(Sample(), course).Count);
        }

        [TestMethod]
        public void ControlsOutsideCorridorAndInZones()
        {
            CheckCourse course = Course(("Start", 10, 10), ("31", 120, 20), ("32", 50, 50), ("33", 85, 85), ("Mål", 90, 10));
            List<string> problems = ZoneValidation.Check(Sample(), course);
            Assert.IsTrue(problems.Contains("31 ligger utanför stråket Orange 1."), string.Join("\n", problems));
            Assert.IsTrue(problems.Contains("32 ligger i förbjudet område (Viltzon)."), string.Join("\n", problems));
            Assert.IsTrue(problems.Contains("33 ligger i en zon där kontroller ska undvikas (Tomt)."), string.Join("\n", problems));
        }

        [TestMethod]
        public void StraightLegThroughOutOfBounds()
        {
            CheckCourse course = Course(("Start", 10, 50), ("31", 90, 50));
            List<string> problems = ZoneValidation.Check(Sample(), course);
            Assert.AreEqual(1, problems.Count, string.Join("\n", problems));
            StringAssert.Contains(problems[0], "Sträckan Start–31 går rakt genom förbjudet område (Viltzon)");

            // Along the edge is fine.
            Assert.AreEqual(0, ZoneValidation.Check(Sample(), Course(("Start", 10, 40), ("31", 90, 40))).Count);
        }

        [TestMethod]
        public void CourseWithoutClassesOrWithMixedLevels()
        {
            ZoneData data = Sample();
            CheckCourse course = Course(("Start", 10, 10), ("Mål", 90, 10));
            course.CourseId = 8;
            StringAssert.Contains(ZoneValidation.Check(data, course)[0], "Ingen klass med färg");

            data.Classes.Add(new ZoneClass { Id = 6, Name = "D16", Level = DifficultyLevel.Violet, CourseId = 7 });
            StringAssert.Contains(ZoneValidation.Check(data, Course(("Start", 10, 10)))[0], "olika färger: Orange, Violett");
        }

        [TestMethod]
        public void LevelWithoutCorridor()
        {
            ZoneData data = Sample();
            data.Classes.ForEach(c => c.Level = DifficultyLevel.Green);
            StringAssert.Contains(ZoneValidation.Check(data, Course(("Start", 10, 10)))[0], "inget stråk i färgen grön");
        }

        [TestMethod]
        public void PicksTheCorridorWithMostControls()
        {
            ZoneData data = Sample();
            data.Corridors.Add(new Corridor { Id = 9, Name = "Orange 2", Level = DifficultyLevel.Orange, Points = Rect(200, 0, 300, 100) });
            List<string> problems = ZoneValidation.Check(data, Course(("Start", 210, 10), ("31", 250, 50), ("Mål", 50, 10)));
            CollectionAssert.AreEqual(new[] { "Mål ligger utanför stråket Orange 2." }, problems);
        }

        [TestMethod]
        public void ReportSummarizes()
        {
            string report = ZoneValidation.Report(Sample(), new[] { Course(("Start", 10, 10), ("Mål", 90, 10)) });
            StringAssert.Contains(report, "Bana 7 (Orange)");
            StringAssert.Contains(report, "Inga problem hittades.");
        }

        [TestMethod]
        public void SwedishTemplateAddsOnlyMissingClasses()
        {
            ZoneData data = new ZoneData();
            data.Classes.Add(new ZoneClass { Id = 1, Name = "d14", Level = DifficultyLevel.Yellow });
            int added = ZoneClassTemplate.AddMissing(data);
            Assert.AreEqual(ZoneClassTemplate.Swedish().Count - 1, added);
            Assert.AreEqual(DifficultyLevel.Yellow, data.Classes.Single(c => c.Name == "d14").Level);
            Assert.AreEqual(DifficultyLevel.White, data.Classes.Single(c => c.Name == "H10").Level);
            Assert.AreEqual(data.Classes.Count, data.Classes.Select(c => c.Id).Distinct().Count());
            Assert.AreEqual(0, ZoneClassTemplate.AddMissing(data));
        }

        [TestMethod]
        public void ClassesAreSavedAndLoaded()
        {
            ZoneData data = new ZoneData();
            data.Classes.Add(new ZoneClass { Id = 1, Name = "Öppen 3", Level = DifficultyLevel.Orange, CourseId = 12 });
            StringBuilder sb = new StringBuilder();
            using (XmlWriter w = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = true }))
                ZoneXml.Write(w, data);
            ZoneData read;
            using (XmlReader r = XmlReader.Create(new StringReader(sb.ToString()))) {
                r.MoveToContent();
                read = ZoneXml.Read(r);
            }
            ZoneClass c = read.Classes.Single();
            Assert.AreEqual("Öppen 3", c.Name);
            Assert.AreEqual(DifficultyLevel.Orange, c.Level);
            Assert.AreEqual(12, c.CourseId);
            CollectionAssert.AreEqual(new[] { DifficultyLevel.Orange }, read.LevelsOfCourse(12));
        }
    }
}
