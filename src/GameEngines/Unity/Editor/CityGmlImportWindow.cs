#nullable enable

using System;
using System.IO;
using Shion.CityGML.Core;
using Shion.CityGML.Unity;
using UnityEditor;
using UnityEngine;

namespace Shion.CityGML.Editor
{
    public sealed class CityGmlImportWindow : EditorWindow
    {
        private string filePath = string.Empty;
        private CityGmlLod lod = CityGmlLod.Lod1;
        private bool useSourceRange;
        private double minOrdinate1;
        private double maxOrdinate1;
        private double minOrdinate2;
        private double maxOrdinate2;
        private string status = "Choose a local CityGML file and an LOD.";

        [MenuItem("Window/Shion/CityGML Preview")]
        public static void Open()
        {
            GetWindow<CityGmlImportWindow>("CityGML Preview");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("CityGML source", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                filePath = EditorGUILayout.TextField(filePath);
                if (GUILayout.Button("Browse", GUILayout.Width(70)))
                {
                    var selected = EditorUtility.OpenFilePanel("Choose CityGML", Application.dataPath, "gml");
                    if (!string.IsNullOrEmpty(selected))
                    {
                        filePath = selected;
                    }
                }
            }
            lod = (CityGmlLod)EditorGUILayout.EnumPopup("LOD", lod);
            useSourceRange = EditorGUILayout.Toggle("Use source-coordinate range", useSourceRange);
            if (useSourceRange)
            {
                EditorGUILayout.HelpBox(
                    "Inclusive bounds in the file's source ordinate order. No CRS conversion or geometry clipping is performed.",
                    MessageType.None);
                minOrdinate1 = EditorGUILayout.DoubleField("Min ordinate 1", minOrdinate1);
                maxOrdinate1 = EditorGUILayout.DoubleField("Max ordinate 1", maxOrdinate1);
                minOrdinate2 = EditorGUILayout.DoubleField("Min ordinate 2", minOrdinate2);
                maxOrdinate2 = EditorGUILayout.DoubleField("Max ordinate 2", maxOrdinate2);
            }
            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(filePath)))
            {
                if (GUILayout.Button("Import into Scene"))
                {
                    Import();
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(status, MessageType.Info);
            EditorGUILayout.HelpBox(
                "Coordinates are moved to a local origin and horizontally scaled for display. "
                + "No CRS reprojection is performed.",
                MessageType.None);
        }

        private void Import()
        {
            try
            {
                CityGmlSourceBounds? range = useSourceRange
                    ? new CityGmlSourceBounds(minOrdinate1, maxOrdinate1, minOrdinate2, maxOrdinate2)
                    : null;
                var root = CityGmlUnitySceneBuilder.Import(Path.GetFullPath(filePath), lod, range);
                Undo.RegisterCreatedObjectUndo(root, "Import CityGML");
                Selection.activeGameObject = root;
                status = "Imported " + root.transform.childCount + " buildings from " + Path.GetFileName(filePath) + ".";
            }
            catch (Exception exception)
            {
                status = exception.GetType().Name + ": " + exception.Message;
                Debug.LogError("CityGML import failed: " + exception);
                EditorUtility.DisplayDialog("CityGML import failed", exception.Message, "OK");
            }
        }
    }
}
