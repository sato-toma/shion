using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Shion.CityGML.Core;

namespace Shion.CityGML.Tests
{
    public sealed class CityGmlBuildingFeatureTests
    {
        [Test]
        public void SelectLodPreservesSourceDataAndUsesRequestedGeometry()
        {
            var lod0 = CreateGeometry(0);
            var lod1 = CreateGeometry(10);
            var feature = CityGmlBuildingFeature.SelectLod(
                "bldg-example",
                CreateAttributes(),
                "EPSG:6697",
                CityGmlLod.Lod1,
                new Dictionary<CityGmlLod, CityGmlGeometry>
                {
                    { CityGmlLod.Lod0, lod0 },
                    { CityGmlLod.Lod1, lod1 }
                });

            Assert.That(feature.FeatureType, Is.EqualTo(CityGmlFeatureType.Building));
            Assert.That(feature.FeatureId, Is.EqualTo("bldg-example"));
            Assert.That(feature.SourceCrs, Is.EqualTo("EPSG:6697"));
            Assert.That(feature.Lod, Is.EqualTo(CityGmlLod.Lod1));
            Assert.That(feature.Geometry, Is.SameAs(lod1));
            Assert.That(feature.Attributes.MeasuredHeight, Is.EqualTo(4));
            Assert.That(feature.Attributes.MeasuredHeightUnit, Is.EqualTo("m"));
            Assert.That(feature.Attributes.Usage, Is.EqualTo("411"));
            Assert.That(feature.Attributes.YearOfConstruction, Is.EqualTo(2013));
        }

        [Test]
        public void SelectLodThrowsWhenRequestedGeometryIsUnavailable()
        {
            var exception = Assert.Throws<UnsupportedCityGmlLodException>(
                () => CityGmlBuildingFeature.SelectLod(
                    "bldg-example",
                    CreateAttributes(),
                    "EPSG:6697",
                    CityGmlLod.Lod1,
                    new Dictionary<CityGmlLod, CityGmlGeometry>
                    {
                        { CityGmlLod.Lod0, CreateGeometry(0) }
                    }));

            Assert.That(exception?.RequestedLod, Is.EqualTo(CityGmlLod.Lod1));
        }

        [Test]
        public void SelectLodRejectsMissingFeatureId()
        {
            Assert.Throws<ArgumentException>(
                () => CityGmlBuildingFeature.SelectLod(
                    " ",
                    CreateAttributes(),
                    "EPSG:6697",
                    CityGmlLod.Lod0,
                    new Dictionary<CityGmlLod, CityGmlGeometry>
                    {
                        { CityGmlLod.Lod0, CreateGeometry(0) }
                    }));
        }

        [Test]
        public void SelectLodRejectsMissingSourceCrs()
        {
            Assert.Throws<ArgumentException>(
                () => CityGmlBuildingFeature.SelectLod(
                    "bldg-example",
                    CreateAttributes(),
                    " ",
                    CityGmlLod.Lod0,
                    new Dictionary<CityGmlLod, CityGmlGeometry>
                    {
                        { CityGmlLod.Lod0, CreateGeometry(0) }
                    }));
        }

