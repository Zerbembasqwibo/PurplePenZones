using System.Linq;
using PurplePen.MapModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.ViewModels;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class ZoneClassesDialogTests
    {
        [TestMethod]
        public void TemplateRenameAndCourseAreSavedAndUndone()
        {
            UndoMgr undomgr = new UndoMgr(10);
            ZoneStore store = new ZoneStore(undomgr);
            ZoneClassesDialogViewModel vm = ZoneClassesDialogViewModel.Create(store.Data, new[] { (12, "Bana 1"), (13, "Bana 2") });
            Assert.AreEqual(3, vm.CourseChoices.Count);

            vm.AddSwedishTemplate();
            int count = vm.Rows.Count;
            Assert.AreEqual(ZoneClassTemplate.Swedish().Count, count);
            vm.AddSwedishTemplate();
            Assert.AreEqual(count, vm.Rows.Count);   // nothing twice

            ZoneClassRow open = vm.Rows.Single(r => r.Name == "Öppen medelsvår");
            open.Name = "Öppen 5";
            open.CourseIndex = 2;   // Bana 2
            vm.Rows.Single(r => r.Name == "H10").RemoveCommand!.Execute(null);

            // When the dialog closes, the drop-down lists write -1 back. That must not change anything.
            open.LevelIndex = -1;
            open.CourseIndex = -1;
            Assert.AreEqual(2, open.CourseIndex);

            vm.Rows.Single(r => r.Name == "D12").LevelIndex = 0;
            vm.ResetTemplateLevels();
            Assert.AreEqual(2, vm.Rows.Single(r => r.Name == "D12").LevelIndex);   // Gul

            // The classes are shown on the control descriptions of their course.
            Assert.AreEqual(null, store.Data.ClassNamesOfCourse(12));

            undomgr.BeginCommand(1, "Klasser");
            vm.ApplyTo(store);
            undomgr.EndCommand(1);

            Assert.AreEqual(count - 1, store.Data.Classes.Count);
            ZoneClass saved = store.Data.Classes.Single(c => c.Name == "Öppen 5");
            Assert.AreEqual(DifficultyLevel.Orange, saved.Level);
            Assert.AreEqual(13, saved.CourseId);
            CollectionAssert.AreEqual(new[] { DifficultyLevel.Orange }, store.Data.LevelsOfCourse(13));
            Assert.AreEqual("Öppen 5", store.Data.ClassNamesOfCourse(13));
            Assert.AreEqual(store.Data.Classes.Count, store.Data.Classes.Select(c => c.Id).Distinct().Count());

            undomgr.Undo();
            Assert.AreEqual(0, store.Data.Classes.Count);
        }
    }
}
