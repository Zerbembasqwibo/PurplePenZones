using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZoneTapeListDialogTests
    {
        static PointF[] Rect(float x1, float y1, float x2, float y2) => new[] { new PointF(x1, y1), new PointF(x2, y1), new PointF(x2, y2), new PointF(x1, y2) };

        [TestMethod]
        public void RowsSummaryAndSaving()
        {
            UndoMgr undomgr = new UndoMgr(10);
            ZoneStore store = new ZoneStore(undomgr);
            ZoneData data = new ZoneData();
            data.Zones.Add(new Zone { Id = 1, Name = "Viltzon", Kind = ZoneKind.GameRefugeTapedContinuous, TapeType = "blå/gul", Points = Rect(0, 0, 10, 10) });
            undomgr.BeginCommand(1, "Setup");
            store.ReplaceAll(data);
            undomgr.EndCommand(1);

            ZoneTapeListDialogViewModel vm = ZoneTapeListDialogViewModel.Create(store.Data, 10000, "Zonringen");
            Assert.AreEqual(1, vm.ZoneRows.Count);
            Assert.AreEqual("400 m", vm.ZoneRows[0].Meters);
            Assert.AreEqual("blå/gul", vm.SummaryRows.Single().Tape);
            Assert.AreEqual("450 m", vm.SummaryRows.Single().ToOrder);

            vm.AddFinishFunnelCommand.Execute(null);
            ZoneTapeManualRow funnel = vm.ManualRows.Single();
            Assert.AreEqual("Spurtfålla", funnel.Description);
            funnel.TapeType = "blå/gul";
            funnel.MetersText = "100";
            Assert.AreEqual("500 m", vm.SummaryRows.Single().Total);
            StringAssert.Contains(vm.ReportText, "Spurtfålla: 100 m, blå/gul");

            funnel.MetersText = "hundra";
            Assert.IsTrue(funnel.MetersInvalid);
            Assert.IsFalse(vm.CanApply);
            funnel.MetersText = "100 m";
            Assert.IsTrue(vm.CanApply);

            vm.AddManualRowCommand.Execute(null);   // an empty row isn't saved
            undomgr.BeginCommand(2, "Materiallista");
            vm.ApplyTo(store);
            undomgr.EndCommand(2);
            Assert.AreEqual(100, store.Data.ManualTape.Single().Meters);

            ZoneTapeListDialogViewModel again = ZoneTapeListDialogViewModel.Create(store.Data, 10000, "");
            Assert.AreEqual("100", again.ManualRows.Single().MetersText);
            again.ManualRows.Single().RemoveCommand!.Execute(null);
            Assert.AreEqual("400 m", again.SummaryRows.Single().Total);

            undomgr.Undo();
            Assert.AreEqual(0, store.Data.ManualTape.Count);
        }
    }
}
