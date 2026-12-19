// Zones and corridors for PurplePen (PurplePenZones fork).
// Planning objects: zones (areas or lines) and corridors ("stråk").
// All coordinates are map coordinates in millimeters, like the rest of PurplePen.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

using Zones_StartPlaces = PurplePen.Zones.StartPlaces;

namespace PurplePen.Zones
{
    /// <summary>
    /// Kinds of zone. The numeric values are not stored in files (ZoneKindInfo.ToFileText is),
    /// so new kinds can be added anywhere.
    /// </summary>
    public enum ZoneKind
    {
        GameRefugeUnmarked,            // viltzon, not shown on the competition map
        GameRefugeOnMap,               // viltzon, shown as 709 without boundary line (not taped)
        GameRefugeTapedContinuous,     // viltzon, 709 with solid boundary line (continuous tape)
        GameRefugeTapedIntermittent,   // viltzon, 709 with dashed boundary line (intermittent tape)
        Parking,                       // parking: an area, or a line along a road
        Arena,
        Transport,
        NatureConsideration,           // speciell naturhänsyn
        AvoidControls,                 // undvik kontroller här
        PreferControls,                // lägg kontroller här
        GoodMobileCoverage,
        PoorMobileCoverage,
    }

    /// <summary>How the boundary of an out-of-bounds area (ISOM 2017-2 symbol 709) is drawn.</summary>
    public enum OutOfBoundsBoundary
    {
        None,       // no marking in the terrain
        Solid,      // continuous marking (tape) in the terrain
        Dashed,     // intermittent marking in the terrain
    }

    /// <summary>Geometry of a parking zone.</summary>
    public enum ParkingLayout
    {
        Area,               // a parking area
        LineParallel,       // cars parked along a road (längsparkering)
        LinePerpendicular,  // cars parked across, side by side along a road (tvärsparkering)
    }

    public static class ZoneKindInfo
    {
        /// <summary>
        /// True if the zone is out of bounds: competitors may not enter it, it is printed on the
        /// competition map as ISOM 709, and the shortest route has to go around it.
        /// </summary>
        public static bool IsOutOfBounds(ZoneKind kind)
        {
            return kind == ZoneKind.GameRefugeOnMap ||
                   kind == ZoneKind.GameRefugeTapedContinuous ||
                   kind == ZoneKind.GameRefugeTapedIntermittent;
        }

        /// <summary>
        /// True if the zone limits where courses may go even though it is not on the map.
        /// An unmarked game refuge must still be avoided by the course setter.
        /// </summary>
        public static bool BlocksCourses(ZoneKind kind)
        {
            return IsOutOfBounds(kind) || kind == ZoneKind.GameRefugeUnmarked;
        }

        /// <summary>True if this zone is printed on the competition map.</summary>
        public static bool IsPrintedOnCompetitionMap(ZoneKind kind)
        {
            return IsOutOfBounds(kind);
        }

        /// <summary>Boundary line of the printed 709 area.</summary>
        public static OutOfBoundsBoundary PrintedBoundary(ZoneKind kind)
        {
            switch (kind) {
                case ZoneKind.GameRefugeTapedContinuous: return OutOfBoundsBoundary.Solid;
                case ZoneKind.GameRefugeTapedIntermittent: return OutOfBoundsBoundary.Dashed;
                default: return OutOfBoundsBoundary.None;
            }
        }

        /// <summary>True if the zone boundary is taped in the terrain (counts in the tape list).</summary>
        public static bool IsTaped(ZoneKind kind)
        {
            return PrintedBoundary(kind) != OutOfBoundsBoundary.None;
        }

