using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZoneStartPlacesDialogTests
    {
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { new PointF(x1, y1), new PointF(x2, y1), new PointF(x2, y2), new PointF(x1, y2) };

        [TestMethod]
        public void FillMeasureAndSave()
        {
            UndoMgr undomgr = new UndoMgr(10);
            ZoneStore store = new ZoneStore(undomgr);
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Kind = ZoneKind.Arena, Points = Rect(0, 0, 20, 20) });
            data.StartPlaces.Add(new StartPlace { ControlId = 2, Location = new PointF(20, 300), Via = { new PointF(100, 100) } });
            data.Classes.Add(new ZoneClass { Id = 4, Name = "H21 Elit", Level = DifficultyLevel.Black });
            data.Classes.Add(new ZoneClass { Id = 5, Name = "Öppen X", Level = DifficultyLevel.Orange });
            undomgr.BeginCommand(1, "Setup");
            store.ReplaceAll(data);
            undomgr.EndCommand(1);

            // PurplePen has two starts: 2 (with a course) and 3.
            ZoneStartPlacesDialogViewModel vm = ZoneStartPlacesDialogViewModel.Create(store.Data,
                new[] { (2, new PointF(20, 300), "Bana 1, Bana 2"), (3, new PointF(500, 20), "") }, 10000);
            Assert.AreEqual(2, vm.Rows.Count);
            Assert.AreEqual("PurplePen-start 1: Bana 1, Bana 2", vm.Rows[0].UsedBy);
            Assert.AreEqual("PurplePen-start 2, ingen bana än", vm.Rows[1].UsedBy);
            Assert.AreEqual("välj ett startnummer", vm.Rows[0].WalkText);

            vm.FillORingenStartsCommand.Execute(null);
            Assert.AreEqual("1", vm.Rows[0].Number);
            Assert.AreEqual("Bagheera", vm.Rows[0].Name);
            Assert.AreEqual("2", vm.Rows[1].Number);
            Assert.AreEqual(6, vm.Rows[0].ClassCount);
            StringAssert.Contains(vm.UnplacedClasses, "Öppen X");
            Assert.IsFalse(vm.UnplacedClasses.Contains("H21 Elit"));

            // Start 2 is 4 800 m from the arena: more than 30 % of 10 000 m.
            Assert.IsTrue(vm.Rows[1].IsTooLong);
            vm.MaxStagePercent = "50";
            Assert.IsFalse(vm.Rows[1].IsTooLong);

            vm.Rows[0].NumberIndex = -1;   // a closing list must not clear the number
            Assert.AreEqual("1", vm.Rows[0].Number);
            vm.Rows[0].StraightenCommand!.Execute(null);
            vm.Rows[0].OtherStages = "8000";

            undomgr.BeginCommand(2, "Startplatser");
            vm.ApplyTo(store);
            undomgr.EndCommand(2);
            StartPlace t = store.Data.FindStartPlace(2);
            Assert.AreEqual("1", t.Number);
            Assert.AreEqual(0, t.Via.Count);
            Assert.AreEqual(8000, t.OtherStagesMeters);
            Assert.AreEqual(2, store.Data.StartPlaces.Count);
            Assert.AreEqual(50, store.Data.StartRules.MaxStagePercent);

            undomgr.Undo();
            Assert.AreEqual("", store.Data.FindStartPlace(2).Number);
            Assert.AreEqual(1, store.Data.FindStartPlace(2).Via.Count);
        }
    }
}
