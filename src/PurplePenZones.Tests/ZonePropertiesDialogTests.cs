using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZonePropertiesDialogTests
    {
        static PointF P(float x, float y) => new PointF(x, y);
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };

        UndoMgr undomgr;
        ZoneStore store;

        void Setup()
        {
            undomgr = new UndoMgr(10);
            store = new ZoneStore(undomgr);
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Kind = ZoneKind.GameRefugeOnMap, Points = Rect(40, 40, 60, 60) });
            data.Terminals.Add(new CorridorTerminal { Id = 3, Location = P(10, 50) });
            data.Terminals.Add(new CorridorTerminal { Id = 4, IsFinish = true, Location = P(90, 50) });
            data.Terminals.Add(new CorridorTerminal { Id = 6, IsFinish = true, Location = P(80, 80) });
            data.Corridors.Add(new Corridor { Id = 5, Name = "Gul 1", Level = DifficultyLevel.Yellow, Points = Rect(0, 0, 100, 100), StartIds = { 3 }, FinishIds = { 4 } });
            Apply(() => store.ReplaceAll(data));
        }

        void Apply(System.Action change)
        {
            undomgr.BeginCommand(1, "Change");
            change();
            undomgr.EndCommand(1);
        }

        [TestMethod]
        public void ChangeZoneKindAndTape()
        {
            Setup();
            ZoneObjectRef zone = new ZoneObjectRef(ZoneObjectKind.Zone, 1);
            ZonePropertiesDialogViewModel vm = ZonePropertiesDialogViewModel.Create(store.Data, zone, 10000);
            Assert.IsTrue(vm.IsAreaZone);
            Assert.IsFalse(vm.IsTapeTypeEnabled);

            vm.SelectedKindIndex = System.Array.IndexOf(ZoneInfo.AreaKinds, ZoneKind.GameRefugeTapedContinuous);
            Assert.IsTrue(vm.IsTapeTypeEnabled);
            vm.TapeType = " blå/gul ";
            vm.Name = "Viltzon";
            Apply(() => vm.ApplyTo(store, zone));

            Zone z = store.GetZone(1);
            Assert.AreEqual(ZoneKind.GameRefugeTapedContinuous, z.Kind);
            Assert.AreEqual("blå/gul", z.TapeType);
            Assert.AreEqual("Viltzon", z.Name);

            undomgr.Undo();
            Assert.AreEqual(ZoneKind.GameRefugeOnMap, store.GetZone(1).Kind);
        }

        [TestMethod]
        public void ChangeCorridorLevelAndFinishes()
        {
            Setup();
            ZoneObjectRef corridor = new ZoneObjectRef(ZoneObjectKind.Corridor, 5);
            ZonePropertiesDialogViewModel vm = ZonePropertiesDialogViewModel.Create(store.Data, corridor, 10000);
            Assert.IsTrue(vm.IsCorridor);
            Assert.AreEqual(1, vm.Starts.Count);
            Assert.AreEqual(2, vm.Finishes.Count);
            Assert.IsTrue(vm.Finishes.Single(f => f.Id == 4).IsChecked);
            Assert.IsFalse(vm.Finishes.Single(f => f.Id == 6).IsChecked);
            StringAssert.Contains(vm.Information, "Kortaste väg");

            vm.SelectedLevelIndex = DifficultyLevelInfo.AllLevels.ToList().IndexOf(DifficultyLevel.Orange);
            vm.Finishes.Single(f => f.Id == 6).IsChecked = true;
            Apply(() => vm.ApplyTo(store, corridor));

            Corridor c = store.GetCorridor(5);
            Assert.AreEqual(DifficultyLevel.Orange, c.Level);
            CollectionAssert.AreEquivalent(new[] { 4, 6 }, c.FinishIds);
        }

        [TestMethod]
        public void ChangeStartIntoFinish()
        {
            Setup();
            ZoneObjectRef start = new ZoneObjectRef(ZoneObjectKind.Terminal, 3);
            ZonePropertiesDialogViewModel vm = ZonePropertiesDialogViewModel.Create(store.Data, start, 10000);
            Assert.IsTrue(vm.IsTerminal);
            vm.SelectedTerminalKindIndex = 1;
            Apply(() => vm.ApplyTo(store, start));

            Assert.IsTrue(store.GetTerminal(3).IsFinish);
            Assert.AreEqual(0, store.GetCorridor(5).StartIds.Count);
            CollectionAssert.Contains(store.GetCorridor(5).FinishIds, 3);
        }

        [TestMethod]
        public void MissingObjectGivesNoDialog()
        {
            Setup();
            Assert.IsNull(ZonePropertiesDialogViewModel.Create(store.Data, new ZoneObjectRef(ZoneObjectKind.Zone, 99), 10000));
        }
    }
}
