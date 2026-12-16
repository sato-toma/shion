#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using Shion.CityGML.Core;
using Shion.CityGML.Reader;
using UnityEngine;

namespace Shion.CityGML.Unity
{
    public static class CityGmlUnitySceneBuilder
    {
        public const float DefaultHorizontalScale = 100000f;

        public static GameObject Import(
            string path,
            CityGmlLod lod,
            float horizontalScale = DefaultHorizontalScale,
            Transform? parent = null)
        {
            return Import(path, lod, null, horizontalScale, parent);
        }

        public static GameObject Import(
            string path,
            CityGmlLod lod,
            CityGmlSourceBounds? sourceBounds,
            float horizontalScale = DefaultHorizontalScale,
            Transform? parent = null)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A CityGML path is required.", nameof(path));
            }
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("The CityGML file was not found.", path);
            }
            if (!IsFinitePositive(horizontalScale))
            {
                throw new ArgumentOutOfRangeException(nameof(horizontalScale), "Horizontal scale must be finite and positive.");
            }

            IReadOnlyList<CityGmlBuildingFeature> buildings;
            using (var stream = File.OpenRead(path))
            {
                buildings = new CityGmlBuildingReader().Read(stream, lod);
            }
            if (sourceBounds.HasValue)
            {
                buildings = CityGmlBuildingSelection.Select(buildings, lod, sourceBounds.Value);
                if (buildings.Count == 0)
                {
                    throw new InvalidOperationException("No buildings match the selected source range.");
                }
            }

            return Create(buildings, horizontalScale, parent);
        }

        public static CityGmlUnityImportSession CreateImportSession(
            string path,
            CityGmlLod lod,
            CityGmlSourceBounds? sourceBounds = null,
            float horizontalScale = DefaultHorizontalScale)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A CityGML path is required.", nameof(path));
            }
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("The CityGML file was not found.", path);
            }

            IReadOnlyList<CityGmlBuildingFeature> buildings;
            using (var stream = File.OpenRead(path))
            {
                buildings = new CityGmlBuildingReader().Read(stream, lod);
            }
            if (sourceBounds.HasValue)
            {
                buildings = CityGmlBuildingSelection.Select(buildings, lod, sourceBounds.Value);
                if (buildings.Count == 0)
                {
                    throw new InvalidOperationException("No buildings match the selected source range.");
                }
            }
            return new CityGmlUnityImportSession(buildings, horizontalScale);
        }

        public static GameObject Create(
            IReadOnlyList<CityGmlBuildingFeature> buildings,
            float horizontalScale = DefaultHorizontalScale,
            Transform? parent = null)
        {
            if (buildings == null)
            {
                throw new ArgumentNullException(nameof(buildings));
            }
            if (buildings.Count == 0)
            {
                throw new ArgumentException("At least one building is required.", nameof(buildings));
            }
            if (!IsFinitePositive(horizontalScale))
            {
                throw new ArgumentOutOfRangeException(nameof(horizontalScale), "Horizontal scale must be finite and positive.");
            }

            var firstFeature = buildings[0];
            if (firstFeature == null)
            {
                throw new ArgumentException("Buildings cannot contain null values.", nameof(buildings));
            }
            var origin = firstFeature.Geometry.Surfaces[0].ExteriorRing.Coordinates[0];
            var prepared = new List<PreparedMesh>(buildings.Count);
            for (var buildingIndex = 0; buildingIndex < buildings.Count; buildingIndex++)
            {
                var feature = buildings[buildingIndex];
                if (feature == null)
                {
                    throw new ArgumentException("Buildings cannot contain null values.", nameof(buildings));
                }
                if (feature.Lod != firstFeature.Lod || feature.SourceCrs != firstFeature.SourceCrs)
                {
                    throw new ArgumentException("All buildings must use the same LOD and source CRS.", nameof(buildings));
                }
                prepared.Add(PrepareMesh(feature, origin, horizontalScale));
            }

            GameObject? root = null;
            Material? material = null;
            var meshes = new List<Mesh>();
            try
            {
                root = new GameObject("CityGML LOD " + prepared[0].Feature.Lod);
                if (parent != null)
                {
                    root.transform.SetParent(parent, false);
                }
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader == null)
                {
                    throw new InvalidOperationException("No Unity rendering shader is available.");
                }
                material = new Material(shader) { name = "CityGML Preview" };
                if (material.HasProperty("_Cull"))
                {
                    material.SetFloat("_Cull", 0f);
                }
                material.doubleSidedGI = true;

                for (var index = 0; index < prepared.Count; index++)
                {
                    meshes.Add(CreateBuildingObject(root.transform, prepared[index], material));
                }
                return root;
            }
            catch
            {
                if (root != null)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
                for (var index = 0; index < meshes.Count; index++)
                {
                    UnityEngine.Object.DestroyImmediate(meshes[index]);
                }
                if (material != null)
                {
                    UnityEngine.Object.DestroyImmediate(material);
                }
                throw;
            }
        }

        internal static PreparedMesh PrepareMesh(
            CityGmlBuildingFeature feature,
            CityGmlCoordinate origin,
            float horizontalScale)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (var surfaceIndex = 0; surfaceIndex < feature.Geometry.Surfaces.Count; surfaceIndex++)
            {
                var surface = feature.Geometry.Surfaces[surfaceIndex];
                if (surface.InteriorRings.Count != 0)
                {
                    throw new NotSupportedException(
                        "Building " + feature.FeatureId + " contains an interior ring in surface " + surfaceIndex + ".");
                }

                var ring = surface.ExteriorRing.Coordinates;
                var surfaceVertices = new List<Vector3>(ring.Count - 1);
                for (var coordinateIndex = 0; coordinateIndex < ring.Count - 1; coordinateIndex++)
                {
                    var coordinate = ring[coordinateIndex];
                    var x = (float)((coordinate.Ordinate2 - origin.Ordinate2) * horizontalScale);
                    var y = (float)(coordinate.Ordinate3 - origin.Ordinate3);
                    var z = (float)((coordinate.Ordinate1 - origin.Ordinate1) * horizontalScale);
                    if (!IsFinite(x) || !IsFinite(y) || !IsFinite(z))
                    {
                        throw new InvalidOperationException("Converted coordinates are outside the supported range.");
                    }
                    surfaceVertices.Add(new Vector3(x, y, z));
                }

                var offset = vertices.Count;
                vertices.AddRange(surfaceVertices);
                foreach (var triangle in Triangulate(surfaceVertices, feature.FeatureId, surfaceIndex))
                {
                    triangles.Add(offset + triangle);
                }
            }

            return new PreparedMesh(feature, vertices.ToArray(), triangles.ToArray());
        }

        private static int[] Triangulate(List<Vector3> vertices, string featureId, int surfaceIndex)
        {
            if (vertices.Count < 3)
            {
                throw new InvalidOperationException("Building " + featureId + " has fewer than three vertices in surface " + surfaceIndex + ".");
            }

            var normal = CalculateNormal(vertices);
            if (normal.sqrMagnitude < 1e-12f)
            {
                throw new InvalidOperationException("Building " + featureId + " has a degenerate surface " + surfaceIndex + ".");
            }
            var projection = SelectProjection(normal);
            var points = new List<Vector2>(vertices.Count);
            var remaining = new List<int>(vertices.Count);
            for (var index = 0; index < vertices.Count; index++)
            {
                points.Add(Projection(vertices[index], projection));
                remaining.Add(index);
            }
            var projectedNormal = projection == 0 ? normal.x : projection == 1 ? -normal.y : normal.z;
            if (SignedArea(points) < 0f)
            {
                remaining.Reverse();
            }

            var triangles = new List<int>((vertices.Count - 2) * 3);
            var guard = remaining.Count * remaining.Count;
            while (remaining.Count > 3 && guard-- > 0)
            {
                var clipped = false;
                for (var index = 0; index < remaining.Count; index++)
                {
                    var previous = remaining[(index + remaining.Count - 1) % remaining.Count];
                    var current = remaining[index];
                    var next = remaining[(index + 1) % remaining.Count];
                    if (!IsConvex(points[previous], points[current], points[next]))
                    {
                        continue;
                    }

                    var containsPoint = false;
                    for (var candidateIndex = 0; candidateIndex < remaining.Count; candidateIndex++)
                    {
                        var candidate = remaining[candidateIndex];
                        if (candidate != previous && candidate != current && candidate != next
                            && PointInTriangle(points[candidate], points[previous], points[current], points[next]))
                        {
                            containsPoint = true;
                            break;
                        }
                    }
                    if (containsPoint)
                    {
                        continue;
                    }

                    triangles.Add(previous);
                    triangles.Add(current);
                    triangles.Add(next);
                    remaining.RemoveAt(index);
                    clipped = true;
                    break;
                }
                if (!clipped)
                {
                    break;
                }
            }

            if (remaining.Count != 3)
            {
                throw new InvalidOperationException("Building " + featureId + " has an unsupported polygon in surface " + surfaceIndex + ".");
            }
            triangles.AddRange(remaining);
            var result = triangles.ToArray();
            if (projectedNormal < 0f)
            {
                for (var index = 0; index < result.Length; index += 3)
                {
                    (result[index + 1], result[index + 2]) = (result[index + 2], result[index + 1]);
                }
            }
            return result;
        }

        private static Vector3 CalculateNormal(IReadOnlyList<Vector3> vertices)
        {
            var normal = Vector3.zero;
            for (var index = 0; index < vertices.Count; index++)
            {
                var current = vertices[index];
                var next = vertices[(index + 1) % vertices.Count];
                normal.x += (current.y - next.y) * (current.z + next.z);
                normal.y += (current.z - next.z) * (current.x + next.x);
                normal.z += (current.x - next.x) * (current.y + next.y);
            }
            return normal;
        }

        private static int SelectProjection(Vector3 normal)
        {
            var x = Mathf.Abs(normal.x);
            var y = Mathf.Abs(normal.y);
            var z = Mathf.Abs(normal.z);
            return x >= y && x >= z ? 0 : y >= z ? 1 : 2;
        }

        private static Vector2 Projection(Vector3 value, int droppedAxis)
        {
            return droppedAxis == 0 ? new Vector2(value.y, value.z)
                : droppedAxis == 1 ? new Vector2(value.x, value.z)
                    : new Vector2(value.x, value.y);
        }

        private static float SignedArea(IReadOnlyList<Vector2> points)
        {
            var area = 0f;
            for (var index = 0; index < points.Count; index++)
            {
                var current = points[index];
                var next = points[(index + 1) % points.Count];
                area += current.x * next.y - next.x * current.y;
            }
            return area * 0.5f;
        }

        private static bool IsConvex(Vector2 previous, Vector2 current, Vector2 next)
        {
            return Cross(previous, current, next) > 1e-8f;
        }

        private static float Cross(Vector2 a, Vector2 b, Vector2 point)
        {
            return (b.x - a.x) * (point.y - a.y) - (b.y - a.y) * (point.x - a.x);
        }

        private static bool PointInTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c)
        {
            var d1 = Cross(a, b, point);
            var d2 = Cross(b, c, point);
            var d3 = Cross(c, a, point);
            var hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
            var hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(hasNegative && hasPositive);
        }

        internal static Mesh CreateBuildingObject(Transform root, PreparedMesh prepared, Material material)
        {
            var buildingObject = new GameObject(prepared.Feature.FeatureId);
            buildingObject.transform.SetParent(root, false);
            var metadata = buildingObject.AddComponent<CityGmlBuildingMetadata>();
            metadata.Initialize(prepared.Feature);

            var mesh = new Mesh { name = prepared.Feature.FeatureId + " Mesh" };
            mesh.vertices = prepared.Vertices;
            mesh.triangles = prepared.Triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            buildingObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            buildingObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return mesh;
        }

        internal static bool IsFinitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        internal sealed class PreparedMesh
        {
            public PreparedMesh(CityGmlBuildingFeature feature, Vector3[] vertices, int[] triangles)
            {
                Feature = feature;
                Vertices = vertices;
                Triangles = triangles;
            }

            public CityGmlBuildingFeature Feature { get; }

            public Vector3[] Vertices { get; }

            public int[] Triangles { get; }
        }
    }

}
