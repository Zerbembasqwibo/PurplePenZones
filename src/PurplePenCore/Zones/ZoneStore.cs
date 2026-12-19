// Zones and corridors for PurplePen (PurplePenZones fork).
// Keeps the zone data of an event, with undo and redo, and reads and writes it with the event file.
// Works like ObjectStore: every change is recorded in the UndoMgr, and objects handed out
// must not be changed by the caller (change a clone and pass it back instead).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using PurplePen.MapModel;

namespace PurplePen.Zones
{
    public class ZoneStore
    {
        readonly UndoMgr undomgr;
        ZoneData data = new ZoneData();
        int changenum;

        public ZoneStore(UndoMgr undomgr)
        {
            this.undomgr = undomgr;
        }

        /// <summary>Changes after every change, including undo and redo.</summary>
        // Includes the 520 areas of the map, so the course view is drawn again when a map is loaded.
        public int ChangeNum => changenum + ZoneMapObstacles.ChangeNum + ZoneMapRoads.ChangeNum;

        /// <summary>The current data. Do not change it: use the methods below.</summary>
        public ZoneData Data => data;

        public IReadOnlyList<Zone> AllZones => data.Zones;
        public IReadOnlyList<Corridor> AllCorridors => data.Corridors;
        public IReadOnlyList<CorridorTerminal> AllTerminals => data.Terminals;

        public Zone GetZone(int id) => data.Zones.FirstOrDefault(z => z.Id == id);
        public Corridor GetCorridor(int id) => data.Corridors.FirstOrDefault(c => c.Id == id);
        public CorridorTerminal GetTerminal(int id) => data.FindTerminal(id);

        /// <summary>Adds a zone; a new id is given to it. Returns the id.</summary>
        public int AddZone(Zone zone)
        {
            ZoneData newData = data.Clone();
            Zone z = zone.Clone();
            z.Id = newData.NextId();
            newData.Zones.Add(z);
            SetData(newData);
            return z.Id;
        }

        /// <summary>Replaces the zone that has the same id.</summary>
        public void ReplaceZone(Zone zone)
        {
            ZoneData newData = data.Clone();
            int index = newData.Zones.FindIndex(z => z.Id == zone.Id);
            if (index < 0)
                throw new ArgumentException($"No zone with id {zone.Id}");
            newData.Zones[index] = zone.Clone();
            SetData(newData);
        }

        public void RemoveZone(int id)
        {
            ZoneData newData = data.Clone();
            if (newData.Zones.RemoveAll(z => z.Id == id) == 0)
                throw new ArgumentException($"No zone with id {id}");
            SetData(newData);
        }

        /// <summary>Adds a corridor; a new id is given to it. Returns the id.</summary>
        public int AddCorridor(Corridor corridor)
        {
            ZoneData newData = data.Clone();
            Corridor c = corridor.Clone();
            c.Id = newData.NextId();
            newData.Corridors.Add(c);
            SetData(newData);
            return c.Id;
        }

        /// <summary>Replaces the corridor that has the same id.</summary>
        public void ReplaceCorridor(Corridor corridor)
        {
            ZoneData newData = data.Clone();
            int index = newData.Corridors.FindIndex(c => c.Id == corridor.Id);
            if (index < 0)
                throw new ArgumentException($"No corridor with id {corridor.Id}");
            newData.Corridors[index] = corridor.Clone();
            SetData(newData);
        }

        public void RemoveCorridor(int id)
        {
            ZoneData newData = data.Clone();
            if (newData.Corridors.RemoveAll(c => c.Id == id) == 0)
                throw new ArgumentException($"No corridor with id {id}");
            SetData(newData);
        }

        /// <summary>Adds a start or finish; a new id is given to it. Returns the id.</summary>
        public int AddTerminal(CorridorTerminal terminal)
        {
            ZoneData newData = data.Clone();
            CorridorTerminal t = terminal.Clone();
            t.Id = newData.NextId();
            newData.Terminals.Add(t);
            SetData(newData);
            return t.Id;
        }

        /// <summary>Replaces the start or finish that has the same id.</summary>
        public void ReplaceTerminal(CorridorTerminal terminal)
        {
            ZoneData newData = data.Clone();
            int index = newData.Terminals.FindIndex(t => t.Id == terminal.Id);
            if (index < 0)
                throw new ArgumentException($"No start or finish with id {terminal.Id}");
            newData.Terminals[index] = terminal.Clone();
            SetData(newData);
        }

        /// <summary>Removes a start or finish, and removes it from every corridor that uses it.</summary>
        public void RemoveTerminal(int id)
        {
            ZoneData newData = data.Clone();
            if (newData.Terminals.RemoveAll(t => t.Id == id) == 0)
                throw new ArgumentException($"No start or finish with id {id}");
            foreach (Corridor c in newData.Corridors) {
                c.StartIds.Remove(id);
                c.FinishIds.Remove(id);
            }
            SetData(newData);
        }

