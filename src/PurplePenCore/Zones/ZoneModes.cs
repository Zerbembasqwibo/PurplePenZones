// Zones and corridors for PurplePen (PurplePenZones fork).
// Map modes for zones and corridors: drawing an area or a line, placing a start or finish,
// and removing an object by clicking it. ZoneCommands starts them.
//
// Drawing works like PurplePen's own out-of-bounds tool: press, drag to the next corner and
// release, once for each side; a click without dragging finishes, and so does ending a side
// at the first corner.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using PurplePen.MapModel;

namespace PurplePen.Zones
{
    /// <summary>Draws a polygon (zone or corridor) or a line (parking along a road).</summary>
    public class ZoneDrawMode : BaseMode
    {
        const float CLOSEDISTANCE = 5F;          // pixel distance to consider closing the polygon.

        readonly Controller controller;
        readonly UndoMgr undoMgr;
        readonly bool isArea;
        readonly string commandName;
        readonly Func<PointF[], int> createObject;   // called inside an undoable command
        readonly float courseObjRatio;
        readonly CourseAppearance appearance;

        readonly List<PointF> points = new List<PointF>();
        int numberFixedPoints = 0;
        BoundaryCourseObj highlight;

        public ZoneDrawMode(Controller controller, bool isArea, string commandName, Func<PointF[], int> createObject)
        {
            this.controller = controller;
            this.undoMgr = controller.GetUndoMgr();
            this.isArea = isArea;
            this.commandName = commandName;
            this.createObject = createObject;
            this.appearance = controller.GetCourseAppearance();
            this.courseObjRatio = 1.0F;   // only sets the width of the outline while drawing
        }

        public override string StatusText => StatusBarText.AddingLineArea;

        public override MousePointerShape GetMouseCursor(Pane pane, PointF location, float pixelSize)
        {
            return pane == Pane.Map ? MousePointerShape.Cross : MousePointerShape.Arrow;
        }

        public override IMapViewerHighlight[] GetHighlights(Pane pane)
        {
            if (pane == Pane.Map && highlight != null)
                return new CourseObj[] { highlight };
            return null;
        }

        public override DragAction LeftButtonDown(Pane pane, PointF location, float pixelSize, ref bool displayUpdateNeeded)
        {
            if (pane != Pane.Map)
                return DragAction.None;

            if (numberFixedPoints == 0)
                AddFixedPoint(location);

            displayUpdateNeeded = true;
            return DragAction.DelayedDrag;
        }

        public override void LeftButtonDrag(Pane pane, PointF location, PointF locationStart, float pixelSize, ref bool displayUpdateNeeded)
        {
            AddUnfixedPoint(location);
            displayUpdateNeeded = true;
        }

        public override async Task<bool> LeftButtonEndDrag(Pane pane, PointF location, PointF locationStart, float pixelSize)
        {
            if (isArea && numberFixedPoints >= 3 && ZoneGeometry.Distance(location, points[0]) < pixelSize * CLOSEDISTANCE) {
                // Ended at the first corner: the area is closed.
                CreateObject();
                controller.DefaultCommandMode();
            }
            else {
                AddFixedPoint(location);
            }
            return true;
        }

        public override async Task<bool> LeftButtonClick(Pane pane, PointF location, float pixelSize)
        {
            if (pane != Pane.Map)
                return false;

            CreateObject();
            controller.DefaultCommandMode();
            return true;
        }

        void AddFixedPoint(PointF newPoint)
        {
            AddUnfixedPoint(newPoint);
            ++numberFixedPoints;
        }

        void AddUnfixedPoint(PointF newPoint)
        {
            if (numberFixedPoints > points.Count - 1)
                points.Add(newPoint);
            else
                points[numberFixedPoints] = newPoint;

            if (points.Count >= 2)
                highlight = new BoundaryCourseObj(Id<Special>.None, courseObjRatio, appearance, new SymPath(points.ToArray()));
        }

