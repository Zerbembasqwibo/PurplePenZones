// Zones and corridors for PurplePen (PurplePenZones fork).
// Puts zones and corridors into a course layout, so that they are drawn on the map on screen.
// They are made of colored lines (see ZoneDrawing), drawn under the course. They can't be
// clicked or selected yet: editing comes in a later step.

using System.Collections.Generic;
using System.Linq;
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

    /// <summary>
    /// A text of a zone or corridor on the map, such as its name or the number of cars at a parking,
    /// centered on a point and with an optional white outline. Never hit by a click.
    /// </summary>
    public class ZoneTextCourseObj : TextCourseObj
    {
        public PointF centerPoint;

        /// <param name="outlineWidth">Width of the white outline line around the letters, mm; 0 for none.</param>
        public ZoneTextCourseObj(string text, PointF centerPoint, string fontName, TextEffects textEffects, SpecialColor color, float fontDigitHeight, float outlineWidth)
            : base(Id<ControlPoint>.None, Id<CourseControl>.None, Id<Special>.None, text, centerPoint, fontName, textEffects, color,
                   fontDigitHeight * BasicTextCourseObj.EmHeightToDigitHeightRatio(fontName, textEffects), outlineWidth)
        {
            // Center the text on the point, as control codes are.
            this.centerPoint = centerPoint;
            topLeft = new PointF(centerPoint.X - size.Width / 2, centerPoint.Y + size.Height / 2);
        }

        protected override string SymDefName {
            get { return "Zone text"; }
        }

        protected override int OcadIdIntegerPart {
            get { return 795; }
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
        /// <param name="courseIdForWarnings">The course shown, whose problems are marked on the map; 0 for none (all controls).</param>
        public static void AddToLayout(EventDB eventDB, CourseLayout layout, CourseAppearance appearance, CourseLayer layer, ZoneDrawingOptions options = null, int courseIdForWarnings = 0)
        {
            ZoneData data = eventDB.Zones?.Data;
            if (data == null || data.IsEmpty)
                return;

            // Start places follow PurplePen's starts when they are moved.
            if (data.StartPlaces.Count > 0)
                StartPlaces.UpdateLocations(data, PurplePenStarts(eventDB));

            options = options ?? ZoneViewSettings.CreateDrawingOptions();
            AddToLayout(data, layout, appearance, layer, options);

            Dictionary<uint, SpecialColor> colors = new Dictionary<uint, SpecialColor>();
            double mapScale = eventDB.GetEvent().mapScale;
            foreach (ZoneDrawingLabel label in ZoneDrawing.CreateLabels(data, mapScale, new ParkingSettings(), options))
                AddText(layout, layer, label.Text, label.Center, label.DigitHeight, ColorFor(colors, label.Color), label.Bold, label.HaloWidth);

            // The shown course's problems, marked where they are.
            if (options.ShowWarnings && courseIdForWarnings != 0) {
                List<CourseProblem> problems;
                try {
                    CheckCourse course = ZoneCourseReader.Read(eventDB, new Id<Course>(courseIdForWarnings));
                    problems = ZoneValidation.CheckDetailed(data, course, mapScale);
                }
                catch (System.Exception) {
                    problems = new List<CourseProblem>();   // e.g. a course just deleted
                }
                AddLines(ZoneDrawing.CreateWarningLines(problems), colors, layout, appearance, layer);
            }
        }

        /// <summary>Adds a text centered on a point, that can't be clicked.</summary>
        /// <param name="haloWidth">How far a white outline reaches outside the letters, mm; 0 for none.</param>
        public static void AddText(CourseLayout layout, CourseLayer layer, string text, PointF center, float digitHeight, SpecialColor color, bool bold, float haloWidth = 0)
        {
            ZoneTextCourseObj textObj = new ZoneTextCourseObj(text, center, LabelFont,
                bold ? TextEffects.Bold : TextEffects.Regular, color, digitHeight, haloWidth * 2);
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
            AddLines(ZoneDrawing.Create(data, options), new Dictionary<uint, SpecialColor>(), layout, appearance, layer);
        }

        /// <summary>PurplePen's starts: the controls of kind start, with their places on the map.</summary>
        public static List<(int controlId, PointF location)> PurplePenStarts(EventDB eventDB)
        {
            return eventDB.AllControlPointPairs
                .Where(pair => pair.Value.kind == ControlPointKind.Start)
                .OrderBy(pair => pair.Key.id)
                .Select(pair => (pair.Key.id, pair.Value.location))
                .ToList();
        }

        static void AddLines(IEnumerable<ZoneDrawingLine> lines, Dictionary<uint, SpecialColor> colors, CourseLayout layout, CourseAppearance appearance, CourseLayer layer)
        {
            foreach (ZoneDrawingLine line in lines) {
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
