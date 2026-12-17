using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.ViewModels;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZoneOverviewDialogTests
    {
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { new PointF(x1, y1), new PointF(x2, y1), new PointF(x2, y2), new PointF(x1, y2) };

        [TestMethod]
        public void RowsAndChosenAction()
        {
            ZoneData data = new ZoneData();
            data.Corridors.Add(new Corridor { Id = 1, Name = "Gul 1", Level = DifficultyLevel.Yellow, Points = Rect(0, 0, 10, 10) });
            data.Zones.Add(new Zone { Id = 2, Kind = ZoneKind.Arena, Points = Rect(0, 0, 10, 10) });
            data.Terminals.Add(new CorridorTerminal { Id = 3, Location = new PointF(1, 1) });
            data.Facilities.Add(new Facility { Id = 4, Kind = FacilityKind.Radio, Location = new PointF(2, 2), Name = "R1" });

            ZoneOverviewDialogViewModel vm = ZoneOverviewDialogViewModel.Create(data, 10000);
            CollectionAssert.AreEqual(new[] { "Stråk, gul", "Arena", "Start för stråk", "Funktionsplats, radiokontroll" }, vm.Rows.Select(r => r.Type).ToArray());
            Assert.AreEqual("Gul 1", vm.Rows[0].Name);
            StringAssert.Contains(vm.Rows[1].Info, "ha");   // 100 m x 100 m = 1,0 ha

            bool closed = false;
            vm.CloseRequested += (s, e) => closed = true;
            vm.Rows[3].PropertiesCommand!.Execute(null);
            Assert.IsTrue(closed);
            Assert.AreEqual(ZoneOverviewAction.Properties, vm.ChosenAction);
            Assert.AreEqual(new ZoneObjectRef(ZoneObjectKind.Facility, 4), vm.ChosenObject);
        }

        [TestMethod]
        public void FacilityProperties()
        {
            ZoneData data = new ZoneData();
            data.Facilities.Add(new Facility { Id = 4, Kind = FacilityKind.Radio, Location = new PointF(2, 2) });
            ZoneObjectRef obj = new ZoneObjectRef(ZoneObjectKind.Facility, 4);
            ZonePropertiesDialogViewModel vm = ZonePropertiesDialogViewModel.Create(data, obj, 10000)!;
            Assert.IsTrue(vm.IsFacility);
            Assert.AreEqual(1, vm.SelectedFacilityKindIndex);

            PurplePen.MapModel.UndoMgr undomgr = new PurplePen.MapModel.UndoMgr(5);
            ZoneStore store = new ZoneStore(undomgr);
            undomgr.BeginCommand(1, "Setup");
            store.ReplaceAll(data);
            undomgr.EndCommand(1);

            vm.Name = "Radio 1";
            vm.SelectedFacilityKindIndex = 2;   // map exchange
            undomgr.BeginCommand(2, "Egenskaper");
            vm.ApplyTo(store, obj);
            undomgr.EndCommand(2);
            Assert.AreEqual(FacilityKind.MapExchange, store.Data.Facilities[0].Kind);
            Assert.AreEqual("Radio 1", store.Data.Facilities[0].Name);
        }
    }
}
