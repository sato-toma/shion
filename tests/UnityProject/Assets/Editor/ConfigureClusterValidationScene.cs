using ClusterVR.CreatorKit.Editor.Validator;
using ClusterVR.CreatorKit.World.Implements.DespawnHeights;
using ClusterVR.CreatorKit.World.Implements.SpawnPoints;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ConfigureClusterValidationScene
{
    private const string ScenePath =
        "Assets/CityGMLClusterValidation/ShionClusterValidation.unity";

    public static void Configure()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var settings = GetOrCreateRoot("CCK World Settings");
            var spawnPoints = GetOrCreateChild(settings.transform, "SpawnPoints");
            var system = GetOrCreateChild(settings.transform, "System");

            var spawn = GetOrCreateChild(spawnPoints.transform, "SpawnPointEntrance");
            spawn.transform.localPosition = new Vector3(0f, 0.5f, 12f);
            spawn.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            if (spawn.GetComponent<SpawnPoint>() == null)
            {
                spawn.AddComponent<SpawnPoint>();
            }

            var despawn = GetOrCreateChild(system.transform, "DespawnHeight");
            despawn.transform.position = Vector3.up * -10f;
            if (despawn.GetComponent<DespawnHeight>() == null)
            {
                despawn.AddComponent<DespawnHeight>();
            }

            var environment = GetOrCreateRoot("Environment");
            var light = GetOrCreateChild(environment.transform, "Directional Light");
            light.transform.position = new Vector3(0f, 30f, 0f);
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var lightComponent = light.GetComponent<Light>();
            if (lightComponent == null)
            {
                lightComponent = light.AddComponent<Light>();
            }
            lightComponent.type = LightType.Directional;
            lightComponent.shadows = LightShadows.Soft;

            var floor = GetOrCreateChild(environment.transform, "Walkable Floor");
            var floorFilter = floor.GetComponent<MeshFilter>();
            if (floorFilter == null)
            {
                var primitive = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floorFilter = floor.AddComponent<MeshFilter>();
                floorFilter.sharedMesh = primitive.GetComponent<MeshFilter>().sharedMesh;
                var floorRenderer = floor.AddComponent<MeshRenderer>();
                floorRenderer.sharedMaterial = primitive.GetComponent<MeshRenderer>().sharedMaterial;
                if (floor.GetComponent<MeshCollider>() == null)
                {
                    floor.AddComponent<MeshCollider>().sharedMesh = floorFilter.sharedMesh;
                }
                Object.DestroyImmediate(primitive);
            }
            floor.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            floor.transform.localScale = new Vector3(6f, 1f, 6f);

            EditorSceneManager.SaveScene(scene);
            RegisterScene(ScenePath);

            if (!VenueValidator.ValidateVenue(false, out var error, out var invalidObjects))
            {
                throw new System.InvalidOperationException(
                    "VenueValidator failed: " + error + " (" + invalidObjects?.Length + " invalid objects)");
            }

            Debug.Log("Configured and validated Cluster scene: " + ScenePath);
            EditorApplication.Exit(0);
        }
        catch (System.Exception exception)
        {
            Debug.LogError("Cluster scene setup failed: " + exception);
            EditorApplication.Exit(1);
        }
    }

    private static GameObject GetOrCreateRoot(string name)
    {
        var current = GameObject.Find(name);
        if (current != null)
        {
            return current;
        }
        return new GameObject(name);
    }

    private static GameObject GetOrCreateChild(Transform parent, string name)
    {
        var child = parent.Find(name);
        if (child != null)
        {
            return child.gameObject;
        }
        var created = new GameObject(name);
        created.transform.SetParent(parent, false);
        return created;
    }

    private static void RegisterScene(string path)
    {
        var scenes = EditorBuildSettings.scenes;
        foreach (var scene in scenes)
        {
            if (scene.path == path)
            {
                scene.enabled = true;
                EditorBuildSettings.scenes = scenes;
                return;
            }
        }
        ArrayUtility.Add(
            ref scenes,
            new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes;
    }
}