        // Creates the object if there are enough points: 3 for an area, 2 for a line.
        bool CreateObject()
        {
            if (numberFixedPoints < 2 || (isArea && numberFixedPoints < 3))
                return false;

            undoMgr.BeginCommand(7101, commandName);
            try {
                createObject(points.GetRange(0, numberFixedPoints).ToArray());
            }
            finally {
                undoMgr.EndCommand(7101);
            }
            return true;
        }
    }

    /// <summary>Places a start or finish for corridors with one click.</summary>
    public class ZoneTerminalMode : BaseMode
    {
        readonly Controller controller;
        readonly bool isFinish;

        public ZoneTerminalMode(Controller controller, bool isFinish)
        {
            this.controller = controller;
            this.isFinish = isFinish;
        }

        public override string StatusText => StatusBarText.AddingObject;

        public override MousePointerShape GetMouseCursor(Pane pane, PointF location, float pixelSize)
        {
            return pane == Pane.Map ? MousePointerShape.Cross : MousePointerShape.Arrow;
        }

        public override DragAction LeftButtonDown(Pane pane, PointF location, float pixelSize, ref bool displayUpdateNeeded)
        {
            return pane == Pane.Map ? DragAction.DelayedMapPan : DragAction.None;
        }

        public override async Task<bool> LeftButtonClick(Pane pane, PointF location, float pixelSize)
        {
            if (pane != Pane.Map)
                return false;

            UndoMgr undoMgr = controller.GetUndoMgr();
            undoMgr.BeginCommand(7102, CommandNameText.AddObject);
            try {
                controller.GetEventDB().Zones.AddTerminalToCorridorsAround(new CorridorTerminal {
                    IsFinish = isFinish, Location = location
                });
            }
            finally {
                undoMgr.EndCommand(7102);
            }

            controller.DefaultCommandMode();
            return false;
        }
    }

    /// <summary>Adds a function place (liquids, radio, ...) where the map is clicked.</summary>
    public class ZoneFacilityMode : BaseMode
    {
        readonly Controller controller;
        readonly FacilityKind kind;

        public ZoneFacilityMode(Controller controller, FacilityKind kind)
        {
            this.controller = controller;
            this.kind = kind;
        }

        public override string StatusText => $"Klicka där funktionsplatsen ({ZoneInfo.FacilityKindName(kind).ToLower(System.Globalization.CultureInfo.GetCultureInfo("sv-SE"))}) ska ligga. Esc avbryter.";

        public override MousePointerShape GetMouseCursor(Pane pane, PointF location, float pixelSize)
        {
            return pane == Pane.Map ? MousePointerShape.Cross : MousePointerShape.Arrow;
        }

        public override DragAction LeftButtonDown(Pane pane, PointF location, float pixelSize, ref bool displayUpdateNeeded)
        {
            return pane == Pane.Map ? DragAction.DelayedMapPan : DragAction.None;
        }

        public override async Task<bool> LeftButtonClick(Pane pane, PointF location, float pixelSize)
        {
            if (pane != Pane.Map)
                return false;

            UndoMgr undoMgr = controller.GetUndoMgr();
            undoMgr.BeginCommand(7109, CommandNameText.AddObject);
            try {
                controller.GetEventDB().Zones.AddFacility(new Facility { Kind = kind, Location = location });
            }
            finally {
                undoMgr.EndCommand(7109);
            }

            controller.DefaultCommandMode();
            return false;
        }
    }

    /// <summary>Removes the zone, corridor, or start or finish that is clicked. The object under the pointer is outlined.</summary>
    public class ZoneDeleteMode : BaseMode
    {
        const float HITDISTANCE = 6F;     // pixels

        readonly Controller controller;
        readonly CourseAppearance appearance;
        readonly float courseObjRatio;
        BoundaryCourseObj highlight;
        ZoneObjectRef? highlighted;

        public ZoneDeleteMode(Controller controller)
        {
            this.controller = controller;
            this.appearance = controller.GetCourseAppearance();
            this.courseObjRatio = 1.0F;   // only sets the width of the outline while drawing
        }

        public override string StatusText => "Klicka på den zon, det stråk, den start, det mål eller den funktionsplats som ska tas bort. Esc avbryter.";

