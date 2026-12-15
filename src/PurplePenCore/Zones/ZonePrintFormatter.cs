// Zones and corridors for PurplePen (PurplePenZones fork).
// Out-of-bounds zones on the competition map: every game refuge that is on the map is added
// to every course as ISOM 709 (out-of-bounds area), drawn with PurplePen's own 709 symbol,
// in the course color. The boundary line shows how it is marked in the terrain:
// solid for continuous tape, dashed for intermittent marking, none when it isn't marked.
// Called from CourseFormatter.FormatCourseToLayout, so it reaches printing, PDF, OCAD files,
// image files and the screen alike. Planning zones are never printed.

using System.Drawing;
using System.Linq;
using PurplePen.MapModel;

namespace PurplePen.Zones
{
    /// <summary>An out-of-bounds zone on the map. Never hit by a click: zones are edited from the zone menu.</summary>
    public class ZoneOutOfBoundsCourseObj : OOBCourseObj
    {
        public ZoneOutOfBoundsCourseObj(float courseObjRatio, CourseAppearance appearance, PointF[] pts)
            : base(Id<Special>.None, courseObjRatio, appearance, pts)
        {
        }

        public override double DistanceFromPoint(PointF pt)
        {
            return double.MaxValue;
        }
    }

    public static class ZonePrintFormatter
    {
        // Boundary line of 709, in millimeters at the course scale. ISOM 2017-2 doesn't give
        // the dash and gap of the dashed line, so these are chosen to read clearly as dashed.
        public const float BoundaryWidth = 0.25F;
        public const float BoundaryDash = 1.5F;
        public const float BoundaryGap = 0.5F;

        public static void AddOutOfBoundsZones(EventDB eventDB, float courseObjRatio, CourseAppearance appearance, CourseLayout layout, CourseLayer layer)
        {
            ZoneData data = eventDB.Zones?.Data;
            if (data == null || data.Zones.Count == 0)
                return;

            foreach (Zone zone in data.OutOfBoundsZones()) {
                if (zone.Points.Length < 3)
                    continue;

                CourseObj area = new ZoneOutOfBoundsCourseObj(courseObjRatio, appearance, zone.Points);
                area.layer = layer;
                layout.AddCourseObject(area);

                OutOfBoundsBoundary boundary = ZoneKindInfo.PrintedBoundary(zone.Kind);
                if (boundary == OutOfBoundsBoundary.None)
                    continue;

                PointF[] closed = zone.Points.Concat(new[] { zone.Points[0] }).ToArray();
                CourseObj line = new ZoneLineCourseObj(appearance, SpecialColor.UpperPurple,
                    boundary == OutOfBoundsBoundary.Dashed ? LineKind.Dashed : LineKind.Single,
                    BoundaryWidth * courseObjRatio, BoundaryGap * courseObjRatio, BoundaryDash * courseObjRatio,
                    new SymPath(closed));
                line.layer = layer;
                layout.AddCourseObject(line);
            }
        }
    }
}
