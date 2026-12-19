using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZoneRadioDialogTests
    {
        [TestMethod]
        public void RulesAreEditedCheckedAndSaved()
        {
            UndoMgr undomgr = new UndoMgr(10);
            ZoneStore store = new ZoneStore(undomgr);
            ZoneRadioRulesDialogViewModel vm = ZoneRadioRulesDialogViewModel.Create(store.Data.RadioRules);
            Assert.AreEqual(3, vm.Groups.Count);
            Assert.AreEqual("20-30", vm.Groups[0].Online1);
            Assert.AreEqual("3", vm.PrewarningMin);

            vm.Groups[2].Classes = "D14, H14";
            vm.Groups[1].Online1 = "fel";
            Assert.IsNull(vm.ToRules());
            StringAssert.Contains(vm.ErrorText, "Online 1 för DH18-20E");
            vm.Groups[1].Online1 = "30-40";
            vm.LiquidEveryKm = "2,5";
            vm.AddGroupCommand.Execute(null);
            vm.Groups.Last().RemoveCommand!.Execute(null);

            undomgr.BeginCommand(1, "Regler");
            Assert.IsTrue(vm.ApplyTo(store));
            undomgr.EndCommand(1);
            Assert.AreEqual("D14, H14", store.Data.RadioRules.Groups[2].Classes);
            Assert.AreEqual(2.5, store.Data.RadioRules.LiquidEveryKm);

            vm.ResetToDefaultCommand.Execute(null);
            Assert.AreEqual("D16, H16", vm.Groups[2].Classes);

            undomgr.Undo();
            Assert.IsTrue(store.Data.RadioRules.IsDefault);
        }

        [TestMethod]
        public void SuggestionsArePutOutOnce()
        {
            UndoMgr undomgr = new UndoMgr(10);
            ZoneStore store = new ZoneStore(undomgr);
            PlanSuggestion[] suggestions = {
                new PlanSuggestion { Kind = FacilityKind.Radio, Name = "Online 1: Kontroll 31", Location = new PointF(10, 10) },
                new PlanSuggestion { Kind = FacilityKind.Liquids, Name = "Vätska vid Kontroll 32", Location = new PointF(20, 10) },
            };
            undomgr.BeginCommand(1, "Lägg ut");
            Assert.AreEqual(2, ZoneRadioPlanDialogViewModel.PutOut(store, suggestions));
            Assert.AreEqual(0, ZoneRadioPlanDialogViewModel.PutOut(store, suggestions));
            undomgr.EndCommand(1);
            Assert.AreEqual(2, store.Data.Facilities.Count);
            Assert.AreEqual("Online 1: Kontroll 31", store.Data.Facilities[0].Name);
        }
    }
}
