#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Shion.CityGML.Core
{
    public enum CityGmlFeatureType
    {
        Building
    }

    public enum CityGmlLod
    {
        Lod0,
        Lod1
    }

    public readonly struct CityGmlCoordinate : IEquatable<CityGmlCoordinate>
    {
        public CityGmlCoordinate(double ordinate1, double ordinate2, double ordinate3)
        {
            if (!IsFinite(ordinate1))
            {
                throw new ArgumentOutOfRangeException(nameof(ordinate1), "Coordinate ordinates must be finite.");
            }

            if (!IsFinite(ordinate2))
            {
                throw new ArgumentOutOfRangeException(nameof(ordinate2), "Coordinate ordinates must be finite.");
            }

            if (!IsFinite(ordinate3))
            {
                throw new ArgumentOutOfRangeException(nameof(ordinate3), "Coordinate ordinates must be finite.");
            }

            Ordinate1 = ordinate1;
            Ordinate2 = ordinate2;
            Ordinate3 = ordinate3;
        }

        public double Ordinate1 { get; }

        public double Ordinate2 { get; }

        public double Ordinate3 { get; }

        public bool Equals(CityGmlCoordinate other)
        {
            return Ordinate1.Equals(other.Ordinate1)
                && Ordinate2.Equals(other.Ordinate2)
                && Ordinate3.Equals(other.Ordinate3);
        }

        public override bool Equals(object? obj)
        {
            return obj is CityGmlCoordinate other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hashCode = Ordinate1.GetHashCode();
                hashCode = (hashCode * 397) ^ Ordinate2.GetHashCode();
                hashCode = (hashCode * 397) ^ Ordinate3.GetHashCode();
                return hashCode;
            }
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }

    public sealed class CityGmlLinearRing
    {
        private readonly ReadOnlyCollection<CityGmlCoordinate> coordinates;

        public CityGmlLinearRing(IEnumerable<CityGmlCoordinate> coordinates)
        {
            if (coordinates == null)
            {
                throw new ArgumentNullException(nameof(coordinates));
            }

            var copy = coordinates.ToArray();
            if (copy.Length < 4)
            {
                throw new ArgumentException("A linear ring must contain at least four coordinates.", nameof(coordinates));
            }

            if (!copy[0].Equals(copy[copy.Length - 1]))
            {
                throw new ArgumentException("A linear ring must end at its first coordinate.", nameof(coordinates));
            }

            this.coordinates = Array.AsReadOnly(copy);
        }

        public IReadOnlyList<CityGmlCoordinate> Coordinates
        {
            get { return coordinates; }
        }
    }

    public sealed class CityGmlSurface
    {
        private readonly ReadOnlyCollection<CityGmlLinearRing> interiorRings;

        public CityGmlSurface(
            CityGmlLinearRing exteriorRing,
            IEnumerable<CityGmlLinearRing> interiorRings)
        {
            ExteriorRing = exteriorRing ?? throw new ArgumentNullException(nameof(exteriorRing));

            if (interiorRings == null)
            {
                throw new ArgumentNullException(nameof(interiorRings));
            }

            var copy = interiorRings.ToArray();
            if (copy.Any(ring => ring == null))
            {
                throw new ArgumentException("Interior rings cannot contain null values.", nameof(interiorRings));
            }

            this.interiorRings = Array.AsReadOnly(copy);
        }

        public CityGmlLinearRing ExteriorRing { get; }

        public IReadOnlyList<CityGmlLinearRing> InteriorRings
        {
            get { return interiorRings; }
        }
    }

    public sealed class CityGmlGeometry
    {
        private readonly ReadOnlyCollection<CityGmlSurface> surfaces;

        public CityGmlGeometry(IEnumerable<CityGmlSurface> surfaces)
        {
            if (surfaces == null)
            {
                throw new ArgumentNullException(nameof(surfaces));
            }

            var copy = surfaces.ToArray();
            if (copy.Length == 0)
            {
                throw new ArgumentException("Geometry must contain at least one surface.", nameof(surfaces));
            }

            if (copy.Any(surface => surface == null))
            {
                throw new ArgumentException("Geometry cannot contain null surfaces.", nameof(surfaces));
            }

            this.surfaces = Array.AsReadOnly(copy);
        }

        public IReadOnlyList<CityGmlSurface> Surfaces
        {
            get { return surfaces; }
        }
    }

    public sealed class CityGmlBuildingAttributes
    {
        public CityGmlBuildingAttributes(
            double measuredHeight,
            string measuredHeightUnit,
            string usage,
            int yearOfConstruction)
        {
            if (double.IsNaN(measuredHeight) || double.IsInfinity(measuredHeight) || measuredHeight < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(measuredHeight), "Measured height must be finite and non-negative.");
            }

            if (string.IsNullOrWhiteSpace(measuredHeightUnit))
            {
                throw new ArgumentException("A measured-height unit is required.", nameof(measuredHeightUnit));
            }

            if (string.IsNullOrWhiteSpace(usage))
            {
                throw new ArgumentException("A building usage value is required.", nameof(usage));
            }

            MeasuredHeight = measuredHeight;
            MeasuredHeightUnit = measuredHeightUnit;
            Usage = usage;
            YearOfConstruction = yearOfConstruction;
        }

        public double MeasuredHeight { get; }

        public string MeasuredHeightUnit { get; }

        public string Usage { get; }

        public int YearOfConstruction { get; }
    }

    public sealed class CityGmlBuildingFeature
    {
        private CityGmlBuildingFeature(
            string featureId,
            CityGmlBuildingAttributes attributes,
            string sourceCrs,
            CityGmlLod lod,
            CityGmlGeometry geometry)
        {
            if (string.IsNullOrWhiteSpace(featureId))
            {
                throw new ArgumentException("A source feature ID is required.", nameof(featureId));
            }

            if (attributes == null)
            {
                throw new ArgumentNullException(nameof(attributes));
            }

            if (string.IsNullOrWhiteSpace(sourceCrs))
            {
                throw new ArgumentException("A source CRS identifier is required.", nameof(sourceCrs));
            }

            if (!Enum.IsDefined(typeof(CityGmlLod), lod))
            {
                throw new ArgumentOutOfRangeException(nameof(lod), "The requested LOD is not supported.");
            }

            FeatureId = featureId;
            Attributes = attributes;
            SourceCrs = sourceCrs;
            Lod = lod;
            Geometry = geometry ?? throw new ArgumentNullException(nameof(geometry));
        }

        public CityGmlFeatureType FeatureType
        {
            get { return CityGmlFeatureType.Building; }
        }

        public string FeatureId { get; }

        public CityGmlBuildingAttributes Attributes { get; }

        public string SourceCrs { get; }

        public CityGmlLod Lod { get; }

        public CityGmlGeometry Geometry { get; }

        public static CityGmlBuildingFeature SelectLod(
            string featureId,
            CityGmlBuildingAttributes attributes,
            string sourceCrs,
            CityGmlLod requestedLod,
            IReadOnlyDictionary<CityGmlLod, CityGmlGeometry> availableGeometry)
        {
            if (availableGeometry == null)
            {
                throw new ArgumentNullException(nameof(availableGeometry));
            }

            if (!Enum.IsDefined(typeof(CityGmlLod), requestedLod))
            {
                throw new ArgumentOutOfRangeException(nameof(requestedLod), "The requested LOD is not supported.");
            }

            CityGmlGeometry? geometry;
            if (!availableGeometry.TryGetValue(requestedLod, out geometry) || geometry == null)
            {
                throw new UnsupportedCityGmlLodException(requestedLod);
            }

            return new CityGmlBuildingFeature(featureId, attributes, sourceCrs, requestedLod, geometry);
        }
    }

    public sealed class UnsupportedCityGmlLodException : InvalidOperationException
    {
        public UnsupportedCityGmlLodException(CityGmlLod requestedLod)
            : base("The requested CityGML LOD is not available: " + requestedLod + ".")
        {
            RequestedLod = requestedLod;
        }

        public CityGmlLod RequestedLod { get; }
    }
}
