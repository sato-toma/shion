# Unity package test project

Open this directory in Unity Hub with Unity Editor `6000.2.6f2`. The project resolves the local package from `src/GameEngines/Unity`.

To run the EditMode test from the repository root in PowerShell:

```powershell
$project = (Resolve-Path "tests\UnityProject").Path
& "<Unity Editor install path>\Editor\Unity.exe" -batchmode -nographics -projectPath $project -runTests -testPlatform EditMode -testResults (Join-Path $project "TestResults.xml") -logFile (Join-Path $project "Unity.log")
```

The tests cover the Core and Reader APIs, including the Core assembly's
independence from UnityEngine. To include the local CityGML fixture tests,
follow the fixture setup in `test-data/README.md` and set
`SHION_CITYGML_FIXTURE` in the same PowerShell session before running Unity.

## Preview a CityGML file

1. Open **Window > Shion > CityGML Preview** in Unity.
2. Choose a local `.gml` file and select LOD0 or LOD1.
3. Select **Import into Scene**.

The importer creates one GameObject per building. Select a building and inspect
its `CityGmlBuildingMetadata` component for the source ID, CRS, LOD, height,
usage, and construction year. The scene import shows all buildings in the
chosen file because spatial selection is a later feature.

Coordinates are moved near the scene origin for display. Horizontal source
ordinates use a visual scale of 100,000, while height is kept in its source
units. This is a display mapping, not a CRS transformation. Interior rings,
degenerate polygons, mixed CRS/LOD sets, and other unsupported geometry stop the
whole import with an error. No partial objects are left in the scene.

The Editor import creates one building per UI update. A progress bar shows
completed and total buildings and can cancel the operation. Cancellation or a
building failure removes the generated root, meshes, and material instead of
leaving a partial import that looks complete.

## Export Cluster-compatible assets

After a successful import, the Preview window also saves a persistent prefab,
one persistent mesh per building, and one Built-in Standard material under
**Asset export folder**. The default is `Assets/Generated/CityGML`. Existing
folders are not overwritten; a numeric suffix is selected.

The output is intended to be copied with its `.meta` files into a Cluster
Creator Kit 3.4.0 project that uses the Built-in Render Pipeline. Future URP
support needs a separate material mapping; no URP/HDRP package is required.
Shion-specific MonoBehaviour metadata is removed from the portable prefab to
avoid missing-script references when the Shion package is not installed in the
Cluster project. Building names still contain the source feature IDs.
Texture compression is not performed by this export. When texture assets are
added later, source images and their Unity importer settings are the portable
input, while Unity's target-specific build settings produce compressed output.

For command-line export:

```powershell
$env:SHION_CITYGML_FIXTURE = (Resolve-Path ".local\test-data\citygml\50352795_bldg_6697_op.gml").Path
$env:SHION_CITYGML_EXPORT_FOLDER = "Assets/Generated/ClusterValidation"
$env:SHION_CITYGML_LOD = "Lod1"
$env:SHION_CITYGML_BUILDING_LIMIT = "1"
& "<Unity Editor install path>\Editor\Unity.exe" -batchmode -nographics `
  -projectPath (Resolve-Path "tests\UnityProject") `
  -executeMethod Shion.CityGML.Unity.CityGmlClusterExportCommand.ExportFixture
```

Before using the copied prefab in Cluster, verify:

1. `GraphicsSettings.m_CustomRenderPipeline` is unset and the project uses
   Built-in Standard materials.
2. The prefab's MeshFilter and MeshRenderer references point to copied project
   assets, not scene-only objects.
3. The CCK VenueValidator and the Cluster scenegraph/WorldUploadValidator pass
   after the prefab is added to a scene with SpawnPoint and DespawnHeight.
4. Build each intended Cluster target separately. Do not report untested OS or
   graphics targets as supported.

The committed validation scene is
`Assets/CityGMLClusterValidation/ShionClusterValidation.unity`. It contains one
fixture building as LOD0 and the same building as LOD1 with persistent Mesh,
Material, and Prefab references. The portable Prefabs do not contain
Shion-specific MonoBehaviour components, so the Cluster project does not need
to install the Shion package to load the scene.

The test project also installs Cluster Creator Kit `3.4.0` and keeps the
scene's Cluster-specific setup:

- Linear color space and the Built-in Render Pipeline.
- One Entrance `SpawnPoint`.
- One `DespawnHeight`.
- A walkable floor with a MeshCollider.
- Directional lighting.
- The validation scene registered in Build Settings.
- CCK collision layers and scripting defines.

To recreate and validate that setup after changing the scene:

```powershell
& "<Unity Editor install path>\Editor\Unity.exe" -batchmode -nographics `
  -projectPath (Resolve-Path "tests\UnityProject") `
  -executeMethod ConfigureClusterValidationScene.Configure
```

The command opens the validation scene, applies missing Cluster components,
saves the scene, updates Build Settings, and runs CCK `VenueValidator`.

To select a subset, turn on **Use source-coordinate range** and enter inclusive
minimum/maximum values for source ordinates 1 and 2. Whole buildings are
included when their selected-LOD bounds intersect the range. The coordinates
are not reprojected, and geometry is not clipped.
