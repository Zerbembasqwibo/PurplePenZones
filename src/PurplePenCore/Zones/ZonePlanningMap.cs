// Zones and corridors for PurplePen (PurplePenZones fork).
// The planning map: a PDF of the courses (or all controls) with every zone and corridor drawn,
// for landowners, authorities and officials. Every page is clearly marked as not being a
// competition map: a red frame, and a red text at the top and bottom of the map.
//
// It is made with PurplePen's own PDF creation. While Active is true (set by the "Create
// planning map" command), CoursePdf calls AddToPrintLayout for every page.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using PurplePen.MapModel;

namespace PurplePen.Zones
{
    public static class ZonePlanningMap
    {
        /// <summary>True while planning map PDFs are being created.</summary>
        public static bool Active;

        /// <summary>Default start of the file names, so planning maps don't replace the course PDFs.</summary>
        public const string FilePrefix = "Planeringskarta";

        public const string TopText = "PLANERINGSKARTA – EJ TÄVLINGSKARTA";
        const uint MarkingColor = 0xFFD00000;

        /// <summary>Adds zones, corridors and the marking to the layout of one PDF page, if a planning map is being made.</summary>
        public static void AddToPrintLayout(EventDB eventDB, CourseAppearance appearance, CourseLayout layout, RectangleF mapRectangle)
        {
            if (!Active)
                return;

            // As on screen, except that function places are always shown: the planning map is where they belong.
            ZoneDrawingOptions options = ZoneViewSettings.CreateDrawingOptions();
            options.ShowFacilities = true;
            ZoneFormatter.AddToLayout(eventDB, layout, appearance, CourseLayer.AllControls, options);
            AddMarking(layout, appearance, mapRectangle, DateTime.Now);
        }

        /// <summary>The text at the bottom of the map.</summary>
        public static string BottomText(DateTime when)
        {
            return "Visar zoner och stråk för planering. Får inte användas vid tävling. Utskriven " +
                   when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".";
        }

        /// <summary>
        /// Adds a red frame inside the map rectangle and the red texts at its top and bottom.
        /// The rectangle is in map coordinates, where y grows upwards.
        /// </summary>
        public static void AddMarking(CourseLayout layout, CourseAppearance appearance, RectangleF mapRectangle, DateTime when)
        {
            Dictionary<uint, SpecialColor> colors = new Dictionary<uint, SpecialColor>();
            SpecialColor red = ZoneFormatter.ColorFor(colors, MarkingColor);

            float size = Math.Min(mapRectangle.Width, mapRectangle.Height);
            float inset = size * 0.015F;
            float frameWidth = size * 0.004F;
            float textHeight = size * 0.02F;

            RectangleF frame = RectangleF.Inflate(mapRectangle, -inset, -inset);
            PointF[] framePoints = {
                new PointF(frame.Left, frame.Top), new PointF(frame.Right, frame.Top),
                new PointF(frame.Right, frame.Bottom), new PointF(frame.Left, frame.Bottom),
                new PointF(frame.Left, frame.Top)
            };
            ZoneLineCourseObj frameObj = new ZoneLineCourseObj(appearance, red, LineKind.Single, frameWidth, 0, 0, new SymPath(framePoints));
            frameObj.layer = CourseLayer.AllControls;
            layout.AddCourseObject(frameObj);

            float centerX = (frame.Left + frame.Right) / 2;
            // y grows upwards: frame.Bottom is the top edge of the map.
            ZoneFormatter.AddText(layout, CourseLayer.AllControls, TopText,
                new PointF(centerX, frame.Bottom - textHeight * 1.5F), textHeight, red, true);
            ZoneFormatter.AddText(layout, CourseLayer.AllControls, BottomText(when),
                new PointF(centerX, frame.Top + textHeight * 1.2F), textHeight * 0.6F, red, false);
        }
    }
}
