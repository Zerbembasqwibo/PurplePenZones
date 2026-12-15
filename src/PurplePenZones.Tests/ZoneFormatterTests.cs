using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZoneFormatterTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        static ZoneData Sample()
        {
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Kind = ZoneKind.GameRefugeTapedContinuous, Points = Rect(40, 40, 60, 60) });
            data.Terminals.Add(new CorridorTerminal { Id = 3, Location = P(10, 50) });
            data.Terminals.Add(new CorridorTerminal { Id = 4, IsFinish = true, Location = P(90, 50) });
            data.Corridors.Add(new Corridor { Id = 5, Level = DifficultyLevel.Yellow, Points = Rect(0, 0, 100, 100), StartIds = { 3 }, FinishIds = { 4 } });
            return data;
        }

        [TestMethod]
        public void LinesAreAddedToTheLayout()
        {
            CourseLayout layout = new CourseLayout();
            ZoneData data = Sample();
            ZoneFormatter.AddToLayout(data, layout, new CourseAppearance(), CourseLayer.AllControls);

            int expected = ZoneDrawing.Create(data).Count;
            Assert.AreEqual(expected, layout.Count());
            Assert.IsTrue(layout.All(o => o is ZoneLineCourseObj && o.layer == CourseLayer.AllControls));

            // All lines of one color share one color object, so the map gets one color per kind.
            int distinctColors = layout.Cast<ZoneLineCourseObj>().Select(o => o.color).Distinct().Count();
            Assert.AreEqual(ZoneDrawing.Create(data).Select(l => l.Color).Distinct().Count(), distinctColors);
        }

        [TestMethod]
        public void ZoneLinesCannotBeClicked()
        {
            CourseLayout layout = new CourseLayout();
            ZoneFormatter.AddToLayout(Sample(), layout, new CourseAppearance(), CourseLayer.AllControls);

            // Right on the corridor edge and on the zone boundary.
            Assert.IsNull(layout.HitTest(P(0, 50), 1.0F, CourseLayer.All, null));
            Assert.IsNull(layout.HitTest(P(40, 50), 1.0F, CourseLayer.All, null));
        }

        [TestMethod]
        public void NothingIsAddedWithoutZones()
        {
            CourseLayout layout = new CourseLayout();
            ZoneFormatter.AddToLayout(new ZoneData(), layout, new CourseAppearance(), CourseLayer.AllControls);
            Assert.AreEqual(0, layout.Count());
        }
    }
}
