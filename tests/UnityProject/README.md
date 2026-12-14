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
