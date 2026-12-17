// Zones and corridors for PurplePen (PurplePenZones fork).
// Target course lengths from km-times: course length = winning time / km-time.
//
// The terrain is set by the km-time of one reference class on this map (by default H21 = 5.90
// min/km, the table's own value). All other classes are scaled by the same ratio. A class can
// also be given its own target length, for classes without a km-time (youth, open classes, 80+).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace PurplePen.Zones
{
    public enum RaceDistance { Middle, Long }

    /// <summary>The km-time setting of an event: one reference class and its km-time on this map.</summary>
    public class KmTimeSettings
    {
        public const string DefaultReferenceClass = "H21";
        public const double DefaultKmTime = 5.90;

        public string ReferenceClass = DefaultReferenceClass;
        public double ReferenceKmTime = DefaultKmTime;   // min/km
        public RaceDistance Distance = RaceDistance.Middle;

        public bool IsDefault => ReferenceClass == DefaultReferenceClass && Math.Abs(ReferenceKmTime - DefaultKmTime) < 1e-9 && Distance == RaceDistance.Middle;

        public KmTimeSettings Clone() => (KmTimeSettings)MemberwiseClone();
    }

    /// <summary>What is known about the length of one class.</summary>
    public class ClassLength
    {
        public ZoneClass Class;
        public double? KmTime;          // min/km on this map, null if the table has no such class
        public double? WinningTime;     // minutes
        public double? TargetKm;        // the class's own target if it has one, else from the table
        public bool IsOwnTarget;        // true if TargetKm is the class's own value
    }

    public static class CourseLengths
    {
        static readonly Regex classPattern = new Regex(@"^\s*([HDMWF])\s*(\d{1,2})(?!\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly CultureInfo swedish = CultureInfo.GetCultureInfo("sv-SE");

        /// <summary>Sex and age of a class name such as "H21", "D45", "H21K" or "W35". False for "Öppen 3".</summary>
        public static bool TryParseClass(string name, out Sex sex, out int age)
        {
            sex = Sex.Men;
            age = 0;
            if (name == null)
                return false;
            Match m = classPattern.Match(name);
            if (!m.Success)
                return false;
            char c = char.ToUpperInvariant(m.Groups[1].Value[0]);
            sex = (c == 'H' || c == 'M') ? Sex.Men : Sex.Women;
            age = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            return true;
        }

        /// <summary>Names of the classes the table has a km-time for: "H16", "D16", ... "D75".</summary>
        public static List<string> TableClassNames(KmTimeTable table = null)
        {
            table = table ?? KmTimeTable.CreateDefault();
            return table.Entries.OrderBy(e => e.Age).ThenBy(e => e.Sex)
                        .Select(e => (e.Sex == Sex.Men ? "H" : "D") + e.Age.ToString(CultureInfo.InvariantCulture)).ToList();
        }

        /// <summary>The default table, scaled to this map's terrain by the reference class's km-time.</summary>
        public static KmTimeTable TableFor(KmTimeSettings settings)
        {
            KmTimeTable table = KmTimeTable.CreateDefault();
            if (settings != null && settings.ReferenceKmTime > 0 &&
                TryParseClass(settings.ReferenceClass, out Sex sex, out int age) && table.Find(sex, age) != null)
            {
                table.SetKmTime(sex, age, settings.ReferenceKmTime);
            }
            return table;
        }

        /// <summary>Km-time, winning time and target length of a class.</summary>
        public static ClassLength For(ZoneClass zoneClass, KmTimeTable table, RaceDistance distance)
        {
            ClassLength result = new ClassLength { Class = zoneClass };
            if (TryParseClass(zoneClass.Name, out Sex sex, out int age)) {
                KmTimeEntry entry = table.Find(sex, age);
                if (entry != null) {
                    result.KmTime = table.KmTime(sex, age);
                    if (distance == RaceDistance.Middle) {
                        result.WinningTime = entry.MiddleWinningTime > 0 ? entry.MiddleWinningTime : (double?)null;
                    }
                    else if (entry.LongCourseLength > 0) {
                        // The table gives the long course length at its own terrain; the winning time
                        // that goes with it stays the same when the terrain is slower or faster.
                        result.WinningTime = entry.LongCourseLength * entry.BaseKmTime;
                    }
                    if (result.WinningTime.HasValue && result.KmTime.HasValue)
                        result.TargetKm = result.WinningTime.Value / result.KmTime.Value;
                }
            }

            if (zoneClass.TargetKm.HasValue && zoneClass.TargetKm.Value > 0) {
                result.TargetKm = zoneClass.TargetKm.Value;
                result.IsOwnTarget = true;
                if (result.KmTime.HasValue)
                    result.WinningTime = result.TargetKm.Value * result.KmTime.Value;
            }
            return result;
        }

        public static List<ClassLength> ForAll(ZoneData data)
        {
            KmTimeTable table = TableFor(data.KmTime);
            return data.Classes.Select(c => For(c, table, data.KmTime.Distance)).ToList();
        }

        /// <summary>Shortest and longest target length in km of the classes that match, or null if none has one.</summary>
        public static (double min, double max)? TargetRange(ZoneData data, Func<ZoneClass, bool> which)
        {
            KmTimeTable table = TableFor(data.KmTime);
            List<double> targets = data.Classes.Where(which)
                .Select(c => For(c, table, data.KmTime.Distance).TargetKm)
                .Where(t => t.HasValue).Select(t => t.Value).ToList();
            if (targets.Count == 0)
                return null;
            return (targets.Min(), targets.Max());
        }

        public static (double min, double max)? TargetRangeOfCourse(ZoneData data, int courseId)
            => courseId == 0 ? null : TargetRange(data, c => c.CourseId == courseId);

        public static (double min, double max)? TargetRangeOfLevel(ZoneData data, DifficultyLevel level)
            => TargetRange(data, c => c.Level == level);

        /// <summary>"4,5 km", always with one decimal.</summary>
        public static string FormatKm(double km) => km.ToString("0.0", swedish) + " km";

        /// <summary>"4,5 km" or "4,5–5,0 km".</summary>
        public static string FormatRange((double min, double max) range)
        {
            string min = range.min.ToString("0.0", swedish), max = range.max.ToString("0.0", swedish);
            return min == max ? min + " km" : min + "–" + max + " km";
        }

        /// <summary>"6,40" for a km-time in min/km.</summary>
        public static string FormatKmTime(double minutesPerKm) => minutesPerKm.ToString("0.00", swedish);

        /// <summary>"33 min".</summary>
        public static string FormatMinutes(double minutes) => Math.Round(minutes).ToString("0", swedish) + " min";

        /// <summary>
        /// Reads a km-time typed as "6,4", "6.40" or "6:24" (minutes and seconds). False if it isn't one.
        /// </summary>
        public static bool TryParseKmTime(string text, out double minutesPerKm)
        {
            minutesPerKm = 0;
            if (string.IsNullOrWhiteSpace(text))
                return false;
            text = text.Trim();
            int colon = text.IndexOf(':');
            if (colon >= 0) {
                if (!int.TryParse(text.Substring(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out int min) ||
                    !int.TryParse(text.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int sec) ||
                    min < 0 || sec < 0 || sec >= 60)
                    return false;
                minutesPerKm = min + sec / 60.0;
            }
            else if (!TryParseNumber(text, out minutesPerKm)) {
                return false;
            }
            return minutesPerKm > 0 && minutesPerKm < 100;
        }

        /// <summary>Reads a length in km typed with a decimal comma or point. Empty text gives null.</summary>
        public static bool TryParseKm(string text, out double? km)
        {
            km = null;
            if (string.IsNullOrWhiteSpace(text))
                return true;
            string t = text.Trim();
            if (t.EndsWith("km", StringComparison.OrdinalIgnoreCase))
                t = t.Substring(0, t.Length - 2).Trim();
            if (!TryParseNumber(t, out double value) || value <= 0 || value > 100)
                return false;
            km = value;
            return true;
        }

        static bool TryParseNumber(string text, out double value)
        {
            return double.TryParse(text.Replace(',', '.').Replace(" ", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>
        /// Text that compares a course's length with its target: "5,2 km, riktlängd 4,5–4,8 km (+8 %)".
        /// The percentage is left out when the length is within the range.
        /// </summary>
        public static string CompareText(double? lengthKm, (double min, double max)? target)
        {
            List<string> parts = new List<string>();
            if (lengthKm.HasValue && lengthKm.Value > 0)
                parts.Add(FormatKm(lengthKm.Value));
            if (target.HasValue) {
                string text = "riktlängd " + FormatRange(target.Value);
                double? deviation = Deviation(lengthKm, target);
                if (deviation.HasValue && Math.Abs(deviation.Value) >= 0.005)
                    text += " (" + FormatPercent(deviation.Value) + ")";
                parts.Add(text);
            }
            return string.Join(", ", parts);
        }

        /// <summary>How far outside the target range a length is, as a fraction: +0.08 is 8 % too long. 0 inside.</summary>
        public static double? Deviation(double? lengthKm, (double min, double max)? target)
        {
            if (!lengthKm.HasValue || lengthKm.Value <= 0 || !target.HasValue)
                return null;
            double length = Math.Round(lengthKm.Value, 1), min = Math.Round(target.Value.min, 1), max = Math.Round(target.Value.max, 1);
            if (length > max)
                return (length - max) / max;
            if (length < min)
                return (length - min) / min;
            return 0;
        }

        public static string FormatPercent(double fraction)
        {
            int percent = (int)Math.Round(fraction * 100, MidpointRounding.AwayFromZero);
            return (percent > 0 ? "+" : percent < 0 ? "−" : "") + Math.Abs(percent).ToString(CultureInfo.InvariantCulture) + " %";
        }
    }
}
