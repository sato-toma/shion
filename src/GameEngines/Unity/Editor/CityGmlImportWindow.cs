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
        private string assetExportFolder = "Assets/Generated/CityGML";
        private string status = "Choose a local CityGML file and an LOD.";
        private CityGmlUnityImportSession? importSession;

        [MenuItem("Window/Shion/CityGML Preview")]
        public static void Open()
        {
            GetWindow<CityGmlImportWindow>("CityGML Preview");
        }

        private void OnDisable()
        {
            EditorApplication.delayCall -= ContinueImport;
            EditorUtility.ClearProgressBar();
            if (importSession != null)
            {
                importSession.Cancel();
                importSession = null;
            }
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
            assetExportFolder = EditorGUILayout.TextField("Asset export folder", assetExportFolder);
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
                using (new EditorGUI.DisabledScope(importSession != null))
                {
                    if (GUILayout.Button("Import into Scene"))
                    {
                        Import();
                    }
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
                importSession = CityGmlUnitySceneBuilder.CreateImportSession(Path.GetFullPath(filePath), lod, range);
                importSession.Start();
                if (importSession.State == CityGmlImportState.Failed)
                {
                    FinishImport();
                    return;
                }
                Undo.RegisterCreatedObjectUndo(importSession.Root!, "Import CityGML");
                EditorApplication.delayCall += ContinueImport;
            }
            catch (Exception exception)
            {
                status = exception.GetType().Name + ": " + exception.Message;
                Debug.LogError("CityGML import failed: " + exception);
                EditorUtility.DisplayDialog("CityGML import failed", exception.Message, "OK");
            }
        }

        private void ContinueImport()
        {
            var session = importSession;
            if (session == null)
            {
                return;
            }

            var cancelled = EditorUtility.DisplayCancelableProgressBar(
                "CityGML import",
                "Created " + session.Completed + " of " + session.Total + " buildings",
                session.Progress);
            if (cancelled)
            {
                session.Cancel();
            }
            else
            {
                session.Advance();
            }

            if (session.State == CityGmlImportState.Running)
            {
                EditorApplication.delayCall += ContinueImport;
                Repaint();
                return;
            }
            FinishImport();
        }

        private void FinishImport()
        {
            var session = importSession!;
            EditorUtility.ClearProgressBar();
            EditorApplication.delayCall -= ContinueImport;
            importSession = null;
            switch (session.State)
            {
                case CityGmlImportState.Completed:
                    Selection.activeGameObject = session.Root;
                    status = "Imported " + session.Completed + " buildings from " + Path.GetFileName(filePath) + ".";
                    try
                    {
                        var exported = CityGmlClusterAssetExporter.Export(session.Root!, assetExportFolder);
                        status += " Assets saved to " + exported.Folder + " (" + exported.MeshCount + " meshes).";
                    }
                    catch (Exception exception)
                    {
                        status += " Asset export failed: " + exception.Message;
                        Debug.LogError("CityGML asset export failed: " + exception);
                        EditorUtility.DisplayDialog("CityGML asset export failed", exception.Message, "OK");
                    }
                    if (session.Warnings.Count > 0)
                    {
                        status += " Warning: " + string.Join(" ", session.Warnings);
                    }
                    break;
                case CityGmlImportState.Cancelled:
                    status = "Import cancelled. No partial CityGML scene objects were kept.";
                    break;
                case CityGmlImportState.Failed:
                    status = "Import failed: " + session.Error?.Message;
                    Debug.LogError("CityGML import failed: " + session.Error);
                    EditorUtility.DisplayDialog("CityGML import failed", session.Error?.Message ?? "Unknown error.", "OK");
                    break;
            }
            Repaint();
        }
    }
}
