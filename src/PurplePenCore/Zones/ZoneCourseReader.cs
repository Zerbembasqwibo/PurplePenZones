// Zones and corridors for PurplePen (PurplePenZones fork).
// Reads PurplePen's courses into the simple form that ZoneValidation checks.

using System.Collections.Generic;
using System.Linq;

namespace PurplePen.Zones
{
    public static class ZoneCourseReader
    {
        /// <summary>All courses of the event, in their usual order.</summary>
        public static List<CheckCourse> ReadAll(EventDB eventDB)
        {
            return QueryEvent.SortedCourseIds(eventDB, true)
                .Select(courseId => Read(eventDB, courseId))
                .ToList();
        }

        /// <summary>The controls (all variations) and legs of one course.</summary>
        public static CheckCourse Read(EventDB eventDB, Id<Course> courseId)
        {
            Course course = eventDB.GetCourse(courseId);
            CourseDesignator designator = new CourseDesignator(courseId);
            CheckCourse result = new CheckCourse { CourseId = courseId.id, Name = course.name, LengthKm = LengthKm(eventDB, courseId) };

            Dictionary<Id<CourseControl>, int> index = new Dictionary<Id<CourseControl>, int>();
            foreach (Id<CourseControl> courseControlId in QueryEvent.EnumCourseControlIds(eventDB, designator)) {
                if (index.ContainsKey(courseControlId))
                    continue;
                ControlPoint control = eventDB.GetControl(eventDB.GetCourseControl(courseControlId).control);
                index.Add(courseControlId, result.Controls.Count);
                result.Controls.Add(new CheckControl {
                    Label = Label(control), Location = control.location,
                    ControlId = eventDB.GetCourseControl(courseControlId).control.id,
                    Code = control.kind == ControlPointKind.Normal ? (control.code ?? "") : "",
                    Kind = control.kind == ControlPointKind.Normal ? CheckControlKind.Normal
                         : control.kind == ControlPointKind.Start ? CheckControlKind.Start
                         : control.kind == ControlPointKind.Finish ? CheckControlKind.Finish
                         : CheckControlKind.Other
                });
            }

            foreach (QueryEvent.LegInfo leg in QueryEvent.EnumLegs(eventDB, designator)) {
                if (index.TryGetValue(leg.courseControlId1, out int from) && index.TryGetValue(leg.courseControlId2, out int to))
                    result.Legs.Add((from, to));
            }

            return result;
        }

        /// <summary>
        /// The course's length in km as PurplePen shows it (a length typed in the course's properties
        /// wins), or null if it has none, as for score courses.
        /// </summary>
        public static double? LengthKm(EventDB eventDB, Id<Course> courseId)
        {
            try {
                CourseView view = CourseView.CreateViewingCourseView(eventDB, new CourseDesignator(courseId));
                float meters = view.MaxTotalLength;
                return meters > 0 ? meters / 1000.0 : (double?)null;
            }
            catch (System.Exception) {
                return null;   // a broken course shouldn't stop the check of the others
            }
        }

        static string Label(ControlPoint control)
        {
            switch (control.kind) {
                case ControlPointKind.Start: return "Start";
                case ControlPointKind.Finish: return "Mål";
                case ControlPointKind.MapIssue: return "Kartutdelning";
                case ControlPointKind.MapExchange: return "Kartbyte";
                case ControlPointKind.CrossingPoint: return "Passage";
                default: return "Kontroll " + (control.code ?? "?");
            }
        }
    }
}