        ZoneStore Store => controller.GetEventDB().Zones;

        public override MousePointerShape GetMouseCursor(Pane pane, PointF location, float pixelSize)
        {
            return pane == Pane.Map ? MousePointerShape.Cross : MousePointerShape.Arrow;
        }

        public override IMapViewerHighlight[] GetHighlights(Pane pane)
        {
            if (pane == Pane.Map && highlight != null)
                return new CourseObj[] { highlight };
            return null;
        }

        public override void MouseMoved(Pane pane, PointF location, float pixelSize, ref bool displayUpdateNeeded)
        {
            if (pane != Pane.Map)
                return;

            ZoneObjectRef? hit = Store.FindObjectAt(location, pixelSize * HITDISTANCE);
            if (Nullable.Equals(hit, highlighted))
                return;

            highlighted = hit;
            highlight = hit.HasValue ? CreateOutline(hit.Value) : null;
            displayUpdateNeeded = true;
        }

        BoundaryCourseObj CreateOutline(ZoneObjectRef obj)
        {
            PointF[] outline = null;
            switch (obj.Kind) {
                case ZoneObjectKind.Zone:
                    Zone zone = Store.GetZone(obj.Id);
                    if (zone != null)
                        outline = zone.IsLine ? zone.Points : Closed(zone.Points);
                    break;
                case ZoneObjectKind.Corridor:
                    Corridor corridor = Store.GetCorridor(obj.Id);
                    if (corridor != null)
                        outline = Closed(corridor.Points);
                    break;
                case ZoneObjectKind.StartRoute:
                    outline = Store.Data.GetPoints(obj);
                    break;
                case ZoneObjectKind.Terminal:
                case ZoneObjectKind.Facility:
                    PointF[] point = Store.Data.GetPoints(obj);
                    float radius = obj.Kind == ZoneObjectKind.Terminal ? 3.5F : ZoneDrawing.FacilityRadius + 1;
                    if (point != null)
                        outline = Enumerable.Range(0, 17).Select(i => new PointF(
                            point[0].X + radius * (float)Math.Cos(i * Math.PI / 8),
                            point[0].Y + radius * (float)Math.Sin(i * Math.PI / 8))).ToArray();
                    break;
            }
            if (outline == null || outline.Length < 2)
                return null;
            return new BoundaryCourseObj(Id<Special>.None, courseObjRatio, appearance, new SymPath(outline));
        }

        static PointF[] Closed(PointF[] polygon)
        {
            return polygon.Length == 0 ? polygon : polygon.Concat(new[] { polygon[0] }).ToArray();
        }

        public override DragAction LeftButtonDown(Pane pane, PointF location, float pixelSize, ref bool displayUpdateNeeded)
        {
            return pane == Pane.Map ? DragAction.DelayedMapPan : DragAction.None;
        }

        public override async Task<bool> LeftButtonClick(Pane pane, PointF location, float pixelSize)
        {
            if (pane != Pane.Map)
                return false;

            ZoneObjectRef? hit = Store.FindObjectAt(location, pixelSize * HITDISTANCE);
            if (!hit.HasValue)
                return false;    // nothing there: stay in this mode

            UndoMgr undoMgr = controller.GetUndoMgr();
            undoMgr.BeginCommand(7103, CommandNameText.DeleteObject);
            try {
                Store.Remove(hit.Value);
            }
            finally {
                undoMgr.EndCommand(7103);
            }

            controller.DefaultCommandMode();
            return false;
        }
    }

    /// <summary>
    /// Changes the shape of zones and corridors, and moves starts and finishes. Click an object
    /// to select it: its corners get handles that can be dragged. A start or finish is dragged
    /// directly. Right-click (or, when started for properties, left-click) opens the properties
    /// of the object under the pointer. Hovering shows an information box.
    /// </summary>
    public class ZoneEditMode : BaseMode
    {
        const float HITDISTANCE = 6F;     // pixels
        const float HANDLESIZE = 4F;      // pixels, half the side of a handle

