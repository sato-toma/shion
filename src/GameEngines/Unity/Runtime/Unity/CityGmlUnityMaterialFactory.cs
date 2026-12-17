#nullable enable

using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shion.CityGML.Unity
{
    public static class CityGmlUnityMaterialFactory
    {
        public const string BuiltInStandardShader = "Standard";
        public const string UrpLitShader = "Universal Render Pipeline/Lit";

        public static Material CreatePreviewMaterial()
        {
            var shaderName = GraphicsSettings.currentRenderPipeline == null
                ? BuiltInStandardShader
                : UrpLitShader;
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException(
                    "The active render pipeline shader is not available: " + shaderName + ".");
            }
            return CreateMaterial(shader, "CityGML Preview");
        }

        public static Material CreateClusterMaterial()
        {
            var shader = Shader.Find(BuiltInStandardShader);
            if (shader == null)
            {
                throw new InvalidOperationException(
                    "The Built-in Standard shader is not available. Cluster-compatible export requires the Built-in Render Pipeline.");
            }
            return CreateMaterial(shader, "CityGML Cluster Preview");
        }

        private static Material CreateMaterial(Shader shader, string name)
        {
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_Cull"))
            {
                material.SetFloat("_Cull", 0f);
            }
            material.doubleSidedGI = true;
            return material;
        }
    }
}