        [Test]
        public void SelectLodRejectsUnknownLodValue()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CityGmlBuildingFeature.SelectLod(
                    "bldg-example",
                    CreateAttributes(),
                    "EPSG:6697",
                    (CityGmlLod)2,
                    new Dictionary<CityGmlLod, CityGmlGeometry>()));
        }

        [Test]
        public void LinearRingCopiesCoordinatesAndRequiresClosedRing()
        {
            var coordinates = CreateCoordinates(0);
            var ring = new CityGmlLinearRing(coordinates);
            coordinates[0] = new CityGmlCoordinate(99, 99, 99);

            Assert.That(ring.Coordinates[0].Ordinate1, Is.EqualTo(0));
            Assert.Throws<ArgumentException>(
                () => new CityGmlLinearRing(new[]
                {
                    new CityGmlCoordinate(0, 0, 0),
                    new CityGmlCoordinate(1, 0, 0),
                    new CityGmlCoordinate(1, 1, 0),
                    new CityGmlCoordinate(0, 1, 0)
                }));
        }

        [Test]
        public void CoordinateRejectsNonFiniteOrdinates()
        {
            var exception = Assert.Throws<ArgumentOutOfRangeException>(
                () => new CityGmlCoordinate(0, double.NaN, 0));

            Assert.That(exception?.ParamName, Is.EqualTo("ordinate2"));
        }

        [Test]
        public void SourceBoundsUsesInclusiveIntersection()
        {
            var bounds = new CityGmlSourceBounds(0, 10, 20, 30);

            Assert.That(bounds.Intersects(new CityGmlSourceBounds(10, 12, 30, 31)), Is.True);
            Assert.That(bounds.Intersects(new CityGmlSourceBounds(11, 12, 20, 21)), Is.False);
            Assert.That(bounds.Intersects(new CityGmlSourceBounds(-1, 1, 19, 21)), Is.True);
        }

        [TestCase(double.NaN, 1, 0, 1, "minOrdinate1")]
        [TestCase(0, double.PositiveInfinity, 0, 1, "maxOrdinate1")]
        [TestCase(2, 1, 0, 1, "maxOrdinate1")]
        [TestCase(0, 1, 3, 2, "maxOrdinate2")]
        public void SourceBoundsRejectsInvalidValues(
            double minOrdinate1,
            double maxOrdinate1,
            double minOrdinate2,
            double maxOrdinate2,
            string parameterName)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(
                () => new CityGmlSourceBounds(minOrdinate1, maxOrdinate1, minOrdinate2, maxOrdinate2));

            Assert.That(error?.ParamName, Is.EqualTo(parameterName));
        }

        [Test]
        public void SelectionKeepsWholeBuildingsThatIntersectRequestedRange()
        {
            var inside = CityGmlBuildingFeature.SelectLod(
                "inside", CreateAttributes(), "EPSG:6697", CityGmlLod.Lod1,
                new Dictionary<CityGmlLod, CityGmlGeometry> { { CityGmlLod.Lod1, CreateGeometry(5) } });
            var crossing = CityGmlBuildingFeature.SelectLod(
                "crossing", CreateAttributes(), "EPSG:6697", CityGmlLod.Lod1,
                new Dictionary<CityGmlLod, CityGmlGeometry> { { CityGmlLod.Lod1, CreateGeometry(-0.5) } });
            var outside = CityGmlBuildingFeature.SelectLod(
                "outside", CreateAttributes(), "EPSG:6697", CityGmlLod.Lod1,
                new Dictionary<CityGmlLod, CityGmlGeometry> { { CityGmlLod.Lod1, CreateGeometry(20) } });

            var selected = CityGmlBuildingSelection.Select(
                new[] { inside, crossing, outside },
                CityGmlLod.Lod1,
                new CityGmlSourceBounds(0, 10, 0, 10));

            Assert.That(selected.Select(feature => feature.FeatureId), Is.EqualTo(new[] { "inside", "crossing" }));
            Assert.That(selected[0].Attributes, Is.SameAs(inside.Attributes));
            Assert.That(selected[1].Geometry.Surfaces[0].ExteriorRing.Coordinates.Count, Is.EqualTo(5));
        }

        [Test]
        public void SelectionRejectsMixedCrsAndSkipsOtherLod()
        {
            var lod1 = CityGmlBuildingFeature.SelectLod(
                "lod1", CreateAttributes(), "EPSG:6697", CityGmlLod.Lod1,
                new Dictionary<CityGmlLod, CityGmlGeometry> { { CityGmlLod.Lod1, CreateGeometry(0) } });
            var lod0 = CityGmlBuildingFeature.SelectLod(
                "lod0", CreateAttributes(), "EPSG:6697", CityGmlLod.Lod0,
                new Dictionary<CityGmlLod, CityGmlGeometry> { { CityGmlLod.Lod0, CreateGeometry(0) } });
            var otherCrs = CityGmlBuildingFeature.SelectLod(
                "other-crs", CreateAttributes(), "EPSG:6677", CityGmlLod.Lod1,
                new Dictionary<CityGmlLod, CityGmlGeometry> { { CityGmlLod.Lod1, CreateGeometry(0) } });
            var range = new CityGmlSourceBounds(0, 1, 0, 1);

            var selected = CityGmlBuildingSelection.Select(new[] { lod0, lod1 }, CityGmlLod.Lod1, range);
            Assert.That(selected.Select(feature => feature.FeatureId), Is.EqualTo(new[] { "lod1" }));
            Assert.Throws<ArgumentException>(
                () => CityGmlBuildingSelection.Select(new[] { lod1, otherCrs }, CityGmlLod.Lod1, range));
        }

        [Test]
        public void SelectionReturnsEmptyWhenRangeHasNoBuildings()
        {
            var building = CityGmlBuildingFeature.SelectLod(
                "building", CreateAttributes(), "EPSG:6697", CityGmlLod.Lod1,
                new Dictionary<CityGmlLod, CityGmlGeometry> { { CityGmlLod.Lod1, CreateGeometry(0) } });

            var selected = CityGmlBuildingSelection.Select(
                new[] { building },
                CityGmlLod.Lod1,
                new CityGmlSourceBounds(100, 200, 100, 200));

            Assert.That(selected, Is.Empty);
        }

        [Test]
        public void GeometryBoundsIncludeInteriorRings()
        {
            var exterior = new CityGmlLinearRing(CreateCoordinates(0));
            var interior = new CityGmlLinearRing(CreateCoordinates(30));
            var geometry = new CityGmlGeometry(new[]
            {
                new CityGmlSurface(exterior, new[] { interior })
            });

            var bounds = CityGmlBuildingSelection.GetBounds(geometry);

            Assert.That(bounds.MaxOrdinate1, Is.EqualTo(31));
            Assert.That(bounds.MaxOrdinate2, Is.EqualTo(1));
        }

        private static CityGmlBuildingAttributes CreateAttributes()
        {
            return new CityGmlBuildingAttributes(4, "m", "411", 2013);
        }

        private static CityGmlGeometry CreateGeometry(double offset)
        {
            var ring = new CityGmlLinearRing(CreateCoordinates(offset));
            return new CityGmlGeometry(new[]
            {
                new CityGmlSurface(ring, Array.Empty<CityGmlLinearRing>())
            });
        }

        private static CityGmlCoordinate[] CreateCoordinates(double offset)
        {
            return new[]
            {
                new CityGmlCoordinate(offset, 0, 0),
                new CityGmlCoordinate(offset + 1, 0, 0),
                new CityGmlCoordinate(offset + 1, 1, 0),
                new CityGmlCoordinate(offset, 1, 0),
                new CityGmlCoordinate(offset, 0, 0)
            };
        }
    }
}