        readonly Controller controller;
        readonly Func<ZoneObjectRef, Task> showProperties;   // may be null
        readonly bool clickOpensProperties;
        readonly CourseAppearance appearance;

        ZoneObjectRef? selected;
        ZoneObjectRef? hovered;
        int dragCorner = -1;
        bool dragInserts;                 // the dragged corner is new, made by dragging an edge
        PointF[] dragPoints;              // points of the selected object while a corner is dragged
        float lastPixelSize = 0.1F;

        public ZoneEditMode(Controller controller, Func<ZoneObjectRef, Task> showProperties, bool clickOpensProperties)
        {
            this.controller = controller;
            this.showProperties = showProperties;
            this.clickOpensProperties = clickOpensProperties;
            this.appearance = controller.GetCourseAppearance();
        }

        ZoneStore Store => controller.GetEventDB().Zones;

        public override string StatusText => clickOpensProperties
            ? "Klicka på en zon, ett stråk, en start eller ett mål för att ändra egenskaperna. Esc avslutar."
            : "Klicka på en zon, ett stråk eller en startväg och dra i hörnen, eller i en kant för ett nytt hörn. Starter och mål dras direkt. Högerklick: egenskaper. Esc avslutar.";

        public override MousePointerShape GetMouseCursor(Pane pane, PointF location, float pixelSize)
        {
            if (pane != Pane.Map)
                return MousePointerShape.Arrow;
            if (!clickOpensProperties && CornerAt(location, pixelSize) >= 0)
                return MousePointerShape.MoveHandle;
            return MousePointerShape.Arrow;
        }

        // The corner of the selected object at a point, or for a start or finish under the
        // pointer, 0. -1 if none.
        int CornerAt(PointF location, float pixelSize)
        {
            ZoneData data = Store.Data;
            if (selected.HasValue) {
                int corner = data.FindCorner(selected.Value, location, pixelSize * HITDISTANCE);
                if (corner >= 0)
                    return corner;
            }
            return -1;
        }

        public override IMapViewerHighlight[] GetHighlights(Pane pane)
        {
            if (pane != Pane.Map)
                return null;

            List<CourseObj> highlights = new List<CourseObj>();
            if (hovered.HasValue && !Nullable.Equals(hovered, selected))
                AddOutline(highlights, hovered.Value, Store.Data.GetPoints(hovered.Value), false);
            if (selected.HasValue)
                AddOutline(highlights, selected.Value, dragPoints ?? Store.Data.GetPoints(selected.Value), !clickOpensProperties);
            return highlights.Count > 0 ? highlights.ToArray() : null;
        }

        void AddOutline(List<CourseObj> highlights, ZoneObjectRef obj, PointF[] points, bool withHandles)
        {
            if (points == null || points.Length == 0)
                return;

            bool closed = obj.Kind == ZoneObjectKind.Corridor ||
                          (obj.Kind == ZoneObjectKind.Zone && !(Store.GetZone(obj.Id)?.IsLine ?? false));
            if (obj.Kind == ZoneObjectKind.Terminal || obj.Kind == ZoneObjectKind.Facility)
                highlights.Add(Outline(Square(points[0], obj.Kind == ZoneObjectKind.Terminal ? 3.5F : ZoneDrawing.FacilityRadius + 1)));
            else
                highlights.Add(Outline(closed ? points.Concat(new[] { points[0] }).ToArray() : points));

            if (withHandles) {
                float h = HANDLESIZE * lastPixelSize;
                foreach (PointF p in points)
                    highlights.Add(Outline(Square(p, h)));
            }
        }

        BoundaryCourseObj Outline(PointF[] points)
        {
            return new BoundaryCourseObj(Id<Special>.None, 1.0F, appearance, new SymPath(points));
        }

        static PointF[] Square(PointF c, float h)
        {
            return new[] { new PointF(c.X - h, c.Y - h), new PointF(c.X + h, c.Y - h), new PointF(c.X + h, c.Y + h),
                           new PointF(c.X - h, c.Y + h), new PointF(c.X - h, c.Y - h) };
        }

