// Zones and corridors for PurplePen (PurplePenZones fork).
// Reading and writing zone data in the event file.
//
// The data is written as one <zones-and-corridors> element at the very end of the event file,
// after all special objects. The original PurplePen reads its element types in a fixed order
// and stops at the first element it doesn't expect, so it never reaches this element and
// opens the file normally. (If the file is then saved from the original program, the zones
// and corridors are lost.) Nothing here is stored as a new kind of special object, because
// the original program rejects special kinds it doesn't know.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Xml;

namespace PurplePen.Zones
{
    public static class ZoneXml
    {
        public const string ElementName = "zones-and-corridors";
        public const int CurrentVersion = 1;

        /// <summary>Writes the zone data. Writes nothing if there is no data.</summary>
        public static void Write(XmlWriter writer, ZoneData data)
        {
            if (data == null || data.IsEmpty)
                return;

            writer.WriteStartElement(ElementName);
            writer.WriteAttributeString("version", XmlConvert.ToString(CurrentVersion));

            foreach (CorridorTerminal t in data.Terminals) {
                writer.WriteStartElement("terminal");
                writer.WriteAttributeString("id", XmlConvert.ToString(t.Id));
                writer.WriteAttributeString("kind", t.IsFinish ? "finish" : "start");
                writer.WriteAttributeString("x", XmlConvert.ToString(t.Location.X));
                writer.WriteAttributeString("y", XmlConvert.ToString(t.Location.Y));
                if (t.ControlPointId != 0)
                    writer.WriteAttributeString("control", XmlConvert.ToString(t.ControlPointId));
                if (!string.IsNullOrEmpty(t.Name))
                    writer.WriteAttributeString("name", t.Name);
                if (!string.IsNullOrWhiteSpace(t.StartNumber))
                    writer.WriteAttributeString("start-number", t.StartNumber);
                if (!string.IsNullOrWhiteSpace(t.StartClasses))
                    writer.WriteAttributeString("start-classes", t.StartClasses);
                if (t.OtherStagesMeters.HasValue)
                    writer.WriteAttributeString("other-stages-m", XmlConvert.ToString(t.OtherStagesMeters.Value));
                if (t.Via.Count > 0)
                    writer.WriteAttributeString("via", WritePoints(t.Via));
                writer.WriteEndElement();
            }

            foreach (Facility f in data.Facilities) {
                writer.WriteStartElement("facility");
                writer.WriteAttributeString("id", XmlConvert.ToString(f.Id));
                writer.WriteAttributeString("kind", Facility.FileText(f.Kind));
                writer.WriteAttributeString("x", XmlConvert.ToString(f.Location.X));
                writer.WriteAttributeString("y", XmlConvert.ToString(f.Location.Y));
                if (!string.IsNullOrEmpty(f.Name))
                    writer.WriteAttributeString("name", f.Name);
                writer.WriteEndElement();
            }

            foreach (Zone z in data.Zones) {
                writer.WriteStartElement("zone");
                writer.WriteAttributeString("id", XmlConvert.ToString(z.Id));
                writer.WriteAttributeString("kind", ZoneKindInfo.ToFileText(z.Kind));
                if (z.Kind == ZoneKind.Parking)
                    writer.WriteAttributeString("parking-layout", ZoneKindInfo.ParkingLayoutToFileText(z.ParkingLayout));
                if (!string.IsNullOrEmpty(z.Name))
                    writer.WriteAttributeString("name", z.Name);
                if (!string.IsNullOrEmpty(z.TapeType))
                    writer.WriteAttributeString("tape-type", z.TapeType);
                WriteLocations(writer, z.Points);
                if (!string.IsNullOrEmpty(z.Comment))
                    writer.WriteElementString("comment", z.Comment);
                writer.WriteEndElement();
            }

            foreach (Corridor c in data.Corridors) {
                writer.WriteStartElement("corridor");
                writer.WriteAttributeString("id", XmlConvert.ToString(c.Id));
                writer.WriteAttributeString("level", DifficultyLevelInfo.ToFileText(c.Level));
                if (!string.IsNullOrEmpty(c.Name))
                    writer.WriteAttributeString("name", c.Name);
                if (c.Hidden)
                    writer.WriteAttributeString("hidden", "true");
                WriteLocations(writer, c.Points);
                foreach (int id in c.StartIds) {
                    writer.WriteStartElement("start");
                    writer.WriteAttributeString("terminal", XmlConvert.ToString(id));
                    writer.WriteEndElement();
                }
                foreach (int id in c.FinishIds) {
                    writer.WriteStartElement("finish");
                    writer.WriteAttributeString("terminal", XmlConvert.ToString(id));
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
            }

            foreach (ZoneClass c in data.Classes) {
                writer.WriteStartElement("class");
                writer.WriteAttributeString("id", XmlConvert.ToString(c.Id));
                writer.WriteAttributeString("name", c.Name ?? "");
                writer.WriteAttributeString("level", DifficultyLevelInfo.ToFileText(c.Level));
                if (c.CourseId != 0)
                    writer.WriteAttributeString("course", XmlConvert.ToString(c.CourseId));
                if (c.TargetKm.HasValue)
                    writer.WriteAttributeString("target-km", XmlConvert.ToString(c.TargetKm.Value));
                writer.WriteEndElement();
            }

            foreach (ManualTapeItem item in data.ManualTape) {
                writer.WriteStartElement("manual-tape");
                writer.WriteAttributeString("description", item.Description ?? "");
                writer.WriteAttributeString("tape", item.TapeType ?? "");
                writer.WriteAttributeString("meters", XmlConvert.ToString(item.Meters));
                writer.WriteEndElement();
            }

            foreach (StartPlace sp in data.StartPlaces) {
                writer.WriteStartElement("start-place");
                writer.WriteAttributeString("control", XmlConvert.ToString(sp.ControlId));
                writer.WriteAttributeString("x", XmlConvert.ToString(sp.Location.X));
                writer.WriteAttributeString("y", XmlConvert.ToString(sp.Location.Y));
                if (!string.IsNullOrWhiteSpace(sp.Number))
                    writer.WriteAttributeString("number", sp.Number);
                if (!string.IsNullOrWhiteSpace(sp.Name))
                    writer.WriteAttributeString("name", sp.Name);
                if (!string.IsNullOrWhiteSpace(sp.Classes))
                    writer.WriteAttributeString("classes", sp.Classes);
                if (sp.OtherStagesMeters.HasValue)
                    writer.WriteAttributeString("other-stages-m", XmlConvert.ToString(sp.OtherStagesMeters.Value));
                if (sp.Via.Count > 0)
                    writer.WriteAttributeString("via", WritePoints(sp.Via));
                writer.WriteEndElement();
            }

            if (!data.StartRules.IsDefault) {
                writer.WriteStartElement("start-rules");
                writer.WriteAttributeString("max-stage-percent", XmlConvert.ToString(data.StartRules.MaxStagePercent));
                foreach ((string number, double meters) in data.StartRules.MaxWeekMeters) {
                    writer.WriteStartElement("start");
                    writer.WriteAttributeString("number", number);
                    writer.WriteAttributeString("max-week-m", XmlConvert.ToString(meters));
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
            }

            if (!data.RadioRules.IsDefault) {
                RadioRules r = data.RadioRules;
                writer.WriteStartElement("radio-rules");
                writer.WriteAttributeString("prewarning-min", XmlConvert.ToString(r.PrewarningMinMinutes));
                writer.WriteAttributeString("prewarning-max", XmlConvert.ToString(r.PrewarningMaxMinutes));
                writer.WriteAttributeString("max-prewarnings", XmlConvert.ToString(r.MaxPrewarnings));
                writer.WriteAttributeString("radio-codes", r.RadioCodes ?? "");
                writer.WriteAttributeString("prewarning-codes", r.PrewarningCodes ?? "");
                writer.WriteAttributeString("liquid-every-km", XmlConvert.ToString(r.LiquidEveryKm));
                writer.WriteAttributeString("liquid-search-km", XmlConvert.ToString(r.LiquidSearchKm));
                foreach (RadioRuleGroup g in r.Groups) {
                    writer.WriteStartElement("group");
                    writer.WriteAttributeString("name", g.Name ?? "");
                    writer.WriteAttributeString("classes", g.Classes ?? "");
                    writer.WriteAttributeString("online1", g.Online1 ?? "");
                    writer.WriteAttributeString("online2", g.Online2 ?? "");
                    writer.WriteAttributeString("radio", g.Radio ?? "");
                    writer.WriteAttributeString("prewarning-max", XmlConvert.ToString(g.PrewarningMaxMinutes));
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
            }

            if (!data.KmTime.IsDefault) {
                writer.WriteStartElement("km-time");
                writer.WriteAttributeString("reference-class", data.KmTime.ReferenceClass ?? KmTimeSettings.DefaultReferenceClass);
                writer.WriteAttributeString("minutes-per-km", XmlConvert.ToString(data.KmTime.ReferenceKmTime));
                writer.WriteAttributeString("distance", data.KmTime.Distance == RaceDistance.Long ? "long" : "middle");
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        static void WriteLocations(XmlWriter writer, PointF[] points)
        {
            foreach (PointF p in points) {
                writer.WriteStartElement("location");
                writer.WriteAttributeString("x", XmlConvert.ToString(p.X));
                writer.WriteAttributeString("y", XmlConvert.ToString(p.Y));
                writer.WriteEndElement();
            }
        }

        /// <summary>
        /// Reads zone data. The reader must be positioned on the start of the
        /// &lt;zones-and-corridors&gt; element; it is left just after its end. Elements and
        /// kinds this version doesn't know are skipped, so files from newer versions still load.
        /// </summary>
        public static ZoneData Read(XmlReader reader)
        {
            ZoneData data = new ZoneData();
            if (reader.NodeType != XmlNodeType.Element || reader.Name != ElementName)
                throw new XmlException($"Expected <{ElementName}>");

            if (reader.IsEmptyElement) {
                reader.Read();
                return data;
            }

            reader.Read();
            while (reader.NodeType != XmlNodeType.EndElement && !reader.EOF) {
                if (reader.NodeType != XmlNodeType.Element) {
                    reader.Read();
                    continue;
                }
                switch (reader.Name) {
                    case "terminal": ReadTerminal(reader, data); break;
                    case "facility": ReadFacility(reader, data); break;
                    case "zone": ReadZone(reader, data); break;
                    case "corridor": ReadCorridor(reader, data); break;
                    case "class": ReadClass(reader, data); break;
                    case "km-time": ReadKmTime(reader, data); break;
                    case "manual-tape": ReadManualTape(reader, data); break;
                    case "radio-rules": ReadRadioRules(reader, data); break;
                    case "start-rules": ReadStartRules(reader, data); break;
                    case "start-place": ReadStartPlace(reader, data); break;
                    default: reader.Skip(); break;
                }
            }
            reader.Read();   // past </zones-and-corridors>
            return data;
        }

        static void ReadTerminal(XmlReader reader, ZoneData data)
        {
            CorridorTerminal t = new CorridorTerminal {
                Id = IntAttr(reader, "id"),
                IsFinish = reader.GetAttribute("kind") == "finish",
                Location = new PointF(FloatAttr(reader, "x"), FloatAttr(reader, "y")),
                ControlPointId = IntAttr(reader, "control", 0),
                Name = reader.GetAttribute("name") ?? "",
                StartNumber = reader.GetAttribute("start-number") ?? "",
                StartClasses = reader.GetAttribute("start-classes") ?? "",
            };
            string other = reader.GetAttribute("other-stages-m");
            if (other != null && double.TryParse(other, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double meters) && meters >= 0)
                t.OtherStagesMeters = meters;
            t.Via = ReadPoints(reader.GetAttribute("via"));
            reader.Skip();
            data.Terminals.Add(t);
        }

        static string WritePoints(IEnumerable<PointF> points)
            => string.Join(" ", points.Select(p => XmlConvert.ToString(p.X) + "," + XmlConvert.ToString(p.Y)));

        static List<PointF> ReadPoints(string text)
        {
            List<PointF> points = new List<PointF>();
            if (string.IsNullOrWhiteSpace(text))
                return points;
            foreach (string pair in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) {
                string[] xy = pair.Split(',');
                if (xy.Length == 2 &&
                    float.TryParse(xy[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x) &&
                    float.TryParse(xy[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y))
                    points.Add(new PointF(x, y));
            }
            return points;
        }

        static void ReadStartPlace(XmlReader reader, ZoneData data)
        {
            StartPlace sp = new StartPlace {
                ControlId = IntAttr(reader, "control", 0),
                Location = new PointF(FloatAttr(reader, "x"), FloatAttr(reader, "y")),
                Number = reader.GetAttribute("number") ?? "",
                Name = reader.GetAttribute("name") ?? "",
                Classes = reader.GetAttribute("classes") ?? "",
                Via = ReadPoints(reader.GetAttribute("via")),
            };
            string other = reader.GetAttribute("other-stages-m");
            if (other != null && double.TryParse(other, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double meters) && meters >= 0)
                sp.OtherStagesMeters = meters;
            reader.Skip();
            if (sp.ControlId != 0)
                data.StartPlaces.Add(sp);
        }

        static void ReadFacility(XmlReader reader, ZoneData data)
        {
            Facility f = new Facility {
                Id = IntAttr(reader, "id"),
                Kind = Facility.ParseFileText(reader.GetAttribute("kind")),
                Location = new PointF(FloatAttr(reader, "x"), FloatAttr(reader, "y")),
                Name = reader.GetAttribute("name") ?? ""
            };
            reader.Skip();
            data.Facilities.Add(f);
        }

        static void ReadZone(XmlReader reader, ZoneData data)
        {
            bool known = ZoneKindInfo.TryParseFileText(reader.GetAttribute("kind"), out ZoneKind kind);
            Zone z = new Zone {
                Id = IntAttr(reader, "id"),
                Kind = kind,
                Name = reader.GetAttribute("name") ?? "",
                TapeType = reader.GetAttribute("tape-type") ?? ""
            };
            string layout = reader.GetAttribute("parking-layout");
            if (layout != null && ZoneKindInfo.TryParseParkingLayout(layout, out ParkingLayout parkingLayout))
                z.ParkingLayout = parkingLayout;

            List<PointF> points = new List<PointF>();
            ReadChildren(reader, child => {
                switch (child.Name) {
                    case "location": points.Add(new PointF(FloatAttr(child, "x"), FloatAttr(child, "y"))); child.Skip(); break;
                    case "comment": z.Comment = child.ReadElementContentAsString(); break;
                    default: child.Skip(); break;
                }
            });
            z.Points = points.ToArray();

            if (known)
                data.Zones.Add(z);
        }

        static void ReadCorridor(XmlReader reader, ZoneData data)
        {
            bool known = DifficultyLevelInfo.TryParseFileText(reader.GetAttribute("level"), out DifficultyLevel level);
            Corridor c = new Corridor {
                Id = IntAttr(reader, "id"),
                Level = level,
                Name = reader.GetAttribute("name") ?? "",
                Hidden = reader.GetAttribute("hidden") == "true"
            };

            List<PointF> points = new List<PointF>();
            ReadChildren(reader, child => {
                switch (child.Name) {
                    case "location": points.Add(new PointF(FloatAttr(child, "x"), FloatAttr(child, "y"))); break;
                    case "start": c.StartIds.Add(IntAttr(child, "terminal")); break;
                    case "finish": c.FinishIds.Add(IntAttr(child, "terminal")); break;
                }
                child.Skip();
            });
            c.Points = points.ToArray();

            if (known)
                data.Corridors.Add(c);
        }

        static void ReadClass(XmlReader reader, ZoneData data)
        {
            bool known = DifficultyLevelInfo.TryParseFileText(reader.GetAttribute("level"), out DifficultyLevel level);
            ZoneClass c = new ZoneClass {
                Id = IntAttr(reader, "id"),
                Name = reader.GetAttribute("name") ?? "",
                Level = level,
                CourseId = IntAttr(reader, "course", 0)
            };
            string target = reader.GetAttribute("target-km");
            if (target != null && double.TryParse(target, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double km) && km > 0)
                c.TargetKm = km;
            reader.Skip();
            if (known)
                data.Classes.Add(c);
        }

        static double DoubleAttr(XmlReader reader, string name, double defaultValue)
        {
            string text = reader.GetAttribute(name);
            return text != null && double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v)
                ? v : defaultValue;
        }

        static void ReadStartRules(XmlReader reader, ZoneData data)
        {
            StartPlaceRules r = new StartPlaceRules { MaxStagePercent = DoubleAttr(reader, "max-stage-percent", 30) };
            if (!reader.IsEmptyElement) {
                reader.ReadStartElement();
                while (reader.NodeType != XmlNodeType.EndElement && !reader.EOF) {
                    if (reader.NodeType == XmlNodeType.Element && reader.Name == "start") {
                        r.MaxWeekMeters.Add((reader.GetAttribute("number") ?? "", DoubleAttr(reader, "max-week-m", 0)));
                        reader.Skip();
                    }
                    else if (reader.NodeType == XmlNodeType.Element) {
                        reader.Skip();
                    }
                    else {
                        reader.Read();
                    }
                }
                reader.ReadEndElement();
            }
            else {
                reader.Skip();
            }
            data.StartRules = r;
        }

        static void ReadRadioRules(XmlReader reader, ZoneData data)
        {
            RadioRules d = new RadioRules();   // empty groups: those in the file are read
            RadioRules r = new RadioRules {
                PrewarningMinMinutes = DoubleAttr(reader, "prewarning-min", d.PrewarningMinMinutes),
                PrewarningMaxMinutes = DoubleAttr(reader, "prewarning-max", d.PrewarningMaxMinutes),
                MaxPrewarnings = IntAttr(reader, "max-prewarnings", d.MaxPrewarnings),
                RadioCodes = reader.GetAttribute("radio-codes") ?? d.RadioCodes,
                PrewarningCodes = reader.GetAttribute("prewarning-codes") ?? d.PrewarningCodes,
                LiquidEveryKm = DoubleAttr(reader, "liquid-every-km", d.LiquidEveryKm),
                LiquidSearchKm = DoubleAttr(reader, "liquid-search-km", d.LiquidSearchKm),
            };
            if (!reader.IsEmptyElement) {
                reader.ReadStartElement();
                while (reader.NodeType != XmlNodeType.EndElement && !reader.EOF) {
                    if (reader.NodeType == XmlNodeType.Element && reader.Name == "group") {
                        r.Groups.Add(new RadioRuleGroup {
                            Name = reader.GetAttribute("name") ?? "",
                            Classes = reader.GetAttribute("classes") ?? "",
                            Online1 = reader.GetAttribute("online1") ?? "",
                            Online2 = reader.GetAttribute("online2") ?? "",
                            Radio = reader.GetAttribute("radio") ?? "",
                            PrewarningMaxMinutes = DoubleAttr(reader, "prewarning-max", 3),
                        });
                        reader.Skip();
                    }
                    else if (reader.NodeType == XmlNodeType.Element) {
                        reader.Skip();
                    }
                    else {
                        reader.Read();
                    }
                }
                reader.ReadEndElement();
            }
            else {
                reader.Skip();
            }
            data.RadioRules = r;
        }

        static void ReadManualTape(XmlReader reader, ZoneData data)
        {
            ManualTapeItem item = new ManualTapeItem {
                Description = reader.GetAttribute("description") ?? "",
                TapeType = reader.GetAttribute("tape") ?? "",
            };
            string meters = reader.GetAttribute("meters");
            if (meters != null && double.TryParse(meters, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double m) && m >= 0)
                item.Meters = m;
            reader.Skip();
            data.ManualTape.Add(item);
        }

        static void ReadKmTime(XmlReader reader, ZoneData data)
        {
            KmTimeSettings settings = new KmTimeSettings();
            string referenceClass = reader.GetAttribute("reference-class");
            if (!string.IsNullOrWhiteSpace(referenceClass))
                settings.ReferenceClass = referenceClass;
            string kmTime = reader.GetAttribute("minutes-per-km");
            if (kmTime != null && double.TryParse(kmTime, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value) && value > 0)
                settings.ReferenceKmTime = value;
            settings.Distance = reader.GetAttribute("distance") == "long" ? RaceDistance.Long : RaceDistance.Middle;
            reader.Skip();
            data.KmTime = settings;
        }

        // Calls handleChild for each child element. handleChild must consume the whole child element.
        static void ReadChildren(XmlReader reader, Action<XmlReader> handleChild)
        {
            if (reader.IsEmptyElement) {
                reader.Read();
                return;
            }
            reader.Read();
            while (reader.NodeType != XmlNodeType.EndElement && !reader.EOF) {
                if (reader.NodeType == XmlNodeType.Element)
                    handleChild(reader);
                else
                    reader.Read();
            }
            reader.Read();
        }

        static int IntAttr(XmlReader reader, string name, int? defaultValue = null)
        {
            string s = reader.GetAttribute(name);
            if (s == null) {
                if (defaultValue.HasValue)
                    return defaultValue.Value;
                throw new XmlException($"Missing attribute '{name}' on <{reader.Name}>");
            }
            return XmlConvert.ToInt32(s);
        }

        static float FloatAttr(XmlReader reader, string name)
        {
            string s = reader.GetAttribute(name) ?? throw new XmlException($"Missing attribute '{name}' on <{reader.Name}>");
            return XmlConvert.ToSingle(s);
        }
    }
}
