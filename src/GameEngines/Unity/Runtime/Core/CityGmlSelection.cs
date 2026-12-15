#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace Shion.CityGML.Core
{
    public readonly struct CityGmlSourceBounds : IEquatable<CityGmlSourceBounds>
    {
        public CityGmlSourceBounds(
            double minOrdinate1,
            double maxOrdinate1,
            double minOrdinate2,
            double maxOrdinate2)
        {
            RequireFinite(minOrdinate1, nameof(minOrdinate1));
            RequireFinite(maxOrdinate1, nameof(maxOrdinate1));
            RequireFinite(minOrdinate2, nameof(minOrdinate2));
            RequireFinite(maxOrdinate2, nameof(maxOrdinate2));
            if (minOrdinate1 > maxOrdinate1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxOrdinate1), "Maximum ordinate 1 must be greater than or equal to minimum ordinate 1.");
            }
            if (minOrdinate2 > maxOrdinate2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxOrdinate2), "Maximum ordinate 2 must be greater than or equal to minimum ordinate 2.");
            }

            MinOrdinate1 = minOrdinate1;
            MaxOrdinate1 = maxOrdinate1;
            MinOrdinate2 = minOrdinate2;
            MaxOrdinate2 = maxOrdinate2;
        }

        public double MinOrdinate1 { get; }

        public double MaxOrdinate1 { get; }

        public double MinOrdinate2 { get; }

        public double MaxOrdinate2 { get; }

        public bool Intersects(CityGmlSourceBounds other)
        {
            return MinOrdinate1 <= other.MaxOrdinate1
                && MaxOrdinate1 >= other.MinOrdinate1
                && MinOrdinate2 <= other.MaxOrdinate2
                && MaxOrdinate2 >= other.MinOrdinate2;
        }

        public bool Equals(CityGmlSourceBounds other)
        {
            return MinOrdinate1.Equals(other.MinOrdinate1)
                && MaxOrdinate1.Equals(other.MaxOrdinate1)
                && MinOrdinate2.Equals(other.MinOrdinate2)
                && MaxOrdinate2.Equals(other.MaxOrdinate2);
        }

        public override bool Equals(object? obj)
        {
            return obj is CityGmlSourceBounds other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hashCode = MinOrdinate1.GetHashCode();
                hashCode = (hashCode * 397) ^ MaxOrdinate1.GetHashCode();
                hashCode = (hashCode * 397) ^ MinOrdinate2.GetHashCode();
                hashCode = (hashCode * 397) ^ MaxOrdinate2.GetHashCode();
                return hashCode;
            }
        }

        private static void RequireFinite(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(parameterName, "Source bounds must be finite.");
            }
        }
    }

    public static class CityGmlBuildingSelection
    {
        public static IReadOnlyList<CityGmlBuildingFeature> Select(
            IEnumerable<CityGmlBuildingFeature> buildings,
            CityGmlLod lod,
            CityGmlSourceBounds bounds)
        {
            if (buildings == null)
            {
                throw new ArgumentNullException(nameof(buildings));
            }
            if (!Enum.IsDefined(typeof(CityGmlLod), lod))
            {
                throw new ArgumentOutOfRangeException(nameof(lod), "The requested LOD is not supported.");
            }

            var sourceCrs = (string?)null;
            var selected = new List<CityGmlBuildingFeature>();
            foreach (var building in buildings)
            {
                if (building == null)
                {
                    throw new ArgumentException("Buildings cannot contain null values.", nameof(buildings));
                }
                if (sourceCrs == null)
                {
                    sourceCrs = building.SourceCrs;
                }
                else if (building.SourceCrs != sourceCrs)
                {
                    throw new ArgumentException("All buildings must use the same source CRS.", nameof(buildings));
                }

                if (building.Lod != lod)
                {
                    continue;
                }

                if (GetBounds(building.Geometry).Intersects(bounds))
                {
                    selected.Add(building);
                }
            }
            return selected.AsReadOnly();
        }

        public static CityGmlSourceBounds GetBounds(CityGmlGeometry geometry)
        {
            if (geometry == null)
            {
                throw new ArgumentNullException(nameof(geometry));
            }

            var coordinates = geometry.Surfaces
                .SelectMany(surface => surface.ExteriorRing.Coordinates)
                .Concat(geometry.Surfaces.SelectMany(surface =>
                    surface.InteriorRings.SelectMany(ring => ring.Coordinates)));
            var copied = coordinates.ToArray();
            if (copied.Length == 0)
            {
                throw new ArgumentException("Geometry must contain coordinates.", nameof(geometry));
            }

            return new CityGmlSourceBounds(
                copied.Min(coordinate => coordinate.Ordinate1),
                copied.Max(coordinate => coordinate.Ordinate1),
                copied.Min(coordinate => coordinate.Ordinate2),
                copied.Max(coordinate => coordinate.Ordinate2));
        }
    }
}
