#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Shion.CityGML.Core;
using Shion.CityGML.Reader;
using UnityEditor;
using UnityEngine;

namespace Shion.CityGML.Unity.Tests
{
    public sealed class CityGmlUnitySceneBuilderTests
    {
        private readonly List<UnityEngine.Object> createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (var index = createdObjects.Count - 1; index >= 0; index--)
            {
                if (createdObjects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObjects[index]);
                }
            }
            createdObjects.Clear();
        }

        [Test]
        public void CreatesMeshAndMetadataFromFeature()
        {
            var feature = Feature("building-1", "411", 2013, Coordinates());
            var root = CityGmlUnitySceneBuilder.Create(new[] { feature }, 1000);
            createdObjects.Add(root);
            TrackBuildingAssets(root);

            Assert.That(root.transform.childCount, Is.EqualTo(1));
            var building = root.transform.GetChild(0).gameObject;
            Assert.That(building.name, Is.EqualTo("building-1"));
            var metadata = building.GetComponent<CityGmlBuildingMetadata>();
            Assert.That(metadata, Is.Not.Null);
            Assert.That(metadata.FeatureId, Is.EqualTo("building-1"));
            Assert.That(metadata.SourceCrs, Is.EqualTo("EPSG:6697"));
            Assert.That(metadata.Lod, Is.EqualTo(CityGmlLod.Lod1));
            Assert.That(metadata.MeasuredHeight, Is.EqualTo(4.5));
            Assert.That(metadata.MeasuredHeightUnit, Is.EqualTo("m"));
            Assert.That(metadata.Usage, Is.EqualTo("411"));
            Assert.That(metadata.YearOfConstruction, Is.EqualTo(2013));

            var mesh = building.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.vertexCount, Is.EqualTo(5));
            Assert.That(mesh.triangles.Length, Is.EqualTo(9));
            Assert.That(mesh.vertices[0], Is.EqualTo(Vector3.zero));
            Assert.That(mesh.vertices[2].x, Is.EqualTo(2000).Within(0.001));
            Assert.That(mesh.vertices[2].z, Is.EqualTo(1000).Within(0.001));
            var material = building.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(material, Is.Not.Null);
            Assert.That(material.shader.name, Is.EqualTo(CityGmlUnityMaterialFactory.BuiltInStandardShader));
            Assert.That(material.doubleSidedGI, Is.True);
            var triangleNormal = Vector3.Cross(
                mesh.vertices[mesh.triangles[1]] - mesh.vertices[mesh.triangles[0]],
                mesh.vertices[mesh.triangles[2]] - mesh.vertices[mesh.triangles[0]]);
            Assert.That(triangleNormal.y, Is.LessThan(0));
        }

        [Test]
        public void CreatesNoObjectsWhenLaterFeatureCannotBeConverted()
        {
            var valid = Feature("valid", "411", 2013, Coordinates());
            var invalid = FeatureWithInteriorRing();
            var existing = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            Assert.Throws<NotSupportedException>(
                () => CityGmlUnitySceneBuilder.Create(new[] { valid, invalid }));

            var after = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(after.Length, Is.EqualTo(existing.Length));
        }

        [Test]
        public void RejectsDegenerateSurface()
        {
            var coordinates = new[]
            {
                new CityGmlCoordinate(1, 2, 0),
                new CityGmlCoordinate(1, 3, 0),
                new CityGmlCoordinate(1, 4, 0),
                new CityGmlCoordinate(1, 2, 0)
            };
            Assert.Throws<InvalidOperationException>(
                () => CityGmlUnitySceneBuilder.Create(new[] { Feature("degenerate", "411", 2013, coordinates) }));
        }

        [Test]
        public void RejectsMixedLodOrCrs()
        {
            var feature = Feature("same-source", "411", 2013, Coordinates());
            var otherLodGeometry = new Dictionary<CityGmlLod, CityGmlGeometry>
            {
                { CityGmlLod.Lod0, feature.Geometry }
            };
            var other = CityGmlBuildingFeature.SelectLod(
                "other",
                feature.Attributes,
                "EPSG:6697",
                CityGmlLod.Lod0,
                otherLodGeometry);

            Assert.Throws<ArgumentException>(
                () => CityGmlUnitySceneBuilder.Create(new[] { feature, other }));
        }

        [Test]
        public void CreatesOnlyBuildingsIntersectingSourceRange()
        {
            var inside = Feature("inside", "411", 2013, Coordinates());
            var outside = Feature("outside", "411", 2013, Coordinates(100));
            var crossing = Feature("crossing", "411", 2013, Coordinates(-0.5));

            var selected = CityGmlBuildingSelection.Select(
                new[] { inside, crossing, outside },
                CityGmlLod.Lod1,
                new CityGmlSourceBounds(0.5, 2, 0.5, 4));
            var root = CityGmlUnitySceneBuilder.Create(selected);
            createdObjects.Add(root);
            TrackBuildingAssets(root);

            Assert.That(root.transform.childCount, Is.EqualTo(2));
            Assert.That(root.transform.GetChild(0).name, Is.EqualTo("inside"));
            Assert.That(root.transform.GetChild(1).name, Is.EqualTo("crossing"));
            Assert.That(root.transform.GetChild(0).GetComponent<CityGmlBuildingMetadata>().Usage, Is.EqualTo("411"));
        }

        [Test]
        public void ProgressiveImportReportsCompletionAndKeepsAllBuildings()
        {
            var session = new CityGmlUnityImportSession(new[]
            {
                Feature("first", "411", 2013, Coordinates()),
                Feature("second", "411", 2013, Coordinates(10))
            });

            session.Start();
            Assert.That(session.State, Is.EqualTo(CityGmlImportState.Running));
            Assert.That(session.Progress, Is.EqualTo(0));
            Assert.That(session.Advance(), Is.True);
            Assert.That(session.Completed, Is.EqualTo(1));
            Assert.That(session.Root!.transform.childCount, Is.EqualTo(1));
            Assert.That(session.Advance(), Is.True);
            Assert.That(session.State, Is.EqualTo(CityGmlImportState.Completed));
            Assert.That(session.Root.transform.childCount, Is.EqualTo(2));
            Assert.That(session.Progress, Is.EqualTo(1));

            createdObjects.Add(session.Root);
            TrackBuildingAssets(session.Root);
        }

        [Test]
        public void ProgressiveImportCancellationRemovesPartialObjects()
        {
            var session = new CityGmlUnityImportSession(new[]
            {
                Feature("first", "411", 2013, Coordinates()),
                Feature("second", "411", 2013, Coordinates(10))
            });
            session.Start();
            var root = session.Root!;
            session.Advance();
            var mesh = root.GetComponentInChildren<MeshFilter>().sharedMesh;
            var material = root.GetComponentInChildren<MeshRenderer>().sharedMaterial;

            session.Cancel();

            Assert.That(session.State, Is.EqualTo(CityGmlImportState.Cancelled));
            Assert.That(session.Root, Is.Null);
            Assert.That(root == null, Is.True);
            Assert.That(mesh == null, Is.True);
            Assert.That(material == null, Is.True);
            Assert.That(session.Error, Is.Null);
        }

        [Test]
        public void ProgressiveImportFailureRollsBackEarlierBuildings()
        {
            var session = new CityGmlUnityImportSession(new[]
            {
                Feature("first", "411", 2013, Coordinates()),
                FeatureWithInteriorRing()
            });
            session.Start();
            var root = session.Root!;
            Assert.That(session.Advance(), Is.True);

            Assert.That(session.Advance(), Is.False);
            Assert.That(session.State, Is.EqualTo(CityGmlImportState.Failed));
            Assert.That(session.Error, Is.TypeOf<NotSupportedException>());
            Assert.That(session.Root, Is.Null);
            Assert.That(root == null, Is.True);
        }

        [Test]
        public void ProgressiveImportRejectsAdvancingBeforeStart()
        {
            var session = new CityGmlUnityImportSession(new[]
            {
                Feature("first", "411", 2013, Coordinates())
            });

            Assert.Throws<InvalidOperationException>(() => session.Advance());
            Assert.That(session.State, Is.EqualTo(CityGmlImportState.NotStarted));
        }

        [TestCase(CityGmlLod.Lod0, 91)]
        [TestCase(CityGmlLod.Lod1, 91)]
        public void ImportsRealFixtureWhenConfigured(CityGmlLod lod, int expectedCount)
        {
            var path = Environment.GetEnvironmentVariable("SHION_CITYGML_FIXTURE");
            if (string.IsNullOrEmpty(path))
            {
                Assert.Ignore("Set SHION_CITYGML_FIXTURE to run the local fixture test.");
                return;
            }

            IReadOnlyList<CityGmlBuildingFeature> buildings;
            using (var stream = File.OpenRead(path))
            {
                buildings = new CityGmlBuildingReader().Read(stream, lod);
            }

            var root = CityGmlUnitySceneBuilder.Create(buildings);
            createdObjects.Add(root);
            TrackBuildingAssets(root);

            Assert.That(root.transform.childCount, Is.EqualTo(expectedCount));
            var first = root.transform.GetChild(0);
            Assert.That(first.name, Is.EqualTo(buildings[0].FeatureId));
            Assert.That(first.GetComponent<CityGmlBuildingMetadata>().Lod, Is.EqualTo(lod));
            Assert.That(first.GetComponent<MeshFilter>().sharedMesh.triangles.Length, Is.GreaterThan(0));
        }

        [Test]
        public void RealFixtureRangeImportMatchesIndependentBoundsSelection()
        {
            var path = Environment.GetEnvironmentVariable("SHION_CITYGML_FIXTURE");
            if (string.IsNullOrEmpty(path))
            {
                Assert.Ignore("Set SHION_CITYGML_FIXTURE to run the local fixture test.");
                return;
            }

            IReadOnlyList<CityGmlBuildingFeature> buildings;
            using (var stream = File.OpenRead(path))
            {
                buildings = new CityGmlBuildingReader().Read(stream, CityGmlLod.Lod1);
            }
            var bounds = CityGmlBuildingSelection.GetBounds(buildings[0].Geometry);
            var expected = buildings.Where(building =>
                CityGmlBuildingSelection.GetBounds(building.Geometry).Intersects(bounds)).Select(building => building.FeatureId).ToArray();

            var root = CityGmlUnitySceneBuilder.Import(path, CityGmlLod.Lod1, bounds);
            createdObjects.Add(root);
            TrackBuildingAssets(root);

            Assert.That(root.transform.Cast<Transform>().Select(child => child.name), Is.EqualTo(expected));
            Assert.That(expected, Is.Not.Empty);
            Assert.That(expected.Length, Is.LessThan(buildings.Count));
        }

        [Test]
        public void RealFixtureRangeImportFailsWithoutCreatingObjectsWhenNothingMatches()
        {
            var path = Environment.GetEnvironmentVariable("SHION_CITYGML_FIXTURE");
            if (string.IsNullOrEmpty(path))
            {
                Assert.Ignore("Set SHION_CITYGML_FIXTURE to run the local fixture test.");
                return;
            }
            var existing = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            Assert.Throws<InvalidOperationException>(
                () => CityGmlUnitySceneBuilder.Import(
                    path,
                    CityGmlLod.Lod1,
                    new CityGmlSourceBounds(0, 1, 0, 1)));

            var after = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(after.Length, Is.EqualTo(existing.Length));
        }

        [TestCase(CityGmlLod.Lod0)]
        [TestCase(CityGmlLod.Lod1)]
        public void ProgressiveRealFixtureImportCompletesAllBuildings(CityGmlLod lod)
        {
            var path = Environment.GetEnvironmentVariable("SHION_CITYGML_FIXTURE");
            if (string.IsNullOrEmpty(path))
            {
                Assert.Ignore("Set SHION_CITYGML_FIXTURE to run the local fixture test.");
                return;
            }

            IReadOnlyList<CityGmlBuildingFeature> buildings;
            using (var stream = File.OpenRead(path))
            {
                buildings = new CityGmlBuildingReader().Read(stream, lod);
            }
            var session = new CityGmlUnityImportSession(buildings);
            session.Start();
            while (session.State == CityGmlImportState.Running)
            {
                session.Advance();
            }

            Assert.That(session.State, Is.EqualTo(CityGmlImportState.Completed));
            Assert.That(session.Completed, Is.EqualTo(91));
            Assert.That(session.Root!.transform.childCount, Is.EqualTo(91));
            createdObjects.Add(session.Root);
            TrackBuildingAssets(session.Root);
        }

        [Test]
        public void ClusterExporterCreatesPersistentPrefabAndSubAssets()
        {
            var root = CityGmlUnitySceneBuilder.Create(new[] { Feature("persistent", "411", 2013, Coordinates()) });
            createdObjects.Add(root);
            TrackBuildingAssets(root);
            var folder = "Assets/Generated/ShionTests-" + Guid.NewGuid().ToString("N");

            try
            {
                var result = CityGmlClusterAssetExporter.Export(root, folder);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(result.PrefabPath);
                var renderer = prefab.GetComponentInChildren<MeshRenderer>();
                var filter = prefab.GetComponentInChildren<MeshFilter>();
                var dependencies = AssetDatabase.GetDependencies(result.PrefabPath, true);

                Assert.That(result.Folder, Is.EqualTo(folder));
                Assert.That(result.MeshCount, Is.EqualTo(1));
                Assert.That(prefab, Is.Not.Null);
                Assert.That(prefab.GetComponentsInChildren<CityGmlBuildingMetadata>(true), Is.Empty);
                Assert.That(filter.sharedMesh, Is.Not.Null);
                Assert.That(renderer.sharedMaterial, Is.Not.Null);
                Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo(
                    CityGmlUnityMaterialFactory.BuiltInStandardShader));
                Assert.That(dependencies, Does.Contain(AssetDatabase.GetAssetPath(filter.sharedMesh)));
                Assert.That(dependencies, Does.Contain(AssetDatabase.GetAssetPath(renderer.sharedMaterial)));
                Assert.That(AssetDatabase.GetAssetPath(prefab), Is.EqualTo(result.PrefabPath));
            }
            finally
            {
                AssetDatabase.DeleteAsset(folder);
                AssetDatabase.Refresh();
            }
        }

        [Test]
        public void ClusterExporterRollsBackFolderWhenBuildingMeshIsMissing()
        {
            var folder = "Assets/Generated/ShionRollback-" + Guid.NewGuid().ToString("N");
            var root = new GameObject("Incomplete");
            var child = new GameObject("Missing mesh");
            child.transform.SetParent(root.transform);
            child.AddComponent<MeshFilter>();
            child.AddComponent<MeshRenderer>();

            try
            {
                Assert.Throws<InvalidOperationException>(
                    () => CityGmlClusterAssetExporter.Export(root, folder));
                Assert.That(AssetDatabase.IsValidFolder(folder), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                AssetDatabase.DeleteAsset(folder);
                AssetDatabase.Refresh();
            }
        }

        [TestCase("")]
        [TestCase("Other/CityGML")]
        [TestCase("../Outside")]
        [TestCase("Assets2/CityGML")]
        [TestCase("Assets/../../Outside")]
        public void ClusterExporterRejectsNonAssetFolders(string folder)
        {
            var root = new GameObject("Invalid export");
            try
            {
                Assert.Throws<ArgumentException>(
                    () => CityGmlClusterAssetExporter.Export(root, folder));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ClusterExporterNormalizesAssetFolderSeparatorsAndDotSegments()
        {
            var root = CityGmlUnitySceneBuilder.Create(new[] { Feature("normalized", "411", 2013, Coordinates()) });
            createdObjects.Add(root);
            TrackBuildingAssets(root);
            var suffix = Guid.NewGuid().ToString("N");
            var requested = "Assets\\Generated\\" + suffix + "\\nested\\..\\Cluster";
            var expected = "Assets/Generated/" + suffix + "/Cluster";

            try
            {
                var result = CityGmlClusterAssetExporter.Export(root, requested);
                Assert.That(result.Folder, Is.EqualTo(expected));
                Assert.That(result.PrefabPath, Does.StartWith(expected + "/"));
            }
            finally
            {
                AssetDatabase.DeleteAsset("Assets/Generated/" + suffix);
                AssetDatabase.Refresh();
            }
        }

        [Test]
        public void ClusterValidationPrefabsKeepPersistentLodReferences()
        {
            var paths = new[]
            {
                "Assets/CityGMLClusterValidation/Lod0/CityGML_LOD_Lod0_Assets.prefab",
                "Assets/CityGMLClusterValidation/Lod1/CityGML_LOD_Lod1_Assets.prefab"
            };
            foreach (var path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(prefab, Is.Not.Null);
                var filter = prefab.GetComponentInChildren<MeshFilter>();
                var renderer = prefab.GetComponentInChildren<MeshRenderer>();
                Assert.That(AssetDatabase.GetAssetPath(filter.sharedMesh), Does.StartWith("Assets/"));
                Assert.That(AssetDatabase.GetAssetPath(renderer.sharedMaterial), Does.StartWith("Assets/"));
                Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo(
                    CityGmlUnityMaterialFactory.BuiltInStandardShader));
                Assert.That(prefab.GetComponentsInChildren<CityGmlBuildingMetadata>(true), Is.Empty);
            }
        }

        private void TrackBuildingAssets(GameObject root)
        {
            createdObjects.Add(root.GetComponentInChildren<MeshRenderer>().sharedMaterial);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                createdObjects.Add(filter.sharedMesh);
            }
        }

        private static CityGmlBuildingFeature Feature(
            string id,
            string usage,
            int year,
            IReadOnlyList<CityGmlCoordinate> coordinates)
        {
            var geometry = new CityGmlGeometry(new[]
            {
                new CityGmlSurface(
                    new CityGmlLinearRing(coordinates),
                    Array.Empty<CityGmlLinearRing>())
            });
            return CityGmlBuildingFeature.SelectLod(
                id,
                new CityGmlBuildingAttributes(4.5, "m", usage, year),
                "EPSG:6697",
                CityGmlLod.Lod1,
                new Dictionary<CityGmlLod, CityGmlGeometry> { { CityGmlLod.Lod1, geometry } });
        }

        private static CityGmlBuildingFeature FeatureWithInteriorRing()
        {
            var exterior = new CityGmlLinearRing(Coordinates());
            var interior = new CityGmlLinearRing(new[]
            {
                new CityGmlCoordinate(0.25, 0.25, 0),
                new CityGmlCoordinate(0.5, 0.25, 0),
                new CityGmlCoordinate(0.5, 0.5, 0),
                new CityGmlCoordinate(0.25, 0.25, 0)
            });
            var geometry = new CityGmlGeometry(new[]
            {
                new CityGmlSurface(exterior, new[] { interior })
            });
            return CityGmlBuildingFeature.SelectLod(
                "invalid",
                new CityGmlBuildingAttributes(4.5, "m", "411", 2013),
                "EPSG:6697",
                CityGmlLod.Lod1,
                new Dictionary<CityGmlLod, CityGmlGeometry> { { CityGmlLod.Lod1, geometry } });
        }

        private static CityGmlCoordinate[] Coordinates(double offset = 0)
        {
            return new[]
            {
                new CityGmlCoordinate(offset + 1, 2, 0),
                new CityGmlCoordinate(offset + 1, 4, 0),
                new CityGmlCoordinate(offset + 2, 4, 0),
                new CityGmlCoordinate(offset + 1.5, 3, 0),
                new CityGmlCoordinate(offset + 2, 2, 0),
                new CityGmlCoordinate(offset + 1, 2, 0)
            };
        }
    }
}
