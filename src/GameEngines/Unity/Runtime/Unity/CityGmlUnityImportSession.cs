#nullable enable

using System;
using System.Collections.Generic;
using Shion.CityGML.Core;
using UnityEngine;

namespace Shion.CityGML.Unity
{
    public enum CityGmlImportState
    {
        NotStarted,
        Running,
        Completed,
        Cancelled,
        Failed
    }

    public sealed class CityGmlUnityImportSession
    {
        private readonly IReadOnlyList<CityGmlBuildingFeature> buildings;
        private readonly float horizontalScale;
        private readonly CityGmlCoordinate origin;
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<string> warnings = new List<string>();
        private Material? material;

        public CityGmlUnityImportSession(
            IReadOnlyList<CityGmlBuildingFeature> buildings,
            float horizontalScale = CityGmlUnitySceneBuilder.DefaultHorizontalScale)
        {
            if (buildings == null)
            {
                throw new ArgumentNullException(nameof(buildings));
            }
            if (buildings.Count == 0)
            {
                throw new ArgumentException("At least one building is required.", nameof(buildings));
            }
            if (!CityGmlUnitySceneBuilder.IsFinitePositive(horizontalScale))
            {
                throw new ArgumentOutOfRangeException(nameof(horizontalScale), "Horizontal scale must be finite and positive.");
            }

            var first = buildings[0] ?? throw new ArgumentException("Buildings cannot contain null values.", nameof(buildings));
            for (var index = 1; index < buildings.Count; index++)
            {
                var building = buildings[index];
                if (building == null)
                {
                    throw new ArgumentException("Buildings cannot contain null values.", nameof(buildings));
                }
                if (building.Lod != first.Lod || building.SourceCrs != first.SourceCrs)
                {
                    throw new ArgumentException("All buildings must use the same LOD and source CRS.", nameof(buildings));
                }
            }

            this.buildings = buildings;
            this.horizontalScale = horizontalScale;
            origin = first.Geometry.Surfaces[0].ExteriorRing.Coordinates[0];
            Total = buildings.Count;
            State = CityGmlImportState.NotStarted;
        }

        public CityGmlImportState State { get; private set; }

        public int Completed { get; private set; }

        public int Total { get; }

        public float Progress
        {
            get { return Total == 0 ? 1f : Completed / (float)Total; }
        }

        public GameObject? Root { get; private set; }

        public Exception? Error { get; private set; }

        public IReadOnlyList<string> Warnings
        {
            get { return warnings; }
        }

        public void Start()
        {
            if (State != CityGmlImportState.NotStarted)
            {
                throw new InvalidOperationException("The import session has already started.");
            }

            try
            {
                Root = new GameObject("CityGML LOD " + buildings[0].Lod);
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader != null)
                {
                    warnings.Add("The URP Lit shader is not supported by Cluster; use a Built-in-compatible shader before export.");
                }
                shader = shader ?? Shader.Find("Standard");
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
                State = CityGmlImportState.Running;
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        public bool Advance()
        {
            if (State == CityGmlImportState.NotStarted)
            {
                throw new InvalidOperationException("The import session has not started.");
            }
            if (State != CityGmlImportState.Running)
            {
                return false;
            }

            try
            {
                var prepared = CityGmlUnitySceneBuilder.PrepareMesh(
                    buildings[Completed], origin, horizontalScale);
                meshes.Add(CityGmlUnitySceneBuilder.CreateBuildingObject(
                    Root!.transform, prepared, material!));
                Completed++;
                if (Completed == Total)
                {
                    State = CityGmlImportState.Completed;
                }
                return true;
            }
            catch (Exception exception)
            {
                Fail(exception);
                return false;
            }
        }

        public void Cancel()
        {
            if (State != CityGmlImportState.Running)
            {
                return;
            }
            State = CityGmlImportState.Cancelled;
            Cleanup();
        }

        private void Fail(Exception exception)
        {
            Error = exception;
            State = CityGmlImportState.Failed;
            Cleanup();
        }

        private void Cleanup()
        {
            if (Root != null)
            {
                UnityEngine.Object.DestroyImmediate(Root);
                Root = null;
            }
            for (var index = 0; index < meshes.Count; index++)
            {
                if (meshes[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(meshes[index]);
                }
            }
            meshes.Clear();
            if (material != null)
            {
                UnityEngine.Object.DestroyImmediate(material);
                material = null;
            }
        }
    }
}
