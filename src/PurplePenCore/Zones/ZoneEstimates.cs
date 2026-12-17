// Zones and corridors for PurplePen (PurplePenZones fork).
// Estimates computed from zones: number of parking spaces, and meters of tape per tape type.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.Zones
{
    /// <summary>Space needed per car. Defaults are rules of thumb and can be changed per event.</summary>
    public class ParkingSettings
    {
        public double MetersPerCarParallel = 6.0;        // längsparkering
        public double MetersPerCarPerpendicular = 2.5;   // tvärsparkering
        public double SquareMetersPerCarArea = 25.0;     // parking area, including driving lanes
    }

    public static class ParkingEstimate
    {
        /// <summary>Estimated number of cars that fit in a parking zone. 0 for zones that aren't parking.</summary>
        public static int EstimateCars(Zone zone, double mapScale, ParkingSettings settings)
        {
            if (zone.Kind != ZoneKind.Parking || mapScale <= 0)
                return 0;

            double cars;
            switch (zone.ParkingLayout) {
                case ParkingLayout.LineParallel:
                    cars = ZoneGeometry.MapMmToMeters(ZoneGeometry.PolylineLength(zone.Points), mapScale) / settings.MetersPerCarParallel;
                    break;
                case ParkingLayout.LinePerpendicular:
                    cars = ZoneGeometry.MapMmToMeters(ZoneGeometry.PolylineLength(zone.Points), mapScale) / settings.MetersPerCarPerpendicular;
                    break;
                default:
                    cars = ZoneGeometry.MapMm2ToSquareMeters(ZoneGeometry.Area(zone.Points), mapScale) / settings.SquareMetersPerCarArea;
                    break;
            }
            // A tiny tolerance so that 59.9999 from rounding of coordinates counts as 60.
            return (int)Math.Floor(cars + 1e-6);
        }

        public static int EstimateTotalCars(ZoneData data, double mapScale, ParkingSettings settings)
        {
            return data.Zones.Sum(z => EstimateCars(z, mapScale, settings));
        }
    }

    /// <summary>
    /// A tape length entered by hand, for tape that isn't drawn exactly, such as the finish
    /// funnel ("spurtfålla") or tape from the start to the start point.
    /// </summary>
    public class ManualTapeItem
    {
        public string Description = "";
        public string TapeType = "";
        public double Meters;

        public ManualTapeItem Clone() => (ManualTapeItem)MemberwiseClone();
    }

    public class TapeListLine
    {
        public string TapeType;
        public double MetersFromZones;
        public double MetersEntered;
        public double TotalMeters => MetersFromZones + MetersEntered;
    }

    public static class TapeList
    {
        /// <summary>
        /// Meters of tape per tape type: the boundaries of taped zones plus lengths entered by hand.
        /// Intermittently taped zones count their whole boundary too; the amount actually used depends
        /// on the spacing, which can be allowed for by hand.
        /// </summary>
        public static List<TapeListLine> Compute(ZoneData data, double mapScale, IEnumerable<ManualTapeItem> manualItems)
        {
            Dictionary<string, TapeListLine> lines = new Dictionary<string, TapeListLine>();

            TapeListLine LineFor(string tapeType)
            {
                string key = (tapeType ?? "").Trim();
                if (!lines.TryGetValue(key, out TapeListLine line))
                    lines.Add(key, line = new TapeListLine { TapeType = key });
                return line;
            }

            foreach (Zone zone in data.Zones) {
                if (!zone.IsLine && ZoneKindInfo.IsTaped(zone.Kind))
                    LineFor(zone.TapeType).MetersFromZones += ZoneGeometry.MapMmToMeters(ZoneGeometry.Perimeter(zone.Points), mapScale);
            }

            if (manualItems != null) {
                foreach (ManualTapeItem item in manualItems)
                    LineFor(item.TapeType).MetersEntered += item.Meters;
            }

            return lines.Values.OrderBy(l => l.TapeType, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>Extra to order on top of the computed length, for knots, trees and mistakes: 10 %.</summary>
        public const double OrderMargin = 0.10;

        /// <summary>The length to order: the total plus the margin, rounded up to whole 50 m.</summary>
        public static double MetersToOrder(double totalMeters)
            => totalMeters <= 0 ? 0 : Math.Ceiling(totalMeters * (1 + OrderMargin) / 50) * 50;

        /// <summary>The taped zones with their boundary length in meters, in the order they were drawn.</summary>
        public static List<(Zone zone, double meters)> PerZone(ZoneData data, double mapScale)
        {
            return data.Zones.Where(z => !z.IsLine && ZoneKindInfo.IsTaped(z.Kind) && z.Points.Length >= 3)
                       .Select(z => (z, ZoneGeometry.MapMmToMeters(ZoneGeometry.Perimeter(z.Points), mapScale)))
                       .ToList();
        }

        /// <summary>The whole list as text, to copy into a mail or a document.</summary>
        public static string Report(ZoneData data, double mapScale, IEnumerable<ManualTapeItem> manualItems, string eventTitle = null)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("Materiallista snitsel" + (string.IsNullOrWhiteSpace(eventTitle) ? "" : " \u2013 " + eventTitle.Trim()));
            sb.AppendLine();

            List<(Zone zone, double meters)> zones = PerZone(data, mapScale);
            sb.AppendLine("Zoner:");
            if (zones.Count == 0)
                sb.AppendLine("  (inga snitslade zoner)");
            foreach ((Zone zone, double meters) in zones) {
                string name = ZoneInfo.ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Zone, zone.Id));
                string intermittent = zone.Kind == ZoneKind.GameRefugeTapedIntermittent ? " (glest snitslad, hela omkretsen räknad)" : "";
                sb.AppendLine($"  {name}: {ZoneInfo.FormatMeters(meters)}{TapeText(zone.TapeType)}{intermittent}");
            }

            List<ManualTapeItem> manual = (manualItems ?? Enumerable.Empty<ManualTapeItem>()).Where(m => m.Meters > 0).ToList();
            if (manual.Count > 0) {
                sb.AppendLine();
                sb.AppendLine("Inmatat:");
                foreach (ManualTapeItem item in manual)
                    sb.AppendLine($"  {(string.IsNullOrWhiteSpace(item.Description) ? "(utan beskrivning)" : item.Description.Trim())}: {ZoneInfo.FormatMeters(item.Meters)}{TapeText(item.TapeType)}");
            }

            sb.AppendLine();
            sb.AppendLine($"Summa per snitsel (att beställa: +{OrderMargin * 100:0} %, uppåt till hela 50 m):");
            List<TapeListLine> lines = Compute(data, mapScale, manual);
            if (lines.Count == 0)
                sb.AppendLine("  (ingen snitsel)");
            foreach (TapeListLine line in lines) {
                string type = string.IsNullOrWhiteSpace(line.TapeType) ? "Ej angiven snitsel" : line.TapeType;
                sb.AppendLine($"  {type}: {ZoneInfo.FormatMeters(line.TotalMeters)} \u2013 beställ {ZoneInfo.FormatMeters(MetersToOrder(line.TotalMeters))}");
            }
            return sb.ToString().TrimEnd();
        }

        static string TapeText(string tapeType) => string.IsNullOrWhiteSpace(tapeType) ? "" : ", " + tapeType.Trim();
    }
}
