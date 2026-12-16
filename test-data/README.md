# CityGML test fixture

A fixture is a sample file used for testing. This file is not stored in Git.
To download it, run this command from the repository root in Windows PowerShell:

```powershell
.\scripts\fetch-citygml-fixture.ps1
```

On Linux or macOS, use PowerShell 7:

```powershell
pwsh -File scripts/fetch-citygml-fixture.ps1
```

The script checks the file and saves it in `.local/test-data/citygml/`.
The script also records where the file comes from, its terms of use, the
required credit, and whether the file was changed.

## About the sample

- The file covers one area of about 1 km and is about 640 KB.
- It uses UTF-8 and CityGML 2.0. Its root XML element is `core:CityModel`.
- It has 91 `bldg:Building` elements. Each building has a `gml:id`.
- Each building has an LOD0 footprint and an LOD1 solid shape.
- Each building has `measuredHeight`, `usage`, and `yearOfConstruction` fields.
- The source coordinate reference system (CRS) is EPSG:6697.

This sample can test the download, XML reading, building IDs, and basic shape
selection. It is too small to measure import performance for a large city.

## What the Reader does

- Reads buildings from this CityGML 2.0 sample.
- Keeps each building's ID, height, usage, construction year, and source CRS.
- Requires a choice of LOD0 or LOD1. If that LOD is missing, it reports an error.
- Keeps the original coordinates without changing them.
- Does not support other feature types, other CityGML versions, or CRS conversion.

## How to use the Reader

Open the file as a stream and choose a `CityGmlLod`. Close the stream after
reading it:

```csharp
using System.IO;
using Shion.CityGML.Core;
using Shion.CityGML.Reader;

using (var stream = File.OpenRead(path))
{
    var buildings = new CityGmlBuildingReader().Read(stream, CityGmlLod.Lod1);
}
```

The Reader keeps the CRS identifier and coordinate order from the file. It
does not convert the coordinates for Unity. It loads the whole XML file before
returning the results.

For a local Unity preview, open **Window > Shion > CityGML Preview**, choose
the downloaded `.gml` file and an LOD, and select **Import into Scene**. The
preview changes only the display position and scale; it does not reproject the
CRS. Each generated building has a `CityGmlBuildingMetadata` component with the
source feature data.

## Select a source-coordinate range

The preview window can import only buildings whose selected-LOD 2D bounds
intersect an axis-aligned range. Turn on **Use source-coordinate range** and
enter minimum/maximum values for ordinate 1 and ordinate 2 in the file's source
coordinate order.

The range uses the original CRS values. It does not convert coordinates or
infer axis names such as latitude and longitude. The minimum and maximum
values are included. A building is selected as a whole when its bounds touch
or overlap the range; its geometry is not clipped. The Reader still scans the
complete CityGML file.

If no building matches, the import fails and creates no scene objects. The
result preserves each selected building's source ID and attributes. Future
work may add map, 3D-volume, polygon, and semantic selection.

The Editor import creates one building per UI update and reports completed and
total buildings. The cancel button or closing the import window rolls back the
generated root, meshes, and material. A building conversion failure also
removes every object created during that attempt. XML parsing still reads the
whole file before progress begins.

## Reader limits

The Reader supports a CityGML 2.0 `CityModel` with building members and one
`gml:boundedBy/gml:Envelope` that gives the source CRS. It uses that CRS as
the default for the shapes.

- LOD0 must use `MultiSurface`. LOD1 must use a `Solid` with an exterior
  `CompositeSurface`.
- Each surface must contain an inline polygon. Its rings must use
  three-dimensional `posList` coordinates.
- Different CRS or dimension values, XLinks, other shape types, and other city
  object types are not supported.
- Only the chosen LOD is read. The Reader keeps the required ID, usage,
  construction year, and height with its unit. It ignores other building
  properties.
- DTDs and external entities are not allowed.

Invalid or unsupported input causes an error; the Reader does not return
partial results. If the chosen LOD is missing, it throws an
`UnsupportedCityGmlLodException`.

## Test with the sample

The sample tests are skipped unless the checked file exists and you give its
path. First run the download script, then run:

```powershell
$env:SHION_CITYGML_FIXTURE = (Resolve-Path ".local\test-data\citygml\50352795_bldg_6697_op.gml").Path
dotnet test tests\Core.Tests\Shion.CityGML.Core.Tests.csproj --configuration Release
```

To run the Unity EditMode tests, set the same environment variable before
starting Unity. See the [Unity test instructions](../tests/UnityProject/README.md).
CI does not download the sample. It runs separate Reader API tests with small
test inputs.

## Future import needs

- Choose an area and a feature type.
- Choose an available LOD and keep the original feature ID.
- Keep feature IDs and attributes separate from render-mesh batching.
- Measure import performance with a larger, more representative dataset.
