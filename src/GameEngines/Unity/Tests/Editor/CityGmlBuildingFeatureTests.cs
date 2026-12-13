using System;
using System.Collections.Generic;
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