        public override void MouseMoved(Pane pane, PointF location, float pixelSize, ref bool displayUpdateNeeded)
        {
            if (pane != Pane.Map)
                return;
            if (pixelSize != lastPixelSize) {
                lastPixelSize = pixelSize;
                displayUpdateNeeded = true;
            }

            ZoneObjectRef? hit = Store.FindObjectAt(location, pixelSize * HITDISTANCE);
            if (!Nullable.Equals(hit, hovered)) {
                hovered = hit;
                displayUpdateNeeded = true;
            }
        }

        public override bool GetToolTip(Pane pane, PointF location, float pixelSize, out string tipText, out string titleText)
        {
            tipText = titleText = null;
            if (pane != Pane.Map)
                return false;

            ZoneObjectRef? hit = Store.FindObjectAt(location, pixelSize * HITDISTANCE);
            if (!hit.HasValue)
                return false;
            return ZoneInfo.Describe(Store.Data, hit.Value, controller.MapScale, new ParkingSettings(), out titleText, out tipText);
        }

        public override DragAction LeftButtonDown(Pane pane, PointF location, float pixelSize, ref bool displayUpdateNeeded)
        {
            if (pane != Pane.Map)
                return DragAction.None;
            lastPixelSize = pixelSize;

            if (!clickOpensProperties) {
                // A start, finish or function place under the pointer can be dragged straight away.
                ZoneObjectRef? hit = Store.FindObjectAt(location, pixelSize * HITDISTANCE);
                if (hit.HasValue && (hit.Value.Kind == ZoneObjectKind.Terminal || hit.Value.Kind == ZoneObjectKind.Facility) && !Nullable.Equals(hit, selected)) {
                    selected = hit;
                    displayUpdateNeeded = true;
                }

                // A walk to a start place can be dragged straight away, to bend it.
                if (hit.HasValue && hit.Value.Kind == ZoneObjectKind.StartRoute && !Nullable.Equals(hit, selected)) {
                    selected = hit;
                    displayUpdateNeeded = true;
                }

                int corner = CornerAt(location, pixelSize);
                if (corner >= 0 && !(selected.Value.Kind == ZoneObjectKind.StartRoute && (corner == 0 || corner == Store.Data.GetPoints(selected.Value).Length - 1))) {
                    dragCorner = corner;
                    dragInserts = false;
                    dragPoints = Store.Data.GetPoints(selected.Value);
                    return DragAction.ImmediateDrag;
                }

                // Dragging an edge of the selected zone, corridor or walk makes a new corner there.
                if (selected.HasValue && corner < 0) {
                    int edge = Store.Data.FindEdge(selected.Value, location, pixelSize * HITDISTANCE);
                    if (edge > 0) {
                        List<PointF> points = Store.Data.GetPoints(selected.Value).ToList();
                        points.Insert(edge, location);
                        dragPoints = points.ToArray();
                        dragCorner = edge;
                        dragInserts = true;
                        return DragAction.ImmediateDrag;
                    }
                }
            }
            return DragAction.DelayedMapPan;
        }

        public override void LeftButtonDrag(Pane pane, PointF location, PointF locationStart, float pixelSize, ref bool displayUpdateNeeded)
        {
            if (dragPoints == null || dragCorner < 0)
                return;
            dragPoints[dragCorner] = location;
            displayUpdateNeeded = true;
        }

        public override async Task<bool> LeftButtonEndDrag(Pane pane, PointF location, PointF locationStart, float pixelSize)
        {
            if (dragPoints != null && dragCorner >= 0 && selected.HasValue) {
                UndoMgr undoMgr = controller.GetUndoMgr();
                undoMgr.BeginCommand(7104, CommandNameText.MoveObject);
                try {
                    if (dragInserts)
                        Store.InsertCorner(selected.Value, dragCorner, location);
                    else
                        Store.MoveCorner(selected.Value, dragCorner, location);
                }
                finally {
                    undoMgr.EndCommand(7104);
                }
            }
            dragCorner = -1;
            dragPoints = null;
            return true;
        }

