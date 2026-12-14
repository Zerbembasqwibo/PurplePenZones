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
    }
}
