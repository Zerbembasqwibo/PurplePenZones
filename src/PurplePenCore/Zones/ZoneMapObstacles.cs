// Zones and corridors for PurplePen (PurplePenZones fork).
// Areas from the map file that competitors may not enter (ISOM 2017 / ISSprOM 2019 symbol 520).
// The shortest routes in the corridors go around them, and the check of courses reports
// controls and straight legs inside them.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace PurplePen.Zones
{
    public static class ZoneMapObstacles
    {
        /// <summary>Outlines are simplified to within this distance (mm on the map) before routing.</summary>
        public const double SimplifyTolerance = 0.1;

        static List<PointF[]> current = new List<PointF[]>();
        static int changeNum;

        /// <summary>The 520 areas of the map now loaded, in map coordinates (mm). Empty without a map.</summary>
        public static IReadOnlyList<PointF[]> Current => current;

        /// <summary>Goes up each time the areas change, so the course view is drawn again.</summary>
        public static int ChangeNum => changeNum;

        /// <summary>Replaces the areas. Outlines with fewer than 3 points are left out; the others are simplified.</summary>
        public static void Set(IEnumerable<IReadOnlyList<PointF>> outlines)
        {
            List<PointF[]> list = new List<PointF[]>();
            if (outlines != null) {
                foreach (IReadOnlyList<PointF> outline in outlines) {
                    if (outline == null || outline.Count < 3)
                        continue;
                    List<PointF> points = outline.ToList();
                    if (points.Count > 3 && points[0] == points[points.Count - 1])
                        points.RemoveAt(points.Count - 1);   // closed paths repeat the first point
                    PointF[] simple = ZoneGeometry.Simplify(points, SimplifyTolerance);
                    if (simple.Length >= 3 && Math.Abs(ZoneGeometry.Area(simple)) > 1e-6)
                        list.Add(simple);
                }
            }
            if (SameAs(list))
                return;
            current = list;
            ++changeNum;
        }

        public static void Clear() => Set(null);

        static bool SameAs(List<PointF[]> list)
        {
            if (list.Count != current.Count)
                return false;
            for (int i = 0; i < list.Count; ++i) {
                if (!list[i].SequenceEqual(current[i]))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// True for the symbol numbers of "area that shall not be entered": 520 in ISOM 2017 and
        /// ISSprOM 2019, in the forms OCAD and OpenOrienteering Mapper use ("520", "520.0", "520.1").
        /// </summary>
        public static bool IsOutOfBoundsSymbol(string symbolId)
        {
            if (string.IsNullOrWhiteSpace(symbolId))
                return false;
            string number = symbolId.Trim();
            int dot = number.IndexOf('.');
            if (dot >= 0)
                number = number.Substring(0, dot);
            return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value == 520;
        }

        /// <summary>The areas whose bounding box meets a rectangle; the others can't be in the way.</summary>
        public static IEnumerable<PointF[]> Within(IEnumerable<PointF[]> areas, RectangleF rect)
        {
            foreach (PointF[] area in areas) {
                RectangleF bounds = ZoneGeometry.Bounds(area);
                if (bounds.Right >= rect.Left && bounds.Left <= rect.Right && bounds.Bottom >= rect.Top && bounds.Top <= rect.Bottom)
                    yield return area;
            }
        }

        /// <summary>The 520 area a point lies in, or null.</summary>
        public static PointF[] AreaAt(PointF p, IEnumerable<PointF[]> areas)
        {
            return areas.FirstOrDefault(a => ZoneGeometry.Locate(p, a) == PointLocation.Inside);
        }
    }
}
