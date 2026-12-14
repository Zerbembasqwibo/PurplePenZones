using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen.Zones;

namespace PurplePenZones.Tests
{
    [TestClass]
    public class KmTimeTableTests
    {
        static readonly int[] ages = { 16, 18, 20, 21, 35, 40, 45, 50, 55, 60, 65, 70, 75 };

        // "Ger banl" (middle) and "ger tid" (long) from Lathund för banläggare, H21 = 5.90 min/km.
        static readonly double[] menMiddleKm = { 4.0, 4.5, 4.9, 5.6, 5.0, 4.8, 4.6, 4.2, 3.8, 3.5, 3.1, 2.8, 2.4 };
        static readonly int[] menLongMinutes = { 38, 42, 44, 59, 53, 52, 47, 47, 46, 44, 43, 43, 43 };
        static readonly double[] womenMiddleKm = { 3.2, 3.6, 4.0, 4.6, 3.8, 3.7, 3.4, 3.1, 2.9, 2.6, 2.3, 2.2, 1.8 };
        static readonly int[] womenLongMinutes = { 43, 40, 43, 58, 52, 44, 44, 42, 44, 41, 46, 41, 50 };

        [TestMethod]
        public void DefaultTableGivesTheSameResultsAsTheSheet()
        {
            KmTimeTable table = KmTimeTable.CreateDefault();
            for (int i = 0; i < ages.Length; ++i) {
                Assert.AreEqual(menMiddleKm[i], Math.Round(table.MiddleCourseLength(Sex.Men, ages[i]).Value, 1), 1e-9, $"H{ages[i]} middle");
                Assert.AreEqual(menLongMinutes[i], Math.Round(table.LongWinningTime(Sex.Men, ages[i]).Value), 1e-9, $"H{ages[i]} long");
                Assert.AreEqual(womenMiddleKm[i], Math.Round(table.MiddleCourseLength(Sex.Women, ages[i]).Value, 1), 1e-9, $"D{ages[i]} middle");
                Assert.AreEqual(womenLongMinutes[i], Math.Round(table.LongWinningTime(Sex.Women, ages[i]).Value), 1e-9, $"D{ages[i]} long");
            }
        }

        [TestMethod]
        public void SettingAnyClassScalesAllClasses()
        {
            KmTimeTable table = KmTimeTable.CreateDefault();
            table.SetKmTime(Sex.Women, 21, 7.22 * 1.1);   // terrain 10 % slower
            Assert.AreEqual(5.90 * 1.1, table.KmTime(Sex.Men, 21).Value, 1e-9);
            Assert.AreEqual(12.40 * 1.1, table.KmTime(Sex.Men, 75).Value, 1e-9);
            Assert.AreEqual(1.1, table.TerrainFactor, 1e-9);
        }

        [TestMethod]
        public void ClassesWithoutKmTime()
        {
            KmTimeTable table = KmTimeTable.CreateDefault();
            Assert.IsNull(table.KmTime(Sex.Men, 12));
            Assert.IsNull(table.CourseLength(Sex.Women, 80, 30));
        }

        [TestMethod]
        public void BothDirections()
        {
            KmTimeTable table = KmTimeTable.CreateDefault();
            Assert.AreEqual(33 / 5.90, table.CourseLength(Sex.Men, 21, 33).Value, 1e-9);
            Assert.AreEqual(10 * 5.90, table.WinningTime(Sex.Men, 21, 10).Value, 1e-9);
        }

        [TestMethod]
        public void RoundToHalfKilometer()
        {
            Assert.AreEqual(5.5, KmTimeTable.RoundToStep(5.59, 0.5), 1e-9);
            Assert.AreEqual(6.0, KmTimeTable.RoundToStep(5.75, 0.5), 1e-9);
            Assert.AreEqual(2.5, KmTimeTable.RoundToStep(2.4, 0.5), 1e-9);
        }

        [TestMethod]
        public void ReadCsv()
        {
            string csv = "Kön;Ålder;Kmtid;Medel;Lång\nH;21;5,90;33;10,0\nD\t21\t7.22\t33\t8\n\nX;1;2\n";
            KmTimeTable table = KmTimeTable.ReadCsv(new StringReader(csv));
            Assert.AreEqual(2, table.Entries.Count);
            Assert.AreEqual(5.90, table.KmTime(Sex.Men, 21).Value, 1e-9);
            Assert.AreEqual(8.0, table.Find(Sex.Women, 21).LongCourseLength, 1e-9);
        }
    }
}
