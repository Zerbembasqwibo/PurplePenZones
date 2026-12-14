// Zones and corridors for PurplePen (PurplePenZones fork).
// Km-times per sex and age, used to compute course lengths from winning times and back.
//
// The defaults come from "Lathund för banläggare" (John Vallin's km-times from five-day
// stages, adjusted), with H21 = 5.90 min/km. The terrain is taken into account by entering the
// km-time of any one class for this map: all classes are then scaled by the same ratio.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace PurplePen.Zones
{
    public enum Sex { Men, Women }

    public class KmTimeEntry
    {
        public Sex Sex;
        public int Age;                     // 16, 18, 20, 21, 35, ...
        public double BaseKmTime;           // min/km at the table's reference terrain
        public double MiddleWinningTime;    // wanted winning time for middle distance, minutes
        public double LongCourseLength;     // course length for long distance, km
    }

    public class KmTimeTable
    {
        readonly List<KmTimeEntry> entries;
        double scale = 1.0;   // terrain factor: entered km-time / base km-time

        public KmTimeTable(IEnumerable<KmTimeEntry> entries)
        {
            this.entries = entries.ToList();
        }

        public IReadOnlyList<KmTimeEntry> Entries => entries;

        /// <summary>Factor that all base km-times are multiplied by for this map's terrain.</summary>
        public double TerrainFactor => scale;

        public KmTimeEntry Find(Sex sex, int age) => entries.FirstOrDefault(e => e.Sex == sex && e.Age == age);

        /// <summary>
        /// Sets the km-time of one class for this map. All classes are scaled by the same ratio.
        /// </summary>
        public void SetKmTime(Sex sex, int age, double minutesPerKm)
        {
            KmTimeEntry entry = Find(sex, age) ?? throw new ArgumentException($"No km-time for {sex} {age}");
            if (minutesPerKm <= 0)
                throw new ArgumentOutOfRangeException(nameof(minutesPerKm));
            scale = minutesPerKm / entry.BaseKmTime;
        }

        /// <summary>Km-time of a class on this map, or null if the class has no km-time (e.g. 10–14, 80+).</summary>
        public double? KmTime(Sex sex, int age)
        {
            KmTimeEntry entry = Find(sex, age);
            return entry == null ? (double?)null : entry.BaseKmTime * scale;
        }

        /// <summary>Course length in km that gives the wanted winning time.</summary>
        public double? CourseLength(Sex sex, int age, double winningMinutes)
        {
            double? kmTime = KmTime(sex, age);
            return kmTime.HasValue ? winningMinutes / kmTime.Value : (double?)null;
        }

        /// <summary>Expected winning time in minutes for a course length in km.</summary>
        public double? WinningTime(Sex sex, int age, double courseKm)
        {
            double? kmTime = KmTime(sex, age);
            return kmTime.HasValue ? courseKm * kmTime.Value : (double?)null;
        }

        /// <summary>Middle distance course length from the table's wanted winning time.</summary>
        public double? MiddleCourseLength(Sex sex, int age)
        {
            KmTimeEntry entry = Find(sex, age);
            return entry == null ? null : CourseLength(sex, age, entry.MiddleWinningTime);
        }

        /// <summary>Long distance winning time from the table's course length.</summary>
        public double? LongWinningTime(Sex sex, int age)
        {
            KmTimeEntry entry = Find(sex, age);
            return entry == null ? null : WinningTime(sex, age, entry.LongCourseLength);
        }

        /// <summary>Rounds a length to the nearest step, e.g. 0.5 km.</summary>
        public static double RoundToStep(double km, double step)
        {
            return Math.Round(km / step, MidpointRounding.AwayFromZero) * step;
        }

        /// <summary>Default table, H21 = 5.90 min/km.</summary>
        public static KmTimeTable CreateDefault()
        {
            // age, men km-time, women km-time, middle winning time, long length men, long length women
            double[,] rows = {
                { 16,  6.96,  8.63, 28,  5.5, 5.0 },
                { 18,  6.51,  8.02, 29,  6.5, 5.0 },
                { 20,  6.30,  7.81, 31,  7.0, 5.5 },
                { 21,  5.90,  7.22, 33, 10.0, 8.0 },
                { 35,  6.58,  8.75, 33,  8.0, 6.0 },
                { 40,  6.90,  8.85, 33,  7.5, 5.0 },
                { 45,  7.24,  9.76, 33,  6.5, 4.5 },
                { 50,  7.91, 10.55, 33,  6.0, 4.0 },
                { 55,  8.44, 11.08, 32,  5.5, 4.0 },
                { 60,  8.87, 11.78, 31,  5.0, 3.5 },
                { 65,  9.59, 13.13, 30,  4.5, 3.5 },
                { 70, 10.77, 13.66, 30,  4.0, 3.0 },
                { 75, 12.40, 16.67, 30,  3.5, 3.0 },
            };

            List<KmTimeEntry> list = new List<KmTimeEntry>();
            for (int i = 0; i < rows.GetLength(0); ++i) {
                int age = (int)rows[i, 0];
                list.Add(new KmTimeEntry { Sex = Sex.Men, Age = age, BaseKmTime = rows[i, 1], MiddleWinningTime = rows[i, 3], LongCourseLength = rows[i, 4] });
                list.Add(new KmTimeEntry { Sex = Sex.Women, Age = age, BaseKmTime = rows[i, 2], MiddleWinningTime = rows[i, 3], LongCourseLength = rows[i, 5] });
            }
            return new KmTimeTable(list);
        }

        /// <summary>
        /// Reads a table from CSV text. One class per line: sex (H/M or D/W), age, km-time (min/km),
        /// middle winning time (min), long course length (km). Separator ';' or tab; decimal comma
        /// or point. Lines that don't start with a sex and an age (headers, blank lines) are skipped.
        /// </summary>
        public static KmTimeTable ReadCsv(TextReader reader)
        {
            List<KmTimeEntry> list = new List<KmTimeEntry>();
            string line;
            while ((line = reader.ReadLine()) != null) {
                string[] fields = line.Split(';', '\t').Select(f => f.Trim()).ToArray();
                if (fields.Length < 3)
                    continue;

                Sex sex;
                string s = fields[0].ToUpperInvariant();
                if (s == "H" || s == "M") sex = Sex.Men;
                else if (s == "D" || s == "W" || s == "F") sex = Sex.Women;
                else continue;

                if (!int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int age))
                    continue;
                if (!TryParseNumber(fields[2], out double kmTime) || kmTime <= 0)
                    continue;

                KmTimeEntry entry = new KmTimeEntry { Sex = sex, Age = age, BaseKmTime = kmTime };
                if (fields.Length > 3 && TryParseNumber(fields[3], out double middle))
                    entry.MiddleWinningTime = middle;
                if (fields.Length > 4 && TryParseNumber(fields[4], out double longLength))
                    entry.LongCourseLength = longLength;
                list.Add(entry);
            }
            return new KmTimeTable(list);
        }

        static bool TryParseNumber(string text, out double value)
        {
            return double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }
}
