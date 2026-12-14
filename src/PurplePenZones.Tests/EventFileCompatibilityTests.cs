using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen;
using PurplePen.MapModel;

namespace PurplePenZones.Tests
{
    /// <summary>
    /// Checks that an event file with zones and corridors still opens in the unchanged
    /// event reader of PurplePen, which is what the original program uses.
    /// </summary>
    [TestClass]
    public class EventFileCompatibilityTests
    {
        static string FindTestFile(string name)
        {
            for (DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent) {
                string candidate = Path.Combine(dir.FullName, "TestFiles", name);
                if (File.Exists(candidate))
                    return candidate;
            }
            throw new FileNotFoundException(name);
        }

        const string ZonesElement =
            "  <zones-and-corridors version=\"1\">\n" +
            "    <terminal id=\"1\" kind=\"start\" x=\"10\" y=\"10\" />\n" +
            "    <zone id=\"2\" kind=\"game-refuge-taped-continuous\" tape-type=\"blå/gul\">\n" +
            "      <location x=\"0\" y=\"0\" /><location x=\"10\" y=\"0\" /><location x=\"10\" y=\"10\" />\n" +
            "    </zone>\n" +
            "    <corridor id=\"3\" level=\"orange\"><location x=\"0\" y=\"0\" /><start terminal=\"1\" /></corridor>\n" +
            "  </zones-and-corridors>\n";

        [TestMethod]
        public void OriginalReaderIgnoresZonesAtEndOfFile()
        {
            // An event with controls, courses and many special objects, which existing tests load.
            // Its special objects are last in the file, so the zones come right after them.
            string original = FindTestFile(Path.Combine("queryevent", "specials.ppen"));
            string text = File.ReadAllText(original);
            int end = text.LastIndexOf("</course-scribe-event>", StringComparison.Ordinal);
            Assert.IsTrue(end > 0);
            string withZones = text.Substring(0, end) + ZonesElement + text.Substring(end);

            // With a print area in the file, the reader doesn't open the map file, which would
            // need graphics services that aren't set up in this test.
            text = WithPrintArea(text);
            withZones = WithPrintArea(withZones);

            string tempFile = Path.Combine(Path.GetTempPath(), "zones-compat-" + Guid.NewGuid().ToString("N") + ".ppen");
            string plainFile = Path.Combine(Path.GetTempPath(), "zones-compat-plain-" + Guid.NewGuid().ToString("N") + ".ppen");
            try {
                File.WriteAllText(tempFile, withZones);
                File.WriteAllText(plainFile, text);

                EventDB plain = new EventDB(new UndoMgr(10));
                plain.Load(plainFile);

                EventDB zoned = new EventDB(new UndoMgr(10));
                zoned.Load(tempFile);
                zoned.Validate();

                Assert.IsTrue(plain.AllControlPointPairs.Any());
                Assert.IsTrue(plain.AllSpecialPairs.Any());
                Assert.AreEqual(plain.AllControlPointPairs.Count(), zoned.AllControlPointPairs.Count());
                Assert.AreEqual(plain.AllCoursePairs.Count(), zoned.AllCoursePairs.Count());
                Assert.AreEqual(plain.AllSpecialPairs.Count(), zoned.AllSpecialPairs.Count());
            }
            finally {
                File.Delete(tempFile);
                File.Delete(plainFile);
            }
        }

        static string WithPrintArea(string eventText)
        {
            const string printArea = "    <print-area automatic=\"true\" restrict-to-page-size=\"true\" left=\"0\" top=\"0\" right=\"0\" bottom=\"0\" page-width=\"1100\" page-height=\"1700\" page-margins=\"25\" page-landscape=\"true\" />\r\n";
            int index = eventText.IndexOf("</event>", StringComparison.Ordinal);
            Assert.IsTrue(index > 0);
            return eventText.Substring(0, index) + printArea + "  " + eventText.Substring(index);
        }
    }
}
