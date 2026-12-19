// Zones and corridors for PurplePen (PurplePenZones fork).
// Names and descriptive texts for zones, corridors, starts and finishes: shown in the
// information box on the map and in the properties dialog. Swedish for now; translation
// comes later with the rest of the fork's texts.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PurplePen.Zones
{
    /// <summary>View settings for zones and corridors on screen (not stored in the event).</summary>
    public static class ZoneViewSettings
    {
        public static bool ShowZones = true;
        public static bool ShowCorridors = true;
        public static bool ShowShortestRoutes = true;
        public static bool ShowNames = true;
        public static bool ShowWarnings = true;
        public static bool ShowFacilities = false;     // function places are hidden from the start, to keep the view clean
        public static bool ZonesOnTop = false;         // draw zones over corridors instead of under them
        public static bool TextOutline = true;         // thin white outline around texts
        public static bool ShowStartWalks = true;      // start places and the walk to them
        public static readonly HashSet<DifficultyLevel> HiddenLevels = new HashSet<DifficultyLevel>();

        // "Only courses": everything of the zone layer off at once, and back as it was.
        static (bool zones, bool corridors, bool routes, bool names, bool warnings, bool facilities, bool walks)? saved;

        public static bool OnlyCourses => saved.HasValue;

        public static void SetOnlyCourses(bool on)
        {
            if (on && !saved.HasValue) {
                saved = (ShowZones, ShowCorridors, ShowShortestRoutes, ShowNames, ShowWarnings, ShowFacilities, ShowStartWalks);
                ShowZones = ShowCorridors = ShowShortestRoutes = ShowNames = ShowWarnings = ShowFacilities = ShowStartWalks = false;
            }
            else if (!on && saved.HasValue) {
                (ShowZones, ShowCorridors, ShowShortestRoutes, ShowNames, ShowWarnings, ShowFacilities, ShowStartWalks) = saved.Value;
                saved = null;
            }
        }

        public static ZoneDrawingOptions CreateDrawingOptions()
        {
            ZoneDrawingOptions options = new ZoneDrawingOptions {
                ShowZones = ShowZones,
                ShowCorridors = ShowCorridors,
                ShowShortestRoutes = ShowShortestRoutes,
                ShowNames = ShowNames,
                ShowWarnings = ShowWarnings,
                ShowFacilities = ShowFacilities,
                ZonesOnTop = ZonesOnTop,
                TextOutline = TextOutline,
                ShowStartWalks = ShowStartWalks,
            };
            options.HiddenLevels.UnionWith(HiddenLevels);
            return options;
        }
    }

    public static class ZoneInfo
    {
        static readonly CultureInfo swedish = CultureInfo.GetCultureInfo("sv-SE");

        /// <summary>Kinds that an area zone can have (parking lines are chosen by layout instead).</summary>
        public static readonly ZoneKind[] AreaKinds = {
            ZoneKind.GameRefugeUnmarked, ZoneKind.GameRefugeOnMap, ZoneKind.GameRefugeTapedContinuous,
            ZoneKind.GameRefugeTapedIntermittent, ZoneKind.Parking, ZoneKind.Arena, ZoneKind.Transport,
            ZoneKind.NatureConsideration, ZoneKind.AvoidControls, ZoneKind.PreferControls,
            ZoneKind.GoodMobileCoverage, ZoneKind.PoorMobileCoverage,
        };

        public static string KindName(ZoneKind kind)
        {
            switch (kind) {
                case ZoneKind.GameRefugeUnmarked: return "Viltzon, omarkerad";
                case ZoneKind.GameRefugeOnMap: return "Viltzon på kartan, inte snitslad";
                case ZoneKind.GameRefugeTapedContinuous: return "Viltzon, snitslad hela vägen runt";
                case ZoneKind.GameRefugeTapedIntermittent: return "Viltzon, glest snitslad";
                case ZoneKind.Parking: return "Parkering";
                case ZoneKind.Arena: return "Arena";
                case ZoneKind.Transport: return "Transport";
                case ZoneKind.NatureConsideration: return "Speciell naturhänsyn";
                case ZoneKind.AvoidControls: return "Undvik kontroller här";
                case ZoneKind.PreferControls: return "Lägg kontroller här";
                case ZoneKind.GoodMobileCoverage: return "God mobiltäckning";
                case ZoneKind.PoorMobileCoverage: return "Dålig mobiltäckning";
                default: return kind.ToString();
            }
        }

        public static string ParkingLayoutName(ParkingLayout layout)
        {
            switch (layout) {
                case ParkingLayout.LineParallel: return "Längsparkering längs väg";
                case ParkingLayout.LinePerpendicular: return "Tvärsparkering längs väg";
                default: return "Parkeringsyta";
            }
        }

        public static string LevelName(DifficultyLevel level)
        {
            switch (level) {
                case DifficultyLevel.Green: return "Grön";
                case DifficultyLevel.White: return "Vit";
                case DifficultyLevel.Yellow: return "Gul";
                case DifficultyLevel.Orange: return "Orange";
                case DifficultyLevel.Red: return "Röd";
                case DifficultyLevel.Violet: return "Violett";
                case DifficultyLevel.Blue: return "Blå";
                case DifficultyLevel.Black: return "Svart";
                default: return level.ToString();
            }
        }

        /// <summary>A name for a start or finish: its own name, or "Start 3" / "Mål 4".</summary>
        public static string TerminalName(CorridorTerminal terminal)
        {
            if (!string.IsNullOrWhiteSpace(terminal.Name))
                return terminal.Name;
            return (terminal.IsFinish ? "Mål " : "Start ") + terminal.Id.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A name for any object: its own name, or what kind of object it is.</summary>
        public static string ObjectName(ZoneData data, ZoneObjectRef obj)
        {
            switch (obj.Kind) {
                case ZoneObjectKind.Zone:
                    Zone z = data.Zones.FirstOrDefault(x => x.Id == obj.Id);
                    if (z == null) return "";
                    if (!string.IsNullOrWhiteSpace(z.Name)) return z.Name;
                    return z.IsLine ? ParkingLayoutName(z.ParkingLayout) : KindName(z.Kind);
                case ZoneObjectKind.Corridor:
                    Corridor c = data.Corridors.FirstOrDefault(x => x.Id == obj.Id);
                    if (c == null) return "";
                    return !string.IsNullOrWhiteSpace(c.Name) ? c.Name : "Stråk " + LevelName(c.Level).ToLower(swedish);
                case ZoneObjectKind.Terminal:
                    CorridorTerminal t = data.FindTerminal(obj.Id);
                    return t == null ? "" : TerminalName(t);
                case ZoneObjectKind.Facility:
                    Facility f = data.FindFacility(obj.Id);
                    if (f == null) return "";
                    return !string.IsNullOrWhiteSpace(f.Name) ? f.Name : FacilityKindName(f.Kind);
                case ZoneObjectKind.StartRoute:
                    CorridorTerminal st = data.FindTerminal(obj.Id);
                    return st == null ? "" : "Väg till " + StartPlaces.Title(st);
                default:
                    return "";
            }
        }

        public static readonly FacilityKind[] FacilityKinds = {
            FacilityKind.Liquids, FacilityKind.Radio, FacilityKind.MapExchange, FacilityKind.FirstAid, FacilityKind.Other
        };

        public static string FacilityKindName(FacilityKind kind)
        {
            switch (kind) {
                case FacilityKind.Liquids: return "Vätska";
                case FacilityKind.Radio: return "Radiokontroll";
                case FacilityKind.MapExchange: return "Kartbyte";
                case FacilityKind.FirstAid: return "Sjukvård";
                default: return "Övrig funktion";
            }
        }

        /// <summary>Meters, rounded to 10 m as course lengths usually are: "850 m", "2 350 m".</summary>
        public static string FormatMeters(double meters)
        {
            return (Math.Round(meters / 10, MidpointRounding.AwayFromZero) * 10).ToString("#,0", swedish) + " m";
        }

        /// <summary>Square meters, or hectares above one hectare: "850 m²", "2,4 ha".</summary>
        public static string FormatArea(double squareMeters)
        {
            return squareMeters >= 10000
                ? (squareMeters / 10000).ToString("0.0", swedish) + " ha"
                : Math.Round(squareMeters).ToString("#,0", swedish) + " m²";
        }

        /// <summary>Text for a route: "Start → Mål: 2 350 m", or why there is no route.</summary>
        public static string RouteText(ZoneData data, TerminalPairRoute pair, double mapScale)
        {
            CorridorTerminal start = data.FindTerminal(pair.StartId), finish = data.FindTerminal(pair.FinishId);
            string names = $"{(start == null ? "?" : TerminalName(start))} → {(finish == null ? "?" : TerminalName(finish))}";
            switch (pair.Route.Status) {
                case RouteStatus.Ok: return $"{names}: {FormatMeters(ZoneGeometry.MapMmToMeters(pair.Route.LengthMm, mapScale))}";
                case RouteStatus.StartOutsideCorridor: return $"{names}: starten ligger utanför stråket";
                case RouteStatus.FinishOutsideCorridor: return $"{names}: målet ligger utanför stråket";
                case RouteStatus.StartInObstacle: return $"{names}: starten ligger i förbjudet område";
                case RouteStatus.FinishInObstacle: return $"{names}: målet ligger i förbjudet område";
                default: return $"{names}: ingen väg genom stråket";
            }
        }

        /// <summary>
        /// Title and text for the information box about an object. Returns false if the object doesn't exist.
        /// </summary>
        public static bool Describe(ZoneData data, ZoneObjectRef obj, double mapScale, ParkingSettings parking,
                                    out string title, out string text, IEnumerable<IReadOnlyList<System.Drawing.PointF>> mapObstacles = null)
        {
            title = ObjectName(data, obj);
            StringBuilder sb = new StringBuilder();

            switch (obj.Kind) {
                case ZoneObjectKind.Zone: {
                    Zone z = data.Zones.FirstOrDefault(x => x.Id == obj.Id);
                    if (z == null) { text = ""; return false; }
                    if (z.IsLine) {
                        sb.AppendLine(ParkingLayoutName(z.ParkingLayout));
                        sb.AppendLine("Längd: " + FormatMeters(ZoneGeometry.MapMmToMeters(ZoneGeometry.PolylineLength(z.Points), mapScale)));
                    }
                    else {
                        sb.AppendLine(KindName(z.Kind));
                        sb.AppendLine("Yta: " + FormatArea(ZoneGeometry.MapMm2ToSquareMeters(ZoneGeometry.Area(z.Points), mapScale)));
                        sb.AppendLine("Omkrets: " + FormatMeters(ZoneGeometry.MapMmToMeters(ZoneGeometry.Perimeter(z.Points), mapScale)));
                    }
                    if (z.Kind == ZoneKind.Parking)
                        sb.AppendLine("Uppskattat antal bilar: " + ParkingEstimate.EstimateCars(z, mapScale, parking).ToString(swedish));
                    if (ZoneKindInfo.IsTaped(z.Kind))
                        sb.AppendLine("Snitsel: " + (string.IsNullOrWhiteSpace(z.TapeType) ? "(typ inte angiven)" : z.TapeType));
                    if (!string.IsNullOrWhiteSpace(z.Comment))
                        sb.AppendLine(z.Comment);
                    break;
                }
                case ZoneObjectKind.Corridor: {
                    Corridor c = data.Corridors.FirstOrDefault(x => x.Id == obj.Id);
                    if (c == null) { text = ""; return false; }
                    sb.AppendLine("Stråk, " + LevelName(c.Level).ToLower(swedish));
                    List<TerminalPairRoute> routes = CorridorAnalysis.RoutesForAllPairs(data, c, mapObstacles);
                    if (routes.Count == 0)
                        sb.AppendLine("Inga starter och mål valda");
                    else {
                        sb.AppendLine("Kortaste väg:");
                        foreach (TerminalPairRoute pair in routes)
                            sb.AppendLine("  " + RouteText(data, pair, mapScale));
                    }
                    (double min, double max)? target = CourseLengths.TargetRangeOfLevel(data, c.Level);
                    if (target.HasValue)
                        sb.AppendLine($"Riktlängd för klasser i {LevelName(c.Level).ToLower(swedish)}: {CourseLengths.FormatRange(target.Value)}");
                    if (mapScale > 0) {
                        List<IReadOnlyList<PointF>> ways = routes.Where(r => r.Route.Found).Select(r => (IReadOnlyList<PointF>)r.Route.Points).ToList();
                        NarrowPassage narrowest = ways.Count > 0 ? CorridorWidth.Narrowest(c.Points, ways) : null;
                        if (narrowest != null) {
                            double meters = ZoneGeometry.MapMmToMeters(narrowest.WidthMm, mapScale);
                            sb.AppendLine($"Smalast där vägen passerar: {Math.Round(meters):0} m" + (meters < CorridorWidth.NarrowMeters ? " (smalt)" : ""));
                        }
                    }
                    break;
                }
                case ZoneObjectKind.Terminal: {
                    CorridorTerminal t = data.FindTerminal(obj.Id);
                    if (t == null) { text = ""; return false; }
                    sb.AppendLine(t.IsFinish ? "Mål för stråk" : "Start för stråk");
                    List<string> users = data.Corridors.Where(c => c.StartIds.Contains(t.Id) || c.FinishIds.Contains(t.Id))
                        .Select(c => ObjectName(data, new ZoneObjectRef(ZoneObjectKind.Corridor, c.Id))).ToList();
                    sb.AppendLine(users.Count == 0 ? "Används inte av något stråk" : "Används av: " + string.Join(", ", users));
                    if (t.IsStartPlace) {
                        sb.AppendLine("Startplats: " + StartPlaces.Title(t));
                        List<string> classes = StartPlaces.Entries(t.StartClasses);
                        if (classes.Count > 0)
                            sb.AppendLine($"Klasser ({classes.Count}): " + string.Join(", ", classes));
                        sb.AppendLine("Från arenan: " + StartPlaces.WalkText(StartPlaces.Walk(data, t, mapScale)));
                    }
                    break;
                }
                case ZoneObjectKind.StartRoute: {
                    CorridorTerminal t = data.FindTerminal(obj.Id);
                    if (t == null) { text = ""; return false; }
                    sb.AppendLine("Väg från arenans närmaste kant till " + StartPlaces.Title(t));
                    sb.AppendLine(StartPlaces.WalkText(StartPlaces.Walk(data, t, mapScale)));
                    sb.AppendLine(t.Via.Count == 0 ? "Fågelvägen. Dra i linjen för att lägga till brytpunkter." : $"{t.Via.Count} brytpunkter. Ta bort linjen för att räta ut den till fågelvägen.");
                    break;
                }
                case ZoneObjectKind.Facility: {
                    Facility f = data.FindFacility(obj.Id);
                    if (f == null) { text = ""; return false; }
                    sb.AppendLine("Funktionsplats: " + FacilityKindName(f.Kind).ToLower(swedish));
                    sb.AppendLine("Ungefärligt läge. Syns på planeringskartan, aldrig på tävlingskartan.");
                    break;
                }
            }

            text = sb.ToString().TrimEnd();
            return true;
        }
    }
}