        /// <summary>
        /// Adds a corridor and connects it to the starts and finishes inside it. Returns the id.
        /// </summary>
        public int AddCorridorWithTerminalsInside(Corridor corridor)
        {
            ZoneData newData = data.Clone();
            Corridor c = corridor.Clone();
            c.Id = newData.NextId();
            newData.AttachTerminalsInside(c);
            newData.Corridors.Add(c);
            SetData(newData);
            return c.Id;
        }

        /// <summary>
        /// Adds a start or finish and connects it to every corridor it lies in. Returns the id.
        /// </summary>
        public int AddTerminalToCorridorsAround(CorridorTerminal terminal)
        {
            ZoneData newData = data.Clone();
            CorridorTerminal t = terminal.Clone();
            t.Id = newData.NextId();
            newData.Terminals.Add(t);
            newData.AttachToCorridorsAround(t);
            SetData(newData);
            return t.Id;
        }

        /// <summary>Adds a function place; a new id is given to it. Returns the id.</summary>
        public int AddFacility(Facility facility)
        {
            ZoneData newData = data.Clone();
            Facility f = facility.Clone();
            f.Id = newData.NextId();
            newData.Facilities.Add(f);
            SetData(newData);
            return f.Id;
        }

        /// <summary>Replaces the function place that has the same id.</summary>
        public void ReplaceFacility(Facility facility)
        {
            ZoneData newData = data.Clone();
            int index = newData.Facilities.FindIndex(f => f.Id == facility.Id);
            if (index < 0)
                throw new ArgumentException($"No function place with id {facility.Id}");
            newData.Facilities[index] = facility.Clone();
            SetData(newData);
        }

        /// <summary>Finds what is at a point on the map; see ZoneData.FindObjectAt. Hidden function places aren't found.</summary>
        public ZoneObjectRef? FindObjectAt(System.Drawing.PointF point, float tolerance)
        {
            return data.FindObjectAt(point, tolerance, ZoneViewSettings.ShowFacilities);
        }

        /// <summary>Removes a zone, corridor, or start or finish (one undo step).</summary>
        public void Remove(ZoneObjectRef obj)
        {
            ZoneData newData = data.Clone();
            if (!newData.Remove(obj))
                throw new ArgumentException($"No {obj}");
            SetData(newData);
        }

        /// <summary>Moves one corner of an object, or a start or finish (one undo step).</summary>
        public void MoveCorner(ZoneObjectRef obj, int index, System.Drawing.PointF newLocation)
        {
            ZoneData newData = data.Clone();
            if (!newData.MoveCorner(obj, index, newLocation))
                throw new ArgumentException($"No corner {index} of {obj}");
            SetData(newData);
        }

        /// <summary>Inserts a corner; see ZoneData.InsertCorner.</summary>
        public void InsertCorner(ZoneObjectRef obj, int index, System.Drawing.PointF location)
        {
            ZoneData newData = data.Clone();
            if (!newData.InsertCorner(obj, index, location))
                throw new ArgumentException($"Can't insert corner {index} in {obj}");
            SetData(newData);
        }

        /// <summary>Replaces all zone data at once (one undo step).</summary>
        public void ReplaceAll(ZoneData newData)
        {
            SetData(newData.Clone());
        }

        // newData must not be shared with anyone else.
        void SetData(ZoneData newData)
        {
            ZoneData before = data;
            data = newData;
            ++changenum;
            undomgr.RecordAction(new ZoneStoreChange(this, before, newData));
        }

        /// <summary>
        /// Reads zone data if the reader is on a &lt;zones-and-corridors&gt; element; otherwise the
        /// event has no zones. Called while the event file is loaded, so it is not an undoable change.
        /// </summary>
        public void Load(XmlReader reader)
        {
            reader.MoveToContent();
            if (reader.NodeType == XmlNodeType.Element && reader.Name == ZoneXml.ElementName)
                data = ZoneXml.Read(reader);
            else
                data = new ZoneData();
            ++changenum;
        }

        /// <summary>Writes the zone data. Writes nothing when there are no zones, so files without zones don't change.</summary>
        public void Save(XmlWriter writer)
        {
            ZoneXml.Write(writer, data);
        }

        class ZoneStoreChange : UndoableAction
        {
            readonly ZoneStore store;
            readonly ZoneData before, after;

            public ZoneStoreChange(ZoneStore store, ZoneData before, ZoneData after)
            {
                this.store = store;
                this.before = before;
                this.after = after;
            }

            public override void Undo()
            {
                store.data = before;
                ++store.changenum;
            }

            public override void Redo()
            {
                store.data = after;
                ++store.changenum;
            }
        }
    }
}
