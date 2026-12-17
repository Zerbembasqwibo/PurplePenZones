using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZoneCourseLengthsDialogTests
    {
        [TestMethod]
        public void KmTimeDistanceAndOwnTargetAreShownAndSaved()
        {
            UndoMgr undomgr = new UndoMgr(10);
            ZoneStore store = new ZoneStore(undomgr);
            ZoneData data = new ZoneData();
            data.Classes.Add(new ZoneClass { Id = 1, Name = "H21", Level = DifficultyLevel.Black, CourseId = 12 });
            data.Classes.Add(new ZoneClass { Id = 2, Name = "Öppen 3", Level = DifficultyLevel.Orange, CourseId = 13 });
            undomgr.BeginCommand(1, "Setup");
            store.ReplaceAll(data);
            undomgr.EndCommand(1);

            ZoneCourseLengthsDialogViewModel vm = ZoneCourseLengthsDialogViewModel.Create(store.Data, new (int, string, double?)[] { (12, "Lång", 6.5), (13, "Kort", 3.0) });
            Assert.AreEqual("H21", vm.ReferenceClassChoices[vm.ReferenceClassIndex]);
            Assert.AreEqual("5,90", vm.ReferenceKmTimeText);

            ZoneCourseLengthRow h21 = vm.Rows[0], open = vm.Rows[1];
            Assert.AreEqual("5,90", h21.KmTimeText);
            Assert.AreEqual("33 min", h21.WinningTimeText);
            Assert.AreEqual("5,6 km", h21.TargetText);
            Assert.AreEqual("6,5 km", h21.CourseLengthText);
            Assert.AreEqual("+16 %", h21.DeviationText);
            Assert.IsTrue(h21.IsOutsideTolerance);
            Assert.AreEqual("–", open.TargetText);
            Assert.AreEqual("", open.DeviationText);

            // Slower terrain: the course fits.
            vm.ReferenceKmTimeText = "6:36";
            Assert.AreEqual("5,0 km", h21.TargetText);
            Assert.AreEqual("6,60", h21.KmTimeText);

            // Choosing another reference class keeps the terrain and shows that class's km-time.
            vm.ReferenceClassIndex = vm.ReferenceClassChoices.IndexOf("D21");
            Assert.AreEqual("6,60", h21.KmTimeText);
            Assert.AreEqual((7.22 * 6.6 / 5.9).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("sv-SE")), vm.ReferenceKmTimeText);

            vm.DistanceIndex = 1;   // long
            Assert.AreEqual("59 min", h21.WinningTimeText);

            open.OwnTargetText = "3,5";
            Assert.AreEqual("3,5 km", open.TargetText);
            Assert.AreEqual("−14 %", open.DeviationText);

            open.OwnTargetText = "abc";
            Assert.IsTrue(open.OwnTargetInvalid);
            Assert.IsFalse(vm.CanApply);
            open.OwnTargetText = "3,5";
            Assert.IsTrue(vm.CanApply);

            vm.ReferenceKmTimeText = "x";
            Assert.IsTrue(vm.ReferenceKmTimeInvalid);
            Assert.IsFalse(vm.CanApply);
            vm.ReferenceKmTimeText = "6,60";

            // When the dialog closes the lists write -1 back; nothing may change.
            vm.DistanceIndex = -1;
            vm.ReferenceClassIndex = -1;

            undomgr.BeginCommand(2, "Km-tid");
            vm.ApplyTo(store);
            undomgr.EndCommand(2);

            Assert.AreEqual("D21", store.Data.KmTime.ReferenceClass);
            Assert.AreEqual(6.6, store.Data.KmTime.ReferenceKmTime, 1e-9);
            Assert.AreEqual(RaceDistance.Long, store.Data.KmTime.Distance);
            Assert.AreEqual(3.5, store.Data.Classes.Single(c => c.Id == 2).TargetKm);
            Assert.IsNull(store.Data.Classes.Single(c => c.Id == 1).TargetKm);

            undomgr.Undo();
            Assert.IsTrue(store.Data.KmTime.IsDefault);
            Assert.IsNull(store.Data.Classes.Single(c => c.Id == 2).TargetKm);
        }
    }
}
