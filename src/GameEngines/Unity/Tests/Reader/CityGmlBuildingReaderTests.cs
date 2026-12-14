using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using NUnit.Framework;
using Shion.CityGML.Core;
using Shion.CityGML.Reader;

namespace Shion.CityGML.Reader.Tests
{
    public sealed class CityGmlBuildingReaderTests
    {
        private const string Ring = "<gml:LinearRing><gml:posList>1 2 3  4 2 3  4 5 3  1 2 3</gml:posList></gml:LinearRing>";
        private const string Polygon = "<gml:Polygon><gml:exterior>" + Ring + "</gml:exterior><gml:interior>" + Ring + "</gml:interior></gml:Polygon>";
        private const string Lod0 = "<bldg:lod0FootPrint><gml:MultiSurface><gml:surfaceMember>" + Polygon + "</gml:surfaceMember></gml:MultiSurface></bldg:lod0FootPrint>";
        private static readonly string Lod1 = "<bldg:lod1Solid><gml:Solid><gml:exterior><gml:CompositeSurface><gml:surfaceMember>" + Polygon.Replace("1 2 3", "10 2 3") + "</gml:surfaceMember></gml:CompositeSurface></gml:exterior></gml:Solid></bldg:lod1Solid>";

        [TestCase(CityGmlLod.Lod0)]
        [TestCase(CityGmlLod.Lod1)]
        public void ReadsSelectedLodAndPreservesFeatureData(CityGmlLod lod)
        {
            using (var stream = Input(Document(Lod0 + Lod1)))
            {
                var feature = new CityGmlBuildingReader().Read(stream, lod).Single();
                Assert.That(stream.CanRead, Is.True);
                Assert.That(feature.FeatureId, Is.EqualTo("building-1"));
                Assert.That(feature.SourceCrs, Is.EqualTo("urn:example:crs"));
                Assert.That(feature.Lod, Is.EqualTo(lod));
                Assert.That(feature.Attributes.MeasuredHeight, Is.EqualTo(4.5));
                Assert.That(feature.Attributes.MeasuredHeightUnit, Is.EqualTo("m"));
                Assert.That(feature.Attributes.Usage, Is.EqualTo("0411"));
                Assert.That(feature.Attributes.YearOfConstruction, Is.EqualTo(2013));
                var surface = feature.Geometry.Surfaces.Single();
                Assert.That(surface.InteriorRings.Count, Is.EqualTo(1));
                Assert.That(surface.ExteriorRing.Coordinates[0].Ordinate1, Is.EqualTo(lod == CityGmlLod.Lod0 ? 1 : 10));
                Assert.That(surface.ExteriorRing.Coordinates[0].Ordinate2, Is.EqualTo(2));
                Assert.That(surface.ExteriorRing.Coordinates[0].Ordinate3, Is.EqualTo(3));
            }
        }

        [Test]
        public void MissingRequestedLodDoesNotFallBack()
        {
            using (var stream = Input(Document(Lod0)))
            {
                var error = Assert.Throws<UnsupportedCityGmlLodException>(
                    () => new CityGmlBuildingReader().Read(stream, CityGmlLod.Lod1));
                Assert.That(error?.RequestedLod, Is.EqualTo(CityGmlLod.Lod1));
            }
        }

        [Test]
        public void RejectsDtdAndMalformedXml()
        {
            using (var dtd = Input("<!DOCTYPE x [<!ENTITY e SYSTEM 'file:///does-not-exist'>]><x>&e;</x>"))
            using (var malformed = Input("<broken>"))
            {
                Assert.Throws<XmlException>(() => new CityGmlBuildingReader().Read(dtd, CityGmlLod.Lod0));
                Assert.Throws<XmlException>(() => new CityGmlBuildingReader().Read(malformed, CityGmlLod.Lod0));
            }
        }

