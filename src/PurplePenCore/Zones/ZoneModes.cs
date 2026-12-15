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

        public override string StatusText => "Klicka på den zon, det stråk, den start eller det mål som ska tas bort. Esc avbryter.";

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
                case ZoneObjectKind.Terminal:
                    CorridorTerminal terminal = Store.GetTerminal(obj.Id);
                    if (terminal != null)
                        outline = Enumerable.Range(0, 17).Select(i => new PointF(
                            terminal.Location.X + 3.5F * (float)Math.Cos(i * Math.PI / 8),
                            terminal.Location.Y + 3.5F * (float)Math.Sin(i * Math.PI / 8))).ToArray();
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

        public static void BeginAddTerminal(Controller controller, bool isFinish)
        {
            controller.SetCommandMode(new ZoneTerminalMode(controller, isFinish));
        }

        public static void BeginDelete(Controller controller)
        {
            controller.SetCommandMode(new ZoneDeleteMode(controller));
        }

        // "Orange 1", "Orange 2", ...
        static string NextCorridorName(Controller controller, DifficultyLevel level)
        {
            int count = controller.GetEventDB().Zones.AllCorridors.Count(c => c.Level == level);
            return $"{LevelName(level)} {count + 1}";
        }

        public static string LevelName(DifficultyLevel level)
        {
            switch (level) {
                case DifficultyLevel.Green: return "Grön";
                case DifficultyLevel.White: return "Vit";
                case DifficultyLevel.Yellow: return "Gul";
                case DifficultyLevel.Orange: return "Orange";
                case DifficultyLevel.Red: return "Röd";
                case DifficultyLevel.Violet: return "Violett";
                case DifficultyLevel.Blue: return "Blå";
                case DifficultyLevel.Black: return "Svart";
                default: return level.ToString();
            }
        }
    }
}
