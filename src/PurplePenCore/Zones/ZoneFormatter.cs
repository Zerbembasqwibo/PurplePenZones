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

    /// <summary>A text of a zone on screen, such as the number of cars at a parking. Never hit by a click.</summary>
    public class ZoneTextCourseObj : BasicTextCourseObj
    {
        public ZoneTextCourseObj(string text, RectangleF rectBounding, string fontName, TextEffects textEffects, SpecialColor color, float fontDigitHeight)
            : base(Id<Special>.None, text, rectBounding, fontName, textEffects, color, fontDigitHeight)
        {
        }

        public override double DistanceFromPoint(PointF pt)
        {
            return double.MaxValue;
        }
    }

    public static class ZoneFormatter
    {
        public const string LabelFont = "Roboto";

        /// <summary>
        /// Adds the zones and corridors of an event to a layout, with labels such as the number
        /// of cars at each parking.
        /// </summary>
        public static void AddToLayout(EventDB eventDB, CourseLayout layout, CourseAppearance appearance, CourseLayer layer, ZoneDrawingOptions options = null)
        {
            ZoneData data = eventDB.Zones?.Data;
            if (data == null || data.IsEmpty)
                return;

            options = options ?? ZoneViewSettings.CreateDrawingOptions();
            AddToLayout(data, layout, appearance, layer, options);

            Dictionary<uint, SpecialColor> colors = new Dictionary<uint, SpecialColor>();
            foreach (ZoneDrawingLabel label in ZoneDrawing.CreateLabels(data, eventDB.GetEvent().mapScale, new ParkingSettings(), options))
                AddText(layout, layer, label.Text, label.Center, label.DigitHeight, ColorFor(colors, label.Color), false);
        }

        /// <summary>Adds a text centered on a point, that can't be clicked.</summary>
        public static void AddText(CourseLayout layout, CourseLayer layer, string text, PointF center, float digitHeight, SpecialColor color, bool bold)
        {
            // Rough size: the text object places itself from the top left corner.
            float width = text.Length * digitHeight * 0.75F;
            float height = digitHeight * 1.4F;
            RectangleF rect = RectangleF.FromLTRB(center.X - width / 2, center.Y - height / 2, center.X + width / 2, center.Y + height / 2);
            ZoneTextCourseObj textObj = new ZoneTextCourseObj(text, rect, LabelFont,
                bold ? TextEffects.Bold : TextEffects.Regular, color, digitHeight);
            textObj.layer = layer;
            layout.AddCourseObject(textObj);
        }

        public static SpecialColor ColorFor(Dictionary<uint, SpecialColor> colors, uint argb)
        {
            if (!colors.TryGetValue(argb, out SpecialColor color)) {
                color = new SpecialColor(CmykColor.FromColor(Color.FromArgb(unchecked((int)argb))));
                colors.Add(argb, color);
            }
            return color;
        }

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

                SpecialColor color = ColorFor(colors, line.Color);

                ZoneLineCourseObj courseObj = new ZoneLineCourseObj(appearance, color,
                    line.Dashed ? LineKind.Dashed : LineKind.Single, line.Width, line.GapLength, line.DashLength,
                    new SymPath(line.Points));
                courseObj.layer = layer;
                layout.AddCourseObject(courseObj);
            }
        }
    }
}
