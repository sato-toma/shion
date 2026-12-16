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

To select a subset, turn on **Use source-coordinate range** and enter inclusive
minimum/maximum values for source ordinates 1 and 2. Whole buildings are
included when their selected-LOD bounds intersect the range. The coordinates
are not reprojected, and geometry is not clipped.
