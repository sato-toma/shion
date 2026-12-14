#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Shion.CityGML.Core;

namespace Shion.CityGML.Reader
{
    public sealed class CityGmlBuildingReader
    {
        private static readonly XNamespace Core = "http://www.opengis.net/citygml/2.0";
        private static readonly XNamespace Building = "http://www.opengis.net/citygml/building/2.0";
        private static readonly XNamespace Gml = "http://www.opengis.net/gml";

        public IReadOnlyList<CityGmlBuildingFeature> Read(Stream input, CityGmlLod lod)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (!Enum.IsDefined(typeof(CityGmlLod), lod))
            {
                throw new ArgumentOutOfRangeException(nameof(lod));
            }

            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                CloseInput = false
            };
            XDocument document;
            using (var reader = XmlReader.Create(input, settings))
            {
                document = XDocument.Load(reader);
            }

            var root = document.Root;
            if (root == null || root.Name != Core + "CityModel")
            {
                throw new FormatException("Expected a CityGML 2.0 CityModel.");
            }

            if (root.Elements().Any(e => e.Name != Gml + "boundedBy" && e.Name != Core + "cityObjectMember"))
            {
                throw new FormatException("Unsupported CityModel member.");
            }
            var boundedBy = OnlyElement(root, Gml + "boundedBy");
            var envelope = OnlyChild(boundedBy, Gml + "Envelope");
            var crs = RequiredAttribute(envelope, "srsName");
            CheckSpatialMetadata(root, crs);
            CheckSpatialMetadata(boundedBy, crs);
            CheckSpatialMetadata(envelope, crs);
            var envelopeHasDimension = (string?)envelope.Attribute("srsDimension") == "3";

            var features = new List<CityGmlBuildingFeature>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in root.Elements(Core + "cityObjectMember"))
            {
                var building = OnlyChild(member, Building + "Building");
                CheckSpatialMetadata(member, crs);
                CheckSpatialMetadata(building, crs);
                RejectXLink(member);
                var id = RequiredAttribute(building, Gml + "id");
                if (!ids.Add(id))
                {
                    throw new FormatException("Duplicate building ID: " + id + ".");
                }
                if (building.Elements(Building + "consistsOfBuildingPart").Any())
                {
                    throw new FormatException("Building parts are not supported: " + id + ".");
                }

                var height = OnlyElement(building, Building + "measuredHeight");
                var attributes = new CityGmlBuildingAttributes(
                    ParseDouble(SimpleValue(height)),
                    RequiredAttribute(height, "uom"),
                    SimpleValue(OnlyElement(building, Building + "usage")),
                    XmlConvert.ToInt32(SimpleValue(OnlyElement(building, Building + "yearOfConstruction"))));
                var lodName = lod == CityGmlLod.Lod0 ? "lod0FootPrint" : "lod1Solid";
                var geometryElements = building.Elements(Building + lodName).ToArray();
                if (geometryElements.Length == 0)
                {
                    throw new UnsupportedCityGmlLodException(lod);
                }
                if (geometryElements.Length != 1)
                {
                    throw new FormatException("Expected one " + lodName + " for building " + id + ".");
                }

                var geometryElement = geometryElements[0];
                foreach (var element in geometryElement.DescendantsAndSelf())
                {
                    CheckSpatialMetadata(element, crs);
                    RejectXLink(element);
                }

                var container = lod == CityGmlLod.Lod0
                    ? OnlyChild(geometryElement, Gml + "MultiSurface")
                    : OnlyChild(OnlyChild(OnlyChild(geometryElement, Gml + "Solid"), Gml + "exterior"), Gml + "CompositeSurface");
                var surfaces = new List<CityGmlSurface>();
                foreach (var surfaceMember in container.Elements())
                {
                    if (surfaceMember.Name != Gml + "surfaceMember")
                    {
                        throw new FormatException("Unsupported geometry element: " + surfaceMember.Name + ".");
                    }

                    var polygon = OnlyChild(surfaceMember, Gml + "Polygon");
                    var exterior = OnlyElement(polygon, Gml + "exterior");
                    if (polygon.Elements().Any(e => e.Name != Gml + "exterior" && e.Name != Gml + "interior"))
                    {
                        throw new FormatException("Unsupported polygon structure.");
                    }

                    surfaces.Add(new CityGmlSurface(
                        ReadRing(exterior, envelopeHasDimension),
                        polygon.Elements(Gml + "interior").Select(ring => ReadRing(ring, envelopeHasDimension))));
                }

                var geometry = new CityGmlGeometry(surfaces);
                features.Add(CityGmlBuildingFeature.SelectLod(
                    id, attributes, crs, lod, new Dictionary<CityGmlLod, CityGmlGeometry> { { lod, geometry } }));
            }

            return features.AsReadOnly();
        }

        private static CityGmlLinearRing ReadRing(XElement boundary, bool envelopeHasDimension)
        {
            var positions = OnlyChild(OnlyChild(boundary, Gml + "LinearRing"), Gml + "posList");
            if (!envelopeHasDimension && !positions.AncestorsAndSelf().Any(e => (string?)e.Attribute("srsDimension") == "3"))
            {
                throw new FormatException("The coordinate dimension must be explicitly specified as three.");
            }
            if (positions.HasElements)
            {
                throw new FormatException("posList must contain only coordinate values.");
            }

            var values = positions.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (values.Length % 3 != 0)
            {
                throw new FormatException("A posList must contain triples of coordinates.");
            }
            var count = (string?)positions.Attribute("count");
            if (count != null && XmlConvert.ToInt32(count) != values.Length / 3)
            {
                throw new FormatException("The posList count does not match its coordinates.");
            }

            var coordinates = new List<CityGmlCoordinate>();
            for (var i = 0; i < values.Length; i += 3)
            {
                coordinates.Add(new CityGmlCoordinate(
                    ParseDouble(values[i]), ParseDouble(values[i + 1]), ParseDouble(values[i + 2])));
            }
            return new CityGmlLinearRing(coordinates);
        }

        private static double ParseDouble(string value)
        {
            return double.Parse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string SimpleValue(XElement element)
        {
            if (element.HasElements)
            {
                throw new FormatException("Expected a simple value in " + element.Name + ".");
            }
            return element.Value.Trim();
        }

        private static void RejectXLink(XElement element)
        {
            if (element.Attributes().Any(a => a.Name.NamespaceName == "http://www.w3.org/1999/xlink"))
            {
                throw new FormatException("XLink references are not supported.");
            }
        }

        private static XElement OnlyElement(XElement parent, XName name)
        {
            var elements = parent.Elements(name).ToArray();
            if (elements.Length != 1)
            {
                throw new FormatException("Expected exactly one " + name + " in " + parent.Name + ".");
            }
            return elements[0];
        }

        private static XElement OnlyChild(XElement parent, XName name)
        {
            var children = parent.Elements().ToArray();
            if (children.Length != 1 || children[0].Name != name)
            {
                throw new FormatException("Expected a single " + name + " in " + parent.Name + ".");
            }
            return children[0];
        }

        private static string RequiredAttribute(XElement element, XName name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new FormatException("Missing " + name + " on " + element.Name + ".");
            }
            return value!;
        }

        private static void CheckSpatialMetadata(XElement element, string crs)
        {
            var srsName = (string?)element.Attribute("srsName");
            if (srsName != null && srsName != crs)
            {
                throw new FormatException("Mixed coordinate reference systems are not supported.");
            }
            var dimension = (string?)element.Attribute("srsDimension");
            if (dimension != null && dimension != "3")
            {
                throw new FormatException("Only three-dimensional coordinates are supported.");
            }
        }
    }
}
