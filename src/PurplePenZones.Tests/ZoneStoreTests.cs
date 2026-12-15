using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.MapModel;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZoneStoreTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Square(float size) => new[] { P(0, 0), P(size, 0), P(size, size), P(0, size) };

        UndoMgr undomgr;
        ZoneStore store;
        int cookie;

        void Setup()
        {
            undomgr = new UndoMgr(10);
            store = new ZoneStore(undomgr);
        }

        // Runs a change as one undoable command, like the program does.
        T InCommand<T>(string name, Func<T> change)
        {
            undomgr.BeginCommand(++cookie, name);
            try {
                return change();
            }
            finally {
                undomgr.EndCommand(cookie);
            }
        }

        void InCommand(string name, Action change) => InCommand(name, () => { change(); return 0; });

        [TestMethod]
        public void AddUndoRedo()
        {
            Setup();
            int before = store.ChangeNum;
            int id = InCommand("Add zone", () => store.AddZone(new Zone { Kind = ZoneKind.Arena, Points = Square(10) }));
            Assert.AreEqual(1, store.AllZones.Count);
            Assert.AreEqual(id, store.AllZones[0].Id);
            Assert.AreNotEqual(before, store.ChangeNum);

            undomgr.Undo();
            Assert.AreEqual(0, store.AllZones.Count);

            undomgr.Redo();
            Assert.AreEqual(1, store.AllZones.Count);
            Assert.AreEqual(ZoneKind.Arena, store.GetZone(id).Kind);
        }

        [TestMethod]
        public void ReplaceAndRemoveAreUndoable()
        {
            Setup();
            int id = InCommand("Add zone", () => store.AddZone(new Zone { Kind = ZoneKind.Arena, Name = "A", Points = Square(10) }));

            Zone changed = store.GetZone(id).Clone();
            changed.Name = "B";
            InCommand("Rename zone", () => store.ReplaceZone(changed));
            Assert.AreEqual("B", store.GetZone(id).Name);

            InCommand("Remove zone", () => store.RemoveZone(id));
            Assert.IsNull(store.GetZone(id));

            undomgr.Undo();
            Assert.AreEqual("B", store.GetZone(id).Name);
            undomgr.Undo();
            Assert.AreEqual("A", store.GetZone(id).Name);
        }

        [TestMethod]
        public void ObjectsPassedInAreCopied()
        {
            Setup();
            Zone zone = new Zone { Kind = ZoneKind.Arena, Points = Square(10) };
            int id = InCommand("Add zone", () => store.AddZone(zone));
            zone.Points[0] = P(99, 99);
            zone.Name = "changed afterwards";
            Assert.AreEqual(P(0, 0), store.GetZone(id).Points[0]);
            Assert.AreEqual("", store.GetZone(id).Name);
        }

        [TestMethod]
        public void RemovingStartRemovesItFromCorridors()
        {
            Setup();
            int start = InCommand("Add start", () => store.AddTerminal(new CorridorTerminal { Location = P(1, 1) }));
            int finish = InCommand("Add finish", () => store.AddTerminal(new CorridorTerminal { IsFinish = true, Location = P(9, 9) }));
            int corridor = InCommand("Add corridor", () => store.AddCorridor(new Corridor {
                Level = DifficultyLevel.Yellow, Points = Square(10), StartIds = { start }, FinishIds = { finish }
            }));

            InCommand("Remove start", () => store.RemoveTerminal(start));
            Assert.AreEqual(0, store.GetCorridor(corridor).StartIds.Count);
            Assert.AreEqual(1, store.GetCorridor(corridor).FinishIds.Count);

            undomgr.Undo();
            CollectionAssert.AreEqual(new[] { start }, store.GetCorridor(corridor).StartIds);
        }

        [TestMethod]
        public void IdsAreUniqueAcrossKinds()
        {
            Setup();
            int a = InCommand("Add zone", () => store.AddZone(new Zone { Kind = ZoneKind.Arena, Points = Square(10) }));
            int b = InCommand("Add corridor", () => store.AddCorridor(new Corridor { Points = Square(10) }));
            int c = InCommand("Add start", () => store.AddTerminal(new CorridorTerminal()));
            Assert.AreNotEqual(a, b);
            Assert.AreNotEqual(b, c);
            Assert.AreNotEqual(a, c);
        }

        [TestMethod]
        public void ChangesOutsideACommandAreRefused()
        {
            Setup();
            bool refused = false;
            try {
                store.AddZone(new Zone { Kind = ZoneKind.Arena, Points = Square(10) });
            }
            catch (ApplicationException) {
                refused = true;
            }
            Assert.IsTrue(refused);
        }

        [TestMethod]
        public void SaveAndLoad()
        {
            Setup();
            InCommand("Add zone", () => store.AddZone(new Zone { Kind = ZoneKind.GameRefugeTapedContinuous, TapeType = "blå/gul", Points = Square(10) }));

            StringBuilder sb = new StringBuilder();
            using (XmlWriter writer = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = true })) {
                writer.WriteStartElement("course-scribe-event");
                store.Save(writer);
                writer.WriteEndElement();
            }

            ZoneStore loaded = new ZoneStore(new UndoMgr(10));
            using (XmlReader reader = XmlReader.Create(new StringReader(sb.ToString()))) {
                reader.MoveToContent();
                reader.Read();
                loaded.Load(reader);
            }
            Assert.AreEqual(1, loaded.AllZones.Count);
            Assert.AreEqual("blå/gul", loaded.AllZones[0].TapeType);
        }

        [TestMethod]
        public void LoadWithoutZonesGivesEmptyData()
        {
            Setup();
            using (XmlReader reader = XmlReader.Create(new StringReader("<course-scribe-event><special-object/></course-scribe-event>"))) {
                reader.MoveToContent();
                reader.Read();
                reader.Skip();   // past <special-object/>, like the event reader
                store.Load(reader);
            }
            Assert.IsTrue(store.Data.IsEmpty);
        }
        [TestMethod]
        public void NewCorridorGetsTheStartsAndFinishesInsideIt()
        {
            Setup();
            int inside = InCommand("Add start", () => store.AddTerminal(new CorridorTerminal { Location = P(5, 5) }));
            int onEdge = InCommand("Add finish", () => store.AddTerminal(new CorridorTerminal { IsFinish = true, Location = P(10, 5) }));
            int outside = InCommand("Add finish", () => store.AddTerminal(new CorridorTerminal { IsFinish = true, Location = P(50, 50) }));

            int corridor = InCommand("Add corridor", () => store.AddCorridorWithTerminalsInside(new Corridor { Level = DifficultyLevel.Green, Points = Square(10) }));
            CollectionAssert.AreEqual(new[] { inside }, store.GetCorridor(corridor).StartIds);
            CollectionAssert.AreEqual(new[] { onEdge }, store.GetCorridor(corridor).FinishIds);

            undomgr.Undo();
            Assert.IsNull(store.GetCorridor(corridor));
            Assert.AreEqual(3, store.AllTerminals.Count);
        }

        [TestMethod]
        public void NewStartJoinsTheCorridorsAroundIt()
        {
            Setup();
            int a = InCommand("Add corridor", () => store.AddCorridor(new Corridor { Level = DifficultyLevel.Yellow, Points = Square(10) }));
            int b = InCommand("Add corridor", () => store.AddCorridor(new Corridor { Level = DifficultyLevel.Orange, Points = Square(20) }));
            int start = InCommand("Add start", () => store.AddTerminalToCorridorsAround(new CorridorTerminal { Location = P(15, 15) }));

            Assert.AreEqual(0, store.GetCorridor(a).StartIds.Count);
            CollectionAssert.AreEqual(new[] { start }, store.GetCorridor(b).StartIds);
            Assert.AreEqual(0, store.GetCorridor(b).FinishIds.Count);

            undomgr.Undo();
            Assert.AreEqual(0, store.GetCorridor(b).StartIds.Count);
            Assert.IsNull(store.GetTerminal(start));
        }

        [TestMethod]
        public void FindObjectAtPrefersSmallestArea()
        {
            Setup();
            int corridor = InCommand("Add corridor", () => store.AddCorridor(new Corridor { Points = Square(100) }));
            int zone = InCommand("Add zone", () => store.AddZone(new Zone { Kind = ZoneKind.Arena, Points = new[] { P(40, 40), P(60, 40), P(60, 60), P(40, 60) } }));
            int start = InCommand("Add start", () => store.AddTerminal(new CorridorTerminal { Location = P(10, 10) }));
            int parking = InCommand("Add parking", () => store.AddZone(new Zone { Kind = ZoneKind.Parking, ParkingLayout = ParkingLayout.LineParallel, Points = new[] { P(0, 80), P(100, 80) } }));

            Assert.AreEqual(new ZoneObjectRef(ZoneObjectKind.Zone, zone), store.FindObjectAt(P(50, 50), 1));
            Assert.AreEqual(new ZoneObjectRef(ZoneObjectKind.Corridor, corridor), store.FindObjectAt(P(20, 50), 1));
            Assert.AreEqual(new ZoneObjectRef(ZoneObjectKind.Terminal, start), store.FindObjectAt(P(10.5f, 10), 1));
            Assert.AreEqual(new ZoneObjectRef(ZoneObjectKind.Zone, parking), store.FindObjectAt(P(30, 80.5f), 1));
            Assert.IsNull(store.FindObjectAt(P(150, 150), 1));
        }

        [TestMethod]
        public void RemoveObjectIsUndoable()
        {
            Setup();
            int start = InCommand("Add start", () => store.AddTerminal(new CorridorTerminal { Location = P(5, 5) }));
            int corridor = InCommand("Add corridor", () => store.AddCorridorWithTerminalsInside(new Corridor { Points = Square(10) }));

            InCommand("Remove", () => store.Remove(new ZoneObjectRef(ZoneObjectKind.Terminal, start)));
            Assert.IsNull(store.GetTerminal(start));
            Assert.AreEqual(0, store.GetCorridor(corridor).StartIds.Count);

            InCommand("Remove", () => store.Remove(new ZoneObjectRef(ZoneObjectKind.Corridor, corridor)));
            Assert.AreEqual(0, store.AllCorridors.Count);

            undomgr.Undo();
            undomgr.Undo();
            CollectionAssert.AreEqual(new[] { start }, store.GetCorridor(corridor).StartIds);
        }
        [TestMethod]
        public void MoveCornerAndTerminal()
        {
            Setup();
            int zone = InCommand("Add zone", () => store.AddZone(new Zone { Kind = ZoneKind.Arena, Points = Square(10) }));
            int start = InCommand("Add start", () => store.AddTerminal(new CorridorTerminal { Location = P(5, 5) }));
            ZoneObjectRef zoneRef = new ZoneObjectRef(ZoneObjectKind.Zone, zone);

            Assert.AreEqual(2, store.Data.FindCorner(zoneRef, P(9.5f, 10.2f), 1));
            Assert.AreEqual(-1, store.Data.FindCorner(zoneRef, P(5, 5), 1));

            InCommand("Move corner", () => store.MoveCorner(zoneRef, 2, P(20, 20)));
            Assert.AreEqual(P(20, 20), store.GetZone(zone).Points[2]);

            InCommand("Move start", () => store.MoveCorner(new ZoneObjectRef(ZoneObjectKind.Terminal, start), 0, P(7, 7)));
            Assert.AreEqual(P(7, 7), store.GetTerminal(start).Location);

            undomgr.Undo();
            undomgr.Undo();
            Assert.AreEqual(P(10, 10), store.GetZone(zone).Points[2]);
            Assert.AreEqual(P(5, 5), store.GetTerminal(start).Location);
        }
    }
}
