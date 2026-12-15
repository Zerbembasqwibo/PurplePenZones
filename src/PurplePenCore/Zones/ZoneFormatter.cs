// Zones and corridors for PurplePen (PurplePenZones fork).
// Puts zones and corridors into a course layout, so that they are drawn on the map on screen.
// They are made of colored lines (see ZoneDrawing), drawn under the course. They can't be
// clicked or selected yet: editing comes in a later step.

using System.Collections.Generic;
using System.Drawing;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace PurplePen.Zones
{
    /// <summary>One line of a zone or corridor on screen. Never hit by a click, so it can't be selected or dragged.</summary>
    public class ZoneLineCourseObj : LineSpecialCourseObj
    {
        public ZoneLineCourseObj(CourseAppearance appearance, SpecialColor color, LineKind lineKind, float lineWidth, float gapSize, float dashSize, SymPath path)
            : base(Id<Special>.None, appearance, color, lineKind, lineWidth, gapSize, dashSize, path)
        {
        }

        public override double DistanceFromPoint(PointF pt)
        {
            return double.MaxValue;
        }
    }

    public static class ZoneFormatter
    {
        /// <summary>
        /// Adds the zones and corridors to a layout. Use a layer that the program doesn't select
        /// from, such as CourseLayer.AllControls. The lines have their own colors, so the color
        /// of the layer doesn't matter. Without options, the current ZoneViewSettings are used.
        /// </summary>
        public static void AddToLayout(ZoneData data, CourseLayout layout, CourseAppearance appearance, CourseLayer layer, ZoneDrawingOptions options = null)
        {
            if (data == null || data.IsEmpty)
                return;

            options = options ?? ZoneViewSettings.CreateDrawingOptions();
            Dictionary<uint, SpecialColor> colors = new Dictionary<uint, SpecialColor>();

            foreach (ZoneDrawingLine line in ZoneDrawing.Create(data, options)) {
                if (line.Points.Length < 2)
                    continue;

                if (!colors.TryGetValue(line.Color, out SpecialColor color)) {
                    color = new SpecialColor(CmykColor.FromColor(Color.FromArgb(unchecked((int)line.Color))));
                    colors.Add(line.Color, color);
                }

                ZoneLineCourseObj courseObj = new ZoneLineCourseObj(appearance, color,
                    line.Dashed ? LineKind.Dashed : LineKind.Single, line.Width, line.GapLength, line.DashLength,
                    new SymPath(line.Points));
                courseObj.layer = layer;
                layout.AddCourseObject(courseObj);
            }
        }
    }
}