        public override void LeftButtonCancelDrag(Pane pane, ref bool displayUpdateNeeded)
        {
            dragCorner = -1;
            dragPoints = null;
            displayUpdateNeeded = true;
        }

        public override async Task<bool> LeftButtonClick(Pane pane, PointF location, float pixelSize)
        {
            if (pane != Pane.Map)
                return false;

            ZoneObjectRef? hit = Store.FindObjectAt(location, pixelSize * HITDISTANCE);
            if (clickOpensProperties) {
                if (hit.HasValue && showProperties != null) {
                    await showProperties(hit.Value);
                    controller.DefaultCommandMode();
                }
                return true;
            }

            selected = hit;
            return true;
        }

        // The right button normally pans the map at once. Here it only pans if the mouse is moved,
        // so that a plain right-click can open the properties.
        public override DragAction RightButtonDown(Pane pane, PointF location, float pixelSize, ref bool displayUpdateNeeded)
        {
            return pane == Pane.Map ? DragAction.DelayedMapPan : DragAction.None;
        }

        public override async Task<bool> RightButtonClick(Pane pane, PointF location, float pixelSize)
        {
            if (pane != Pane.Map || showProperties == null)
                return false;

            ZoneObjectRef? hit = Store.FindObjectAt(location, pixelSize * HITDISTANCE);
            if (!hit.HasValue)
                return false;
            selected = hit;
            await showProperties(hit.Value);
            return true;
        }
    }

    /// <summary>Starts the zone and corridor modes. Called from the menu.</summary>
    public static class ZoneCommands
    {
        public static void BeginAddZone(Controller controller, ZoneKind kind)
        {
            controller.SetCommandMode(new ZoneDrawMode(controller, true, CommandNameText.AddObject,
                pts => controller.GetEventDB().Zones.AddZone(new Zone { Kind = kind, Points = pts })));
        }

        public static void BeginAddParkingLine(Controller controller, ParkingLayout layout)
        {
            controller.SetCommandMode(new ZoneDrawMode(controller, false, CommandNameText.AddObject,
                pts => controller.GetEventDB().Zones.AddZone(new Zone { Kind = ZoneKind.Parking, ParkingLayout = layout, Points = pts })));
        }

        public static void BeginAddCorridor(Controller controller, DifficultyLevel level)
        {
            controller.SetCommandMode(new ZoneDrawMode(controller, true, CommandNameText.AddObject,
                pts => controller.GetEventDB().Zones.AddCorridorWithTerminalsInside(new Corridor {
                    Level = level, Points = pts, Name = NextCorridorName(controller, level)
                })));
        }

        /// <summary>Adds a function place with the next click. Function places are shown, so the new one can be seen.</summary>
        public static void BeginAddFacility(Controller controller, FacilityKind kind)
        {
            ZoneViewSettings.ShowFacilities = true;
            controller.SetCommandMode(new ZoneFacilityMode(controller, kind));
        }

        public static void BeginAddTerminal(Controller controller, bool isFinish)
        {
            controller.SetCommandMode(new ZoneTerminalMode(controller, isFinish));
        }

        /// <summary>Starts changing shapes. showProperties is called on right-click.</summary>
        public static void BeginEditShapes(Controller controller, Func<ZoneObjectRef, Task> showProperties)
        {
            controller.SetCommandMode(new ZoneEditMode(controller, showProperties, false));
        }

        /// <summary>Lets the user click the object whose properties to change.</summary>
        public static void BeginEditProperties(Controller controller, Func<ZoneObjectRef, Task> showProperties)
        {
            controller.SetCommandMode(new ZoneEditMode(controller, showProperties, true));
        }

        public static void BeginDelete(Controller controller)
        {
            controller.SetCommandMode(new ZoneDeleteMode(controller));
        }

        // "Orange 1", "Orange 2", ...
        static string NextCorridorName(Controller controller, DifficultyLevel level)
        {
            int count = controller.GetEventDB().Zones.AllCorridors.Count(c => c.Level == level);
            return $"{ZoneInfo.LevelName(level)} {count + 1}";
        }
    }
}