        /// <summary>Text used in files. Stable: never change.</summary>
        public static string ToFileText(ZoneKind kind)
        {
            switch (kind) {
                case ZoneKind.GameRefugeUnmarked: return "game-refuge-unmarked";
                case ZoneKind.GameRefugeOnMap: return "game-refuge-on-map";
                case ZoneKind.GameRefugeTapedContinuous: return "game-refuge-taped-continuous";
                case ZoneKind.GameRefugeTapedIntermittent: return "game-refuge-taped-intermittent";
                case ZoneKind.Parking: return "parking";
                case ZoneKind.Arena: return "arena";
                case ZoneKind.Transport: return "transport";
                case ZoneKind.NatureConsideration: return "nature-consideration";
                case ZoneKind.AvoidControls: return "avoid-controls";
                case ZoneKind.PreferControls: return "prefer-controls";
                case ZoneKind.GoodMobileCoverage: return "good-mobile-coverage";
                case ZoneKind.PoorMobileCoverage: return "poor-mobile-coverage";
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>Parses text from a file. Returns false for unknown text, so newer files still load.</summary>
        public static bool TryParseFileText(string text, out ZoneKind kind)
        {
            foreach (ZoneKind k in Enum.GetValues(typeof(ZoneKind))) {
                if (ToFileText(k) == text) {
                    kind = k;
                    return true;
                }
            }
            kind = ZoneKind.Arena;
            return false;
        }

        public static string ParkingLayoutToFileText(ParkingLayout layout)
        {
            switch (layout) {
                case ParkingLayout.Area: return "area";
                case ParkingLayout.LineParallel: return "parallel";
                case ParkingLayout.LinePerpendicular: return "perpendicular";
                default: throw new ArgumentOutOfRangeException(nameof(layout));
            }
        }

        public static bool TryParseParkingLayout(string text, out ParkingLayout layout)
        {
            foreach (ParkingLayout l in Enum.GetValues(typeof(ParkingLayout))) {
                if (ParkingLayoutToFileText(l) == text) {
                    layout = l;
                    return true;
                }
            }
            layout = ParkingLayout.Area;
            return false;
        }
    }

    /// <summary>
    /// A planning zone. Most zones are areas (a closed polygon). A parking zone laid out along
    /// a road is an open polyline instead.
    /// </summary>
    public class Zone
    {
        public int Id;
        public ZoneKind Kind;
        public PointF[] Points = new PointF[0];   // polygon (closing point not repeated) or polyline
        public ParkingLayout ParkingLayout = ParkingLayout.Area;  // only used when Kind is Parking
        public string Name = "";
        public string Comment = "";
        public string TapeType = "";              // e.g. "blå/gul"; only used for taped zones

        /// <summary>True if this zone is an open line rather than an area.</summary>
        public bool IsLine => Kind == ZoneKind.Parking && ParkingLayout != ParkingLayout.Area;

        public Zone Clone()
        {
            Zone z = (Zone)MemberwiseClone();
            z.Points = (PointF[])Points.Clone();
            return z;
        }
    }

    /// <summary>
    /// A start or finish that corridors can use. Usually it refers to a start or finish control
    /// of the event (ControlPointId), but before courses exist it can be a free point.
    /// </summary>
    public class CorridorTerminal
    {
        public int Id;
        public bool IsFinish;
        public PointF Location;
        public int ControlPointId;   // 0 if not tied to a control point of the event
        public string Name = "";

        // Start place data from an earlier version, where start places were corridor starts. Only
        // read, so it can be moved to the nearest PurplePen start (StartPlaces.Sync); never written.
        public string StartNumber = "";
        public string StartClasses = "";
        public List<PointF> Via = new List<PointF>();
        public double? OtherStagesMeters;

        public bool HasOldStartPlace => !IsFinish && (!string.IsNullOrWhiteSpace(StartNumber) || !string.IsNullOrWhiteSpace(StartClasses));

        public CorridorTerminal Clone()
        {
            CorridorTerminal t = (CorridorTerminal)MemberwiseClone();
            t.Via = new List<PointF>(Via);
            return t;
        }
    }

    /// <summary>
    /// A start place of the event: one of PurplePen's own starts (a control of kind start), with
    /// its number ("3", "6a"), name (Chalmers), the classes that start there, and the walk from the
    /// arena drawn through the bend points in Via (none: as the crow flies). OtherStagesMeters is
    /// the walk to this start on the other stages of the week; null if not known. Location is the
    /// start's place on the map, kept up to date from the event.
    /// </summary>
    public class StartPlace
    {
        public int ControlId;
        public string Number = "";
        public string Name = "";
        public string Classes = "";
        public List<PointF> Via = new List<PointF>();
        public double? OtherStagesMeters;
        public PointF Location;

        public bool HasNumber => !string.IsNullOrWhiteSpace(Number);

        public StartPlace Clone()
        {
            StartPlace s = (StartPlace)MemberwiseClone();
            s.Via = new List<PointF>(Via);
            return s;
        }
    }

    /// <summary>Kinds of function place: things placed roughly in the terrain during planning.</summary>
    public enum FacilityKind { Liquids, Radio, MapExchange, FirstAid, Other }

    /// <summary>
    /// A function place ("funktionsplats"): an approximate place for liquids, a radio control,
    /// map exchange, first aid and so on. Shown on screen and on the planning map, never on the
    /// competition map.
    /// </summary>
    public class Facility
    {
        public int Id;
        public FacilityKind Kind = FacilityKind.Liquids;
        public PointF Location;
        public string Name = "";

        public Facility Clone() => (Facility)MemberwiseClone();

        public static string FileText(FacilityKind kind)
        {
            switch (kind) {
                case FacilityKind.Liquids: return "liquids";
                case FacilityKind.Radio: return "radio";
                case FacilityKind.MapExchange: return "map-exchange";
                case FacilityKind.FirstAid: return "first-aid";
                default: return "other";
            }
        }

        public static FacilityKind ParseFileText(string text)
        {
            foreach (FacilityKind k in Enum.GetValues(typeof(FacilityKind)))
                if (FileText(k) == text) return k;
            return FacilityKind.Other;
        }
    }

    /// <summary>
    /// A corridor ("stråk"): an elongated area that courses of one difficulty level must stay in.
    /// A level can have several corridors, overlapping, crossing or separate, and each corridor
    /// can use any combination of the available starts and finishes.
    /// </summary>
    public class Corridor
    {
        public int Id;
        public string Name = "";
        public DifficultyLevel Level = DifficultyLevel.White;
        public PointF[] Points = new PointF[0];   // polygon, closing point not repeated
        public List<int> StartIds = new List<int>();     // CorridorTerminal ids
        public List<int> FinishIds = new List<int>();    // CorridorTerminal ids
        public bool Hidden;

        public Corridor Clone()
        {
            Corridor c = (Corridor)MemberwiseClone();
            c.Points = (PointF[])Points.Clone();
            c.StartIds = new List<int>(StartIds);
            c.FinishIds = new List<int>(FinishIds);
            return c;
        }
    }

    /// <summary>
    /// A competition class with its difficulty level, and the course it runs. The level belongs
    /// to the class, not to its name, so open classes can be renamed freely.
    /// </summary>
    public class ZoneClass
    {
        public int Id;
        public string Name = "";
        public DifficultyLevel Level = DifficultyLevel.White;
        public int CourseId;          // Id of the PurplePen course; 0 when no course is chosen yet
        public double? TargetKm;      // own target course length in km; null = from the km-time table

        public ZoneClass Clone() => (ZoneClass)MemberwiseClone();
    }

    public enum ZoneObjectKind { Zone, Corridor, Terminal, Facility, StartRoute }

    /// <summary>Refers to one zone, corridor, or start or finish.</summary>
    public struct ZoneObjectRef
    {
        public readonly ZoneObjectKind Kind;
        public readonly int Id;

        public ZoneObjectRef(ZoneObjectKind kind, int id)
        {
            Kind = kind;
            Id = id;
        }

        public override string ToString() => $"{Kind} {Id}";
    }

    /// <summary>
    /// All zone and corridor data of an event. Kept apart from the rest of the event so that
    /// the fork touches as little of the original code as possible.
    /// </summary>
    public class ZoneData
    {
        public List<Zone> Zones = new List<Zone>();
        public List<Corridor> Corridors = new List<Corridor>();
        public List<CorridorTerminal> Terminals = new List<CorridorTerminal>();
        public List<ZoneClass> Classes = new List<ZoneClass>();
        public KmTimeSettings KmTime = new KmTimeSettings();
        public List<ManualTapeItem> ManualTape = new List<ManualTapeItem>();   // e.g. the finish funnel
        public List<Facility> Facilities = new List<Facility>();
        public RadioRules RadioRules = RadioRules.CreateDefault();
        public StartPlaceRules StartRules = StartPlaceRules.CreateDefault();
        public List<StartPlace> StartPlaces = new List<StartPlace>();

        public bool IsEmpty => Zones.Count == 0 && Corridors.Count == 0 && Terminals.Count == 0 && Classes.Count == 0 && KmTime.IsDefault
                               && ManualTape.Count == 0 && Facilities.Count == 0 && RadioRules.IsDefault && StartRules.IsDefault && StartPlaces.Count == 0;

        public StartPlace FindStartPlace(int controlId) => StartPlaces.FirstOrDefault(s => s.ControlId == controlId);

        /// <summary>The difficulty levels of the classes that run a course (empty if none).</summary>
        public List<DifficultyLevel> LevelsOfCourse(int courseId)
        {
            return Classes.Where(c => c.CourseId == courseId && courseId != 0).Select(c => c.Level).Distinct().OrderBy(l => l).ToList();
        }

        /// <summary>
        /// Names of the classes that run a course, joined with ", " in the order of the class list,
        /// or null if no class is linked to it. Used as the second title line of the control descriptions.
        /// </summary>
        public string ClassNamesOfCourse(int courseId)
        {
            List<string> names = Classes.Where(c => c.CourseId == courseId && courseId != 0 && !string.IsNullOrWhiteSpace(c.Name))
                                        .Select(c => c.Name.Trim()).Distinct().ToList();
            return names.Count == 0 ? null : string.Join(", ", names);
        }

        public int NextId()
        {
            int max = 0;
            foreach (Zone z in Zones) max = Math.Max(max, z.Id);
            foreach (Corridor c in Corridors) max = Math.Max(max, c.Id);
            foreach (CorridorTerminal t in Terminals) max = Math.Max(max, t.Id);
            foreach (ZoneClass c in Classes) max = Math.Max(max, c.Id);
            foreach (Facility f in Facilities) max = Math.Max(max, f.Id);
            return max + 1;
        }

        public CorridorTerminal FindTerminal(int id) => Terminals.FirstOrDefault(t => t.Id == id);

        public Facility FindFacility(int id) => Facilities.FirstOrDefault(f => f.Id == id);

        public IEnumerable<Corridor> CorridorsOfLevel(DifficultyLevel level) => Corridors.Where(c => c.Level == level);

        /// <summary>
        /// Zones that competitors may not enter. The shortest route goes around these.
        /// </summary>
        public IEnumerable<Zone> OutOfBoundsZones() => Zones.Where(z => !z.IsLine && ZoneKindInfo.IsOutOfBounds(z.Kind));

        /// <summary>
        /// Zones that courses should keep out of: out-of-bounds zones and unmarked game refuges.
        /// An unmarked game refuge does not stop competitors (they don't know about it), so it
        /// does not change the shortest route, but controls and legs there give a warning.
        /// </summary>
        public IEnumerable<Zone> ZonesCoursesMustAvoid() => Zones.Where(z => !z.IsLine && ZoneKindInfo.BlocksCourses(z.Kind));

        /// <summary>
        /// The starts and finishes that lie inside (or on the edge of) a corridor. A new corridor
        /// gets these automatically; the list can be changed afterwards.
        /// </summary>
        public void AttachTerminalsInside(Corridor corridor)
        {
            foreach (CorridorTerminal t in Terminals) {
                if (ZoneGeometry.Locate(t.Location, corridor.Points) == PointLocation.Outside)
                    continue;
                List<int> list = t.IsFinish ? corridor.FinishIds : corridor.StartIds;
                if (!list.Contains(t.Id))
                    list.Add(t.Id);
            }
        }

        /// <summary>Adds a start or finish to every corridor it lies inside (or on the edge of).</summary>
        public void AttachToCorridorsAround(CorridorTerminal terminal)
        {
            foreach (Corridor c in Corridors) {
                if (ZoneGeometry.Locate(terminal.Location, c.Points) == PointLocation.Outside)
                    continue;
                List<int> list = terminal.IsFinish ? c.FinishIds : c.StartIds;
                if (!list.Contains(terminal.Id))
                    list.Add(terminal.Id);
            }
        }

        /// <summary>
        /// Finds the object at a point, for clicking on the map. Starts and finishes come first,
        /// then lines (parking along a road), then the smallest zone or corridor that contains the
        /// point, so that a small zone inside a large corridor can be picked. tolerance is in map mm.
        /// Returns null if nothing is there.
        /// </summary>
        /// <param name="includeFacilities">False when function places are hidden, so they can't be picked.</param>
        public ZoneObjectRef? FindObjectAt(PointF point, float tolerance, bool includeFacilities = true)
        {
            CorridorTerminal terminal = Terminals
                .Where(t => ZoneGeometry.Distance(t.Location, point) <= tolerance)
                .OrderBy(t => ZoneGeometry.Distance(t.Location, point))
                .FirstOrDefault();
            if (terminal != null)
                return new ZoneObjectRef(ZoneObjectKind.Terminal, terminal.Id);

            // The walk from the arena to a start place.
            foreach (StartPlace sp in StartPlaces.Where(s => s.HasNumber)) {
                PointF[] route = Zones_StartPlaces.RouteFor(this, sp);
                if (route != null && Enumerable.Range(0, route.Length - 1).Any(i => ZoneGeometry.DistanceToSegment(point, route[i], route[i + 1]) <= tolerance))
                    return new ZoneObjectRef(ZoneObjectKind.StartRoute, sp.ControlId);
            }

            if (includeFacilities) {
                // Anywhere in the ring counts, however far the view is zoomed in.
                float facilityTolerance = Math.Max(tolerance, ZoneDrawing.FacilityRadius);
                Facility facility = Facilities
                    .Where(f => ZoneGeometry.Distance(f.Location, point) <= facilityTolerance)
                    .OrderBy(f => ZoneGeometry.Distance(f.Location, point))
                    .FirstOrDefault();
                if (facility != null)
                    return new ZoneObjectRef(ZoneObjectKind.Facility, facility.Id);
            }

            Zone line = Zones.Where(z => z.IsLine)
                .Select(z => new { z, d = DistanceToPolyline(point, z.Points) })
                .Where(x => x.d <= tolerance)
                .OrderBy(x => x.d)
                .Select(x => x.z)
                .FirstOrDefault();
            if (line != null)
                return new ZoneObjectRef(ZoneObjectKind.Zone, line.Id);

            var areas = Zones.Where(z => !z.IsLine && z.Points.Length >= 3)
                    .Select(z => new { r = new ZoneObjectRef(ZoneObjectKind.Zone, z.Id), pts = z.Points })
                .Concat(Corridors.Where(c => c.Points.Length >= 3)
                    .Select(c => new { r = new ZoneObjectRef(ZoneObjectKind.Corridor, c.Id), pts = c.Points }))
                .Where(x => ZoneGeometry.Locate(point, x.pts) != PointLocation.Outside)
                .OrderBy(x => ZoneGeometry.Area(x.pts));
            return areas.Select(x => (ZoneObjectRef?)x.r).FirstOrDefault();
        }

        /// <summary>
        /// The corners of an object: a zone's or corridor's points, or the one point of a start or
        /// finish. A copy, or null if the object doesn't exist.
        /// </summary>
        public PointF[] GetPoints(ZoneObjectRef obj)
        {
            switch (obj.Kind) {
                case ZoneObjectKind.Zone:
                    return Zones.FirstOrDefault(z => z.Id == obj.Id)?.Points.ToArray();
                case ZoneObjectKind.Corridor:
                    return Corridors.FirstOrDefault(c => c.Id == obj.Id)?.Points.ToArray();
                case ZoneObjectKind.Terminal:
                    CorridorTerminal t = FindTerminal(obj.Id);
                    return t == null ? null : new[] { t.Location };
                case ZoneObjectKind.Facility:
                    Facility f = FindFacility(obj.Id);
                    return f == null ? null : new[] { f.Location };
                case ZoneObjectKind.StartRoute:
                    StartPlace st = FindStartPlace(obj.Id);
                    return st == null ? null : Zones_StartPlaces.RouteFor(this, st);
                default:
                    return null;
            }
        }

        /// <summary>The corner of an object nearest to a point, within tolerance (map mm); -1 if none.</summary>
        /// <summary>
        /// Inserts a corner so that it gets the given index (between the corners index-1 and index).
        /// Works for zones, corridors and the walks to start places. False if it can't be done.
        /// </summary>
        public bool InsertCorner(ZoneObjectRef obj, int index, PointF location)
        {
            switch (obj.Kind) {
                case ZoneObjectKind.Zone: {
                    Zone z = Zones.FirstOrDefault(x => x.Id == obj.Id);
                    if (z == null || index < 1 || index > z.Points.Length) return false;
                    List<PointF> points = z.Points.ToList();
                    points.Insert(index, location);
                    z.Points = points.ToArray();
                    return true;
                }
                case ZoneObjectKind.Corridor: {
                    Corridor c = Corridors.FirstOrDefault(x => x.Id == obj.Id);
                    if (c == null || index < 1 || index > c.Points.Length) return false;
                    List<PointF> points = c.Points.ToList();
                    points.Insert(index, location);
                    c.Points = points.ToArray();
                    return true;
                }
                case ZoneObjectKind.StartRoute: {
                    StartPlace t = FindStartPlace(obj.Id);
                    if (t == null || index < 1 || index > t.Via.Count + 1) return false;
                    t.Via.Insert(index - 1, location);
                    return true;
                }
                default:
                    return false;
            }
        }

        /// <summary>
        /// The edge of an object nearest a point, within tolerance: the index of the corner a new
        /// corner there would get (1 for the edge between corners 0 and 1). -1 if none.
        /// Closed shapes include the edge from the last corner back to the first.
        /// </summary>
        public int FindEdge(ZoneObjectRef obj, PointF point, float tolerance)
        {
            PointF[] points = GetPoints(obj);
            if (points == null || points.Length < 2 || obj.Kind == ZoneObjectKind.Terminal || obj.Kind == ZoneObjectKind.Facility)
                return -1;
            bool closed = obj.Kind == ZoneObjectKind.Corridor || (obj.Kind == ZoneObjectKind.Zone && !(Zones.FirstOrDefault(z => z.Id == obj.Id)?.IsLine ?? true));
            int edges = closed ? points.Length : points.Length - 1;
            int best = -1;
            double bestDistance = tolerance;
            for (int i = 0; i < edges; ++i) {
                double d = ZoneGeometry.DistanceToSegment(point, points[i], points[(i + 1) % points.Length]);
                if (d <= bestDistance) {
                    best = i + 1;
                    bestDistance = d;
                }
            }
            return best;
        }

        public int FindCorner(ZoneObjectRef obj, PointF point, float tolerance)
        {
            PointF[] points = GetPoints(obj);
            if (points == null)
                return -1;
            int best = -1;
            double bestDistance = tolerance;
            for (int i = 0; i < points.Length; ++i) {
                double d = ZoneGeometry.Distance(points[i], point);
                if (d <= bestDistance) {
                    best = i;
                    bestDistance = d;
                }
            }
            return best;
        }

        /// <summary>Moves one corner of an object (for a start or finish: the point itself). Returns false if there is no such corner.</summary>
        public bool MoveCorner(ZoneObjectRef obj, int index, PointF newLocation)
        {
            switch (obj.Kind) {
                case ZoneObjectKind.Zone:
                    Zone z = Zones.FirstOrDefault(x => x.Id == obj.Id);
                    if (z == null || index < 0 || index >= z.Points.Length) return false;
                    z.Points[index] = newLocation;
                    return true;
                case ZoneObjectKind.Corridor:
                    Corridor c = Corridors.FirstOrDefault(x => x.Id == obj.Id);
                    if (c == null || index < 0 || index >= c.Points.Length) return false;
                    c.Points[index] = newLocation;
                    return true;
                case ZoneObjectKind.Terminal:
                    CorridorTerminal t = FindTerminal(obj.Id);
                    if (t == null || index != 0) return false;
                    t.Location = newLocation;
                    return true;
                case ZoneObjectKind.Facility:
                    Facility f = FindFacility(obj.Id);
                    if (f == null || index != 0) return false;
                    f.Location = newLocation;
                    return true;
                case ZoneObjectKind.StartRoute:
                    // Only the bend points move; the ends follow the arena and the start.
                    StartPlace st = FindStartPlace(obj.Id);
                    if (st == null || index < 1 || index > st.Via.Count) return false;
                    st.Via[index - 1] = newLocation;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Removes a zone, corridor, or start or finish. Returns false if it isn't there.</summary>
        public bool Remove(ZoneObjectRef obj)
        {
            switch (obj.Kind) {
                case ZoneObjectKind.Zone:
                    return Zones.RemoveAll(z => z.Id == obj.Id) > 0;
                case ZoneObjectKind.Corridor:
                    return Corridors.RemoveAll(c => c.Id == obj.Id) > 0;
                case ZoneObjectKind.Terminal:
                    if (Terminals.RemoveAll(t => t.Id == obj.Id) == 0)
                        return false;
                    foreach (Corridor c in Corridors) {
                        c.StartIds.Remove(obj.Id);
                        c.FinishIds.Remove(obj.Id);
                    }
                    return true;
                case ZoneObjectKind.Facility:
                    return Facilities.RemoveAll(f => f.Id == obj.Id) > 0;
                case ZoneObjectKind.StartRoute:
                    // Removing the walk makes it straight again (as the crow flies).
                    StartPlace st = FindStartPlace(obj.Id);
                    if (st == null) return false;
                    st.Via.Clear();
                    return true;
                default:
                    return false;
            }
        }

        static double DistanceToPolyline(PointF p, PointF[] points)
        {
            double best = double.MaxValue;
            for (int i = 1; i < points.Length; ++i)
                best = Math.Min(best, ZoneGeometry.DistanceToSegment(p, points[i - 1], points[i]));
            return best;
        }

        public ZoneData Clone()
        {
            ZoneData d = new ZoneData();
            d.Zones = Zones.Select(z => z.Clone()).ToList();
            d.Corridors = Corridors.Select(c => c.Clone()).ToList();
            d.Terminals = Terminals.Select(t => t.Clone()).ToList();
            d.Classes = Classes.Select(c => c.Clone()).ToList();
            d.KmTime = KmTime.Clone();
            d.ManualTape = ManualTape.Select(m => m.Clone()).ToList();
            d.Facilities = Facilities.Select(f => f.Clone()).ToList();
            d.RadioRules = RadioRules.Clone();
            d.StartRules = StartRules.Clone();
            d.StartPlaces = StartPlaces.Select(s => s.Clone()).ToList();
            return d;
        }
    }
}
