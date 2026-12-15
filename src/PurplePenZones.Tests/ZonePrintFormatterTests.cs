using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZonePrintFormatterTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        static CourseLayout Format(params ZoneKind[] kinds)
        {
            UndoMgr undomgr = new UndoMgr(10);
            EventDB eventDB = new EventDB(undomgr);
            undomgr.BeginCommand(1, "Add zones");
            float x = 0;
            foreach (ZoneKind kind in kinds) {
                eventDB.Zones.AddZone(new Zone { Kind = kind, Points = Rect(x, 0, x + 10, 10) });
                x += 20;
            }
            undomgr.EndCommand(1);

            CourseLayout layout = new CourseLayout();
            ZonePrintFormatter.AddOutOfBoundsZones(eventDB, 1.0F, new CourseAppearance(), layout, CourseLayer.MainCourse);
            return layout;
        }

        [TestMethod]
        public void OnlyGameRefugesOnTheMapArePrinted()
        {
            CourseLayout layout = Format(ZoneKind.GameRefugeUnmarked, ZoneKind.Arena, ZoneKind.Parking,
                                         ZoneKind.AvoidControls, ZoneKind.NatureConsideration);
            Assert.AreEqual(0, layout.Count());
        }

        [TestMethod]
        public void BoundaryLineFollowsTheMarking()
        {
            // Not taped: only the 709 area.
            CourseLayout layout = Format(ZoneKind.GameRefugeOnMap);
            Assert.AreEqual(1, layout.Count());
            Assert.IsInstanceOfType(layout.Single(), typeof(ZoneOutOfBoundsCourseObj));

            // Taped all the way round: area and a solid line.
            layout = Format(ZoneKind.GameRefugeTapedContinuous);
            Assert.AreEqual(2, layout.Count());
            ZoneLineCourseObj solid = layout.OfType<ZoneLineCourseObj>().Single();
            Assert.AreEqual(LineKind.Single, solid.lineKind);
            Assert.AreEqual(SpecialColor.ColorKind.UpperPurple, solid.color.Kind);
            Assert.AreEqual(5, solid.path.Points.Length);   // closed

            // Intermittently taped: area and a dashed line.
            layout = Format(ZoneKind.GameRefugeTapedIntermittent);
            Assert.AreEqual(LineKind.Dashed, layout.OfType<ZoneLineCourseObj>().Single().lineKind);
        }

        [TestMethod]
        public void PrintedZonesAreInTheLayerAndCannotBeClicked()
        {
            CourseLayout layout = Format(ZoneKind.GameRefugeTapedContinuous);
            Assert.IsTrue(layout.All(o => o.layer == CourseLayer.MainCourse));
            Assert.IsNull(layout.HitTest(P(5, 5), 1.0F, CourseLayer.All, null));
            Assert.IsNull(layout.HitTest(P(0, 5), 1.0F, CourseLayer.All, null));
        }

        [TestMethod]
        public void EventWithoutZonesAddsNothing()
        {
            Assert.AreEqual(0, Format().Count());
        }
    }
}
