// Zones and corridors for PurplePen (PurplePenZones fork).
// Reads the areas with symbol 520 ("area that shall not be entered") from the loaded map file.

using System.Collections.Generic;
using System.Drawing;
using PurplePen.MapModel;

namespace PurplePen.Zones
{
    // The map's symbols are written out in full: PurplePen has its own Symbol class for
    // control description symbols.
    public static class ZoneMapReader
    {
        /// <summary>
        /// Reads the 520 areas of the map shown in mapDisplay into ZoneMapObstacles. With no map,
        /// or a bitmap or PDF map, there are none. Errors leave no areas rather than stopping PurplePen.
        /// </summary>
        public static void Update(MapDisplay mapDisplay)
        {
            List<PointF[]> outlines = new List<PointF[]>();
            try {
                Map map = mapDisplay?.ZonesMap;
                if (map != null) {
                    using (map.Read()) {
                        foreach (PurplePen.MapModel.Symbol symbol in map.AllSymbols) {
                            if (symbol is PurplePen.MapModel.AreaSymbol area && ZoneMapObstacles.IsOutOfBoundsSymbol(area.Definition?.SymbolId)) {
                                PointF[] points = area.Path?.MainPath?.FlattenedPoints;
                                if (points != null && points.Length >= 3)
                                    outlines.Add(points);
                            }
                        }
                    }
                }
            }
            catch (System.Exception) {
                outlines.Clear();
            }
            ZoneMapObstacles.Set(outlines);
        }
    }
}
