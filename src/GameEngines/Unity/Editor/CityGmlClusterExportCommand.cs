#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Shion.CityGML.Core;
using Shion.CityGML.Reader;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shion.CityGML.Unity
{
    public static class CityGmlClusterExportCommand
    {
        public static void ExportFixture()
        {
            GameObject? root = null;
            try
            {
                var fixture = Environment.GetEnvironmentVariable("SHION_CITYGML_FIXTURE");
                var exportFolder = Environment.GetEnvironmentVariable("SHION_CITYGML_EXPORT_FOLDER");
                var lodValue = Environment.GetEnvironmentVariable("SHION_CITYGML_LOD") ?? "Lod1";
                if (string.IsNullOrWhiteSpace(fixture))
                {
                    throw new InvalidOperationException("SHION_CITYGML_FIXTURE is required.");
                }
                if (string.IsNullOrWhiteSpace(exportFolder))
                {
                    throw new InvalidOperationException("SHION_CITYGML_EXPORT_FOLDER is required.");
                }
                if (!Enum.TryParse(lodValue, out CityGmlLod lod))
                {
                    throw new InvalidOperationException("SHION_CITYGML_LOD must be Lod0 or Lod1.");
                }

                IReadOnlyList<CityGmlBuildingFeature> buildings;
                using (var stream = File.OpenRead(fixture))
                {
                    buildings = new CityGmlBuildingReader().Read(stream, lod);
                }
                var limitValue = Environment.GetEnvironmentVariable("SHION_CITYGML_BUILDING_LIMIT");
                if (!string.IsNullOrWhiteSpace(limitValue))
                {
                    if (!int.TryParse(limitValue, out var limit) || limit < 1)
                    {
                        throw new InvalidOperationException(
                            "SHION_CITYGML_BUILDING_LIMIT must be a positive integer.");
                    }
                    buildings = buildings.Take(limit).ToArray();
                }
                root = CityGmlUnitySceneBuilder.Create(buildings);
                var result = CityGmlClusterAssetExporter.Export(root, exportFolder);
                Debug.Log("CityGML Cluster asset export: " + result.PrefabPath
                    + " with " + result.MeshCount + " meshes.");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError("CityGML Cluster asset export failed: " + exception);
                EditorApplication.Exit(1);
            }
            finally
            {
                if (root != null)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        public static void CreateValidationScene()
        {
            try
            {
                var scenePath = Environment.GetEnvironmentVariable("SHION_CLUSTER_VALIDATION_SCENE");
                var lod0Prefab = Environment.GetEnvironmentVariable("SHION_CLUSTER_LOD0_PREFAB");
                var lod1Prefab = Environment.GetEnvironmentVariable("SHION_CLUSTER_LOD1_PREFAB");
                if (string.IsNullOrWhiteSpace(scenePath)
                    || string.IsNullOrWhiteSpace(lod0Prefab)
                    || string.IsNullOrWhiteSpace(lod1Prefab))
                {
                    throw new InvalidOperationException(
                        "Validation scene and both LOD prefab paths are required.");
                }

                var directory = Path.GetDirectoryName(scenePath);
                if (string.IsNullOrEmpty(directory)
                    || !directory.StartsWith("Assets", StringComparison.Ordinal)
                    || !AssetDatabase.IsValidFolder(directory.Replace('\\', '/')))
                {
                    throw new InvalidOperationException(
                        "The validation scene must be inside an existing Assets folder.");
                }
                var prefab0 = AssetDatabase.LoadAssetAtPath<GameObject>(lod0Prefab);
                var prefab1 = AssetDatabase.LoadAssetAtPath<GameObject>(lod1Prefab);
                if (prefab0 == null || prefab1 == null)
                {
                    throw new InvalidOperationException("A Cluster validation prefab could not be loaded.");
                }

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var group = new GameObject("Shion Cluster Validation");
                var instance0 = (GameObject)PrefabUtility.InstantiatePrefab(prefab0);
                instance0.transform.SetParent(group.transform);
                instance0.transform.localPosition = Vector3.left * 20f;
                var instance1 = (GameObject)PrefabUtility.InstantiatePrefab(prefab1);
                instance1.transform.SetParent(group.transform);
                instance1.transform.localPosition = Vector3.right * 20f;
                EditorSceneManager.SaveScene(scene, scenePath);
                Debug.Log("CityGML Cluster validation scene: " + scenePath);
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError("CityGML Cluster validation scene creation failed: " + exception);
                EditorApplication.Exit(1);
            }
        }
    }
}