        [Test]
        public void RejectsUnspecifiedDimensionEvenWhenTwoDimensionalValuesFormTriples()
        {
            var xml = Document(Lod0)
                .Replace(" srsDimension='3'", "")
                .Replace("1 2 3  4 2 3  4 5 3  1 2 3", "0 0 0 1 1 1 1 0 0 0 0 0");
            using (var stream = Input(xml))
            {
                var error = Assert.Throws<FormatException>(
                    () => new CityGmlBuildingReader().Read(stream, CityGmlLod.Lod0));
                Assert.That(error?.Message, Does.Contain("dimension"));
            }
        }

        [TestCase("posList")]
        [TestCase("MultiSurface")]
        public void AcceptsExplicitGeometryDimensionWithoutEnvelopeDimension(string element)
        {
            var xml = Document(Lod0)
                .Replace(" srsDimension='3'", "")
                .Replace("<gml:" + element + ">", "<gml:" + element + " srsDimension='3'>");
            using (var stream = Input(xml))
            {
                Assert.That(new CityGmlBuildingReader().Read(stream, CityGmlLod.Lod0).Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void RequiresDimensionForEachRing()
        {
            var xml = Document(Lod0).Replace(" srsDimension='3'", "");
            var index = xml.IndexOf("<gml:posList>", StringComparison.Ordinal);
            xml = xml.Insert(index + "<gml:posList".Length, " srsDimension='3'");
            using (var stream = Input(xml))
            {
                Assert.Throws<FormatException>(() => new CityGmlBuildingReader().Read(stream, CityGmlLod.Lod0));
            }
        }

        [TestCase("<bldg:BuildingPart gml:id='part-1'/>")]
        [TestCase("href")]
        public void RejectsBuildingPartsEvenWhenParentHasGeometry(string part)
        {
            var property = part == "href"
                ? "<bldg:consistsOfBuildingPart xmlns:xlink='http://www.w3.org/1999/xlink' xlink:href='#part-1'/>"
                : "<bldg:consistsOfBuildingPart>" + part + "</bldg:consistsOfBuildingPart>";
            var xml = Document(Lod0).Replace("</bldg:Building>", property + "</bldg:Building>");
            using (var stream = Input(xml))
            {
                var error = Assert.Throws<FormatException>(
                    () => new CityGmlBuildingReader().Read(stream, CityGmlLod.Lod0));
                Assert.That(error?.Message, Does.Contain("building-1"));
            }
        }

        [TestCase("missing-id")]
        [TestCase("unsupported-geometry")]
        [TestCase("xlink")]
        [TestCase("mixed-crs")]
        [TestCase("dimension")]
        [TestCase("unclosed-ring")]
        [TestCase("wrong-version")]
        [TestCase("other-feature")]
        [TestCase("duplicate-id")]
        [TestCase("unsupported-root-member")]
        [TestCase("count")]
        [TestCase("nested-attribute")]
        public void RejectsInvalidOrUnsupportedInput(string variant)
        {
            var xml = Document(Lod0);
            switch (variant)
            {
                case "missing-id": xml = xml.Replace(" gml:id='building-1'", ""); break;
                case "unsupported-geometry": xml = xml.Replace("gml:Polygon", "gml:Triangle"); break;
                case "xlink": xml = xml.Replace("<gml:surfaceMember>", "<gml:surfaceMember xmlns:xlink='http://www.w3.org/1999/xlink' xlink:href='#other'>"); break;
                case "mixed-crs": xml = xml.Replace("<gml:Polygon>", "<gml:Polygon srsName='different'>"); break;
                case "dimension": xml = xml.Replace("<gml:posList>", "<gml:posList srsDimension='2'>"); break;
                case "unclosed-ring": xml = xml.Replace("4 5 3  1 2 3", "4 5 3  9 2 3"); break;
                case "wrong-version": xml = xml.Replace("http://www.opengis.net/citygml/2.0", "http://www.opengis.net/citygml/3.0"); break;
                case "other-feature": xml = xml.Replace("bldg:Building", "bldg:BuildingPart"); break;
                case "unsupported-root-member": xml = xml.Replace("</core:CityModel>", "<core:appearanceMember/></core:CityModel>"); break;
                case "count": xml = xml.Replace("<gml:posList>", "<gml:posList count='7'>"); break;
                case "nested-attribute": xml = xml.Replace("<bldg:usage>0411</bldg:usage>", "<bldg:usage><value>0411</value></bldg:usage>"); break;
                case "duplicate-id":
                    var start = xml.IndexOf("<core:cityObjectMember>", StringComparison.Ordinal);
                    var end = xml.IndexOf("</core:cityObjectMember>", StringComparison.Ordinal) + "</core:cityObjectMember>".Length;
                    xml = xml.Insert(end, xml.Substring(start, end - start));
                    break;
            }
            using (var stream = Input(xml))
            {
                if (variant == "unclosed-ring")
                {
                    Assert.Throws<ArgumentException>(() => new CityGmlBuildingReader().Read(stream, CityGmlLod.Lod0));
                }
                else
                {
                    Assert.Throws<FormatException>(() => new CityGmlBuildingReader().Read(stream, CityGmlLod.Lod0));
                }
            }
        }

        [TestCase(CityGmlLod.Lod0)]
        [TestCase(CityGmlLod.Lod1)]
        public void ReadsRealFixtureWhenConfigured(CityGmlLod lod)
        {
            var path = Environment.GetEnvironmentVariable("SHION_CITYGML_FIXTURE");
            if (string.IsNullOrEmpty(path))
            {
                Assert.Ignore("Set SHION_CITYGML_FIXTURE to run the local fixture test.");
                return;
            }

            using (var stream = File.OpenRead(path))
            {
                var buildings = new CityGmlBuildingReader().Read(stream, lod);
                Assert.That(buildings.Count, Is.EqualTo(91));
                var first = buildings[0];
                Assert.That(first.FeatureId, Is.EqualTo("bldg_af2c446b-526c-4b94-84c3-04312f0de547"));
                Assert.That(first.SourceCrs, Is.EqualTo("http://www.opengis.net/def/crs/EPSG/0/6697"));
                Assert.That(first.Attributes.MeasuredHeight, Is.EqualTo(4));
                Assert.That(first.Attributes.MeasuredHeightUnit, Is.EqualTo("m"));
                Assert.That(first.Attributes.Usage, Is.EqualTo("411"));
                Assert.That(first.Attributes.YearOfConstruction, Is.EqualTo(2013));
                Assert.That(first.Geometry.Surfaces.Count, Is.EqualTo(lod == CityGmlLod.Lod0 ? 1 : 6));
                Assert.That(buildings.Sum(b => b.Geometry.Surfaces.Count), Is.EqualTo(lod == CityGmlLod.Lod0 ? 91 : 660));
                var coordinate = first.Geometry.Surfaces[0].ExteriorRing.Coordinates[0];
                Assert.That(coordinate.Ordinate1, Is.EqualTo(33.58242311358563));
                Assert.That(coordinate.Ordinate2, Is.EqualTo(135.94967719853108));
                Assert.That(coordinate.Ordinate3, Is.EqualTo(lod == CityGmlLod.Lod0 ? 0 : 53.4));
                Assert.That(buildings.All(b => b.Lod == lod && b.Geometry.Surfaces.Count > 0), Is.True);
            }
        }

        private static MemoryStream Input(string xml)
        {
            return new MemoryStream(Encoding.UTF8.GetBytes(xml));
        }

        private static string Document(string geometry)
        {
            return "<core:CityModel xmlns:core='http://www.opengis.net/citygml/2.0' xmlns:bldg='http://www.opengis.net/citygml/building/2.0' xmlns:gml='http://www.opengis.net/gml'>"
                + "<gml:boundedBy><gml:Envelope srsName='urn:example:crs' srsDimension='3'/></gml:boundedBy>"
                + "<core:cityObjectMember><bldg:Building gml:id='building-1'>"
                + "<bldg:usage>0411</bldg:usage><bldg:yearOfConstruction>2013</bldg:yearOfConstruction>"
                + "<bldg:measuredHeight uom='m'>4.5</bldg:measuredHeight>" + geometry
                + "</bldg:Building></core:cityObjectMember></core:CityModel>";
        }
    }
}
