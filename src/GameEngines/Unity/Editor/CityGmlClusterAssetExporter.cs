#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Shion.CityGML.Unity
{
    public sealed class CityGmlClusterAssetExportResult
    {
        internal CityGmlClusterAssetExportResult(string folder, string prefabPath, int meshCount)
        {
            Folder = folder;
            PrefabPath = prefabPath;
            MeshCount = meshCount;
        }

        public string Folder { get; }

        public string PrefabPath { get; }

        public int MeshCount { get; }
    }

    public static class CityGmlClusterAssetExporter
    {
        public static CityGmlClusterAssetExportResult Export(
            GameObject sourceRoot,
            string assetFolder)
        {
            if (sourceRoot == null)
            {
                throw new ArgumentNullException(nameof(sourceRoot));
            }
            if (string.IsNullOrWhiteSpace(assetFolder))
            {
                throw new ArgumentException("An asset folder is required.", nameof(assetFolder));
            }

            var folder = NormalizeFolder(assetFolder);
            if (AssetDatabase.IsValidFolder(folder) || AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(folder) != null)
            {
                folder = NextAvailableFolder(folder);
            }
            var createdFolders = CreateFolderTree(folder);
            var createdAssets = new List<string>();
            GameObject? exportRoot = null;
            try
            {
                exportRoot = UnityEngine.Object.Instantiate(sourceRoot);
                exportRoot.name = sourceRoot.name + " Assets";
                StripShionSpecificComponents(exportRoot);
                var materialPath = CombineAssetPath(folder, "CityGMLPreview.mat");
                var material = CreateBuiltInMaterial();
                AssetDatabase.CreateAsset(material, materialPath);
                createdAssets.Add(materialPath);

                var filters = exportRoot.GetComponentsInChildren<MeshFilter>(true);
                var meshPaths = new List<string>(filters.Length);
                for (var index = 0; index < filters.Length; index++)
                {
                    var filter = filters[index];
                    if (filter.sharedMesh == null)
                    {
                        throw new InvalidOperationException("Exported building has no mesh.");
                    }

                    var meshName = SafeName(index + "-" + filter.transform.name) + ".asset";
                    var meshPath = CombineAssetPath(folder, meshName);
                    var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                    mesh.name = Path.GetFileNameWithoutExtension(meshName);
                    AssetDatabase.CreateAsset(mesh, meshPath);
                    createdAssets.Add(meshPath);
                    meshPaths.Add(meshPath);
                    filter.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                }

                foreach (var renderer in exportRoot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                var prefabPath = CombineAssetPath(folder, SafeName(exportRoot.name) + ".prefab");
                createdAssets.Add(prefabPath);
                var prefab = PrefabUtility.SaveAsPrefabAsset(exportRoot, prefabPath);
                if (prefab == null)
                {
                    throw new InvalidOperationException("Unity could not create the exported prefab.");
                }
                AssetDatabase.SaveAssets();
                return new CityGmlClusterAssetExportResult(folder, prefabPath, meshPaths.Count);
            }
            catch
            {
                for (var index = createdAssets.Count - 1; index >= 0; index--)
                {
                    AssetDatabase.DeleteAsset(createdAssets[index]);
                }
                for (var index = createdFolders.Count - 1; index >= 0; index--)
                {
                    AssetDatabase.DeleteAsset(createdFolders[index]);
                }
                throw;
            }
            finally
            {
                if (exportRoot != null)
                {
                    UnityEngine.Object.DestroyImmediate(exportRoot);
                }
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }

        private static Material CreateBuiltInMaterial()
        {
            var material = CityGmlUnityMaterialFactory.CreateClusterMaterial();
            return material;
        }

        private static string NormalizeFolder(string folder)
        {
            var normalizedInput = folder.Replace(
                Path.AltDirectorySeparatorChar,
                Path.DirectorySeparatorChar);
            if (Path.IsPathRooted(normalizedInput))
            {
                throw new ArgumentException("The export folder must be a project-relative Assets path.", nameof(folder));
            }

            var dataPath = Path.GetFullPath(Application.dataPath);
            var segments = normalizedInput.Split(
                new[] { Path.DirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0
                || !string.Equals(segments[0], "Assets", StringComparison.Ordinal))
            {
                throw new ArgumentException("The export folder must be inside Assets.", nameof(folder));
            }

            var relativeUnderAssets = normalizedInput.Substring("Assets".Length).TrimStart(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
            var fullPath = string.IsNullOrEmpty(relativeUnderAssets)
                ? dataPath
                : Path.GetFullPath(Path.Combine(dataPath, relativeUnderAssets));
            var relativePath = Path.GetRelativePath(dataPath, fullPath);
            if (Path.IsPathRooted(relativePath)
                || relativePath == ".."
                || relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new ArgumentException("The export folder must remain inside Assets.", nameof(folder));
            }

            return relativePath == "."
                ? "Assets"
                : CombineAssetPath("Assets", relativePath);
        }

        private static string NextAvailableFolder(string folder)
        {
            for (var suffix = 1; suffix < 10000; suffix++)
            {
                var candidate = folder + "-" + suffix;
                if (!AssetDatabase.IsValidFolder(candidate)
                    && AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(candidate) == null)
                {
                    return candidate;
                }
            }
            throw new InvalidOperationException("No available export folder name could be created.");
        }

        private static List<string> CreateFolderTree(string folder)
        {
            var relativeFolder = Path.GetRelativePath("Assets", folder);
            if (relativeFolder == "." || Path.IsPathRooted(relativeFolder)
                || relativeFolder == ".."
                || relativeFolder.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new ArgumentException("The export folder must be inside Assets.", nameof(folder));
            }
            var parts = relativeFolder.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);

            var created = new List<string>();
            try
            {
                var current = "Assets";
                for (var index = 0; index < parts.Length; index++)
                {
                    if (string.IsNullOrWhiteSpace(parts[index]))
                    {
                        throw new ArgumentException("The export folder must use normal child folder names.", nameof(folder));
                    }
                    var next = CombineAssetPath(current, parts[index]);
                    if (!AssetDatabase.IsValidFolder(next))
                    {
                        var guid = AssetDatabase.CreateFolder(current, parts[index]);
                        if (string.IsNullOrEmpty(guid))
                        {
                            throw new IOException("Unity could not create asset folder " + next + ".");
                        }
                        created.Add(next);
                    }
                    current = next;
                }
                return created;
            }
            catch
            {
                for (var index = created.Count - 1; index >= 0; index--)
                {
                    AssetDatabase.DeleteAsset(created[index]);
                }
                throw;
            }
        }

        private static string CombineAssetPath(params string[] parts)
        {
            var combined = Path.Combine(parts);
            return Path.DirectorySeparatorChar == '/'
                ? combined
                : combined.Replace(Path.DirectorySeparatorChar, '/');
        }

        private static string SafeName(string value)
        {
            var result = new StringBuilder(value.Length);
            for (var index = 0; index < value.Length; index++)
            {
                var character = value[index];
                result.Append(char.IsLetterOrDigit(character) || character == '-' || character == '_'
                    ? character
                    : '_');
            }
            return string.IsNullOrWhiteSpace(result.ToString()) ? "CityGML" : result.ToString();
        }

        private static void StripShionSpecificComponents(GameObject root)
        {
            foreach (var metadata in root.GetComponentsInChildren<CityGmlBuildingMetadata>(true))
            {
                UnityEngine.Object.DestroyImmediate(metadata);
            }
        }
    }
}
