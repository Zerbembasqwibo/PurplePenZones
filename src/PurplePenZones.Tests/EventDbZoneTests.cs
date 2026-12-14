using System;
using System.Drawing;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    /// <summary>
    /// Zones and corridors stored in the event: saved and loaded with the event file, and
    /// undone and redone together with the rest of the event.
    /// </summary>
    [TestClass]
    public class EventDbZoneTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Square(float size) => new[] { P(0, 0), P(size, 0), P(size, size), P(0, size) };

        static string FindTestFile(string name)
        {
            for (DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent) {
                string candidate = Path.Combine(dir.FullName, "TestFiles", name);
                if (File.Exists(candidate))
                    return candidate;
            }
            throw new FileNotFoundException(name);
        }

        // A copy of a test event, with a print area so that no map file is opened.
        static string CopyOfTestEvent()
        {
            string text = File.ReadAllText(FindTestFile(Path.Combine("queryevent", "specials.ppen")));
            const string printArea = "    <print-area automatic=\"true\" restrict-to-page-size=\"true\" left=\"0\" top=\"0\" right=\"0\" bottom=\"0\" page-width=\"1100\" page-height=\"1700\" page-margins=\"25\" page-landscape=\"true\" />\r\n  ";
            int index = text.IndexOf("</event>", StringComparison.Ordinal);
            text = text.Substring(0, index) + printArea + text.Substring(index);
            string file = TempFile();
            File.WriteAllText(file, text);
            return file;
        }

        static string TempFile() => Path.Combine(Path.GetTempPath(), "zones-eventdb-" + Guid.NewGuid().ToString("N") + ".ppen");

        static void AddSampleZones(UndoMgr undomgr, EventDB eventDB)
        {
            undomgr.BeginCommand(1, "Add zones");
            ZoneStore zones = eventDB.Zones;
            zones.AddZone(new Zone { Kind = ZoneKind.GameRefugeTapedContinuous, Name = "Viltzon", TapeType = "blå/gul", Points = Square(20) });
            int start = zones.AddTerminal(new CorridorTerminal { Location = P(5, 50) });
            int finish = zones.AddTerminal(new CorridorTerminal { IsFinish = true, Location = P(95, 50) });
            zones.AddCorridor(new Corridor { Name = "Gul 1", Level = DifficultyLevel.Yellow, Points = Square(100), StartIds = { start }, FinishIds = { finish } });
            undomgr.EndCommand(1);
        }

        [TestMethod]
        public void ZonesAreSavedAndLoadedWithTheEvent()
        {
            string original = CopyOfTestEvent();
            string saved = TempFile();
            try {
                UndoMgr undomgr = new UndoMgr(10);
                EventDB eventDB = new EventDB(undomgr);
                eventDB.Load(original);
                Assert.IsTrue(eventDB.Zones.Data.IsEmpty);

                AddSampleZones(undomgr, eventDB);
                eventDB.Save(saved);

                EventDB reloaded = new EventDB(new UndoMgr(10));
                reloaded.Load(saved);
                reloaded.Validate();

                Assert.AreEqual(1, reloaded.Zones.AllZones.Count);
                Assert.AreEqual("Viltzon", reloaded.Zones.AllZones[0].Name);
                Assert.AreEqual(2, reloaded.Zones.AllTerminals.Count);
                Corridor corridor = reloaded.Zones.AllCorridors.Single();
                Assert.AreEqual(DifficultyLevel.Yellow, corridor.Level);
                Assert.AreEqual(1, corridor.StartIds.Count);

                // The rest of the event is unchanged.
                Assert.AreEqual(eventDB.AllControlPointPairs.Count(), reloaded.AllControlPointPairs.Count());
                Assert.AreEqual(eventDB.AllCoursePairs.Count(), reloaded.AllCoursePairs.Count());
                Assert.AreEqual(eventDB.AllSpecialPairs.Count(), reloaded.AllSpecialPairs.Count());
            }
            finally {
                File.Delete(original);
                File.Delete(saved);
            }
        }

        [TestMethod]
        public void EventWithoutZonesIsSavedWithoutZoneElement()
        {
            string original = CopyOfTestEvent();
            string saved = TempFile();
            try {
                EventDB eventDB = new EventDB(new UndoMgr(10));
                eventDB.Load(original);
                eventDB.Save(saved);
                Assert.IsFalse(File.ReadAllText(saved).Contains(ZoneXml.ElementName));
            }
            finally {
                File.Delete(original);
                File.Delete(saved);
            }
        }

        [TestMethod]
        public void SavedZonesAreLastInTheFile()
        {
            // The original PurplePen stops reading at the first element it doesn't expect,
            // so the zones must come after everything it reads.
            string original = CopyOfTestEvent();
            string saved = TempFile();
            try {
                UndoMgr undomgr = new UndoMgr(10);
                EventDB eventDB = new EventDB(undomgr);
                eventDB.Load(original);
                AddSampleZones(undomgr, eventDB);
                eventDB.Save(saved);

                string text = File.ReadAllText(saved);
                int zonesAt = text.IndexOf("<" + ZoneXml.ElementName, StringComparison.Ordinal);
                Assert.IsTrue(zonesAt > 0);
                Assert.IsTrue(zonesAt > text.LastIndexOf("</special-object>", StringComparison.Ordinal));
                Assert.IsTrue(zonesAt > text.LastIndexOf("<control ", StringComparison.Ordinal));
            }
            finally {
                File.Delete(original);
                File.Delete(saved);
            }
        }

        [TestMethod]
        public void ZoneChangesAreUndoneWithTheEvent()
        {
            string original = CopyOfTestEvent();
            try {
                UndoMgr undomgr = new UndoMgr(10);
                EventDB eventDB = new EventDB(undomgr);
                eventDB.Load(original);
                long before = eventDB.ChangeNum;

                AddSampleZones(undomgr, eventDB);
                Assert.AreNotEqual(before, eventDB.ChangeNum);
                Assert.AreEqual("Add zones", undomgr.UndoName);

                undomgr.Undo();
                Assert.IsTrue(eventDB.Zones.Data.IsEmpty);

                undomgr.Redo();
                Assert.AreEqual(1, eventDB.Zones.AllZones.Count);
                Assert.AreEqual(1, eventDB.Zones.AllCorridors.Count);
            }
            finally {
                File.Delete(original);
            }
        }
    }
}
