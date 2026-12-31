using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AzureDreamsReimagined.Editor
{
    internal sealed class WebDeferredSceneAssets : IProcessSceneWithReport
    {
        private static readonly string[] DeferredFields =
        {
            "_creaturePrefab", "_creatureDefinition",
            "_pulunpaPrefab", "_noisePrefab", "_trollPrefab", "_baloonPrefab", "_flamePrefab", "_cyclonePrefab",
            "_floorTwoGhosh", "_kohStatusFaces", "_kewneMenuPortrait", "_kewneStatusSheet", "_monsterMechanics"
        };
        private static readonly string[] DroppedFields = { "_elevatorSheet" };
        private static readonly Regex FieldReference = new(
            @"(?m)^  (?<field>\w+): \{fileID: -?\d+, guid: (?<guid>[a-f0-9]{32}), type: \d+\}");

        internal static string Key(string path) => "DeferredScene/" + AssetDatabase.AssetPathToGUID(path);

        internal static IEnumerable<string> CollectPaths()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string scene in WebDeferredPlayerBuild.PlayerScenes())
                foreach (Match reference in FieldReference.Matches(File.ReadAllText(scene)))
                {
                    if (!DeferredFields.Contains(reference.Groups["field"].Value)) continue;
                    string path = AssetDatabase.GUIDToAssetPath(reference.Groups["guid"].Value);
                    if (!string.IsNullOrEmpty(path) && seen.Add(path)) yield return path;
                }
        }

        // Pairs the town textures this scene carries in the player with their HD sheet.
        private static void WriteExteriorCopies(SerializedObject controller)
        {
            var catalog = AssetDatabase.LoadMainAssetAtPath(ExteriorCatalog) ?? FindStagedCatalog();
            if (!catalog) throw new BuildFailedException("Building exterior catalog not found.");
            var carried = new HashSet<string>(StringComparer.Ordinal);
            foreach (string field in new[] { "_retailTownModel", "_retailTownMaterials" })
            {
                var property = controller.FindProperty(field);
                for (int i = 0; i < (property.isArray ? property.arraySize : 1); i++)
                {
                    var value = (property.isArray ? property.GetArrayElementAtIndex(i) : property).objectReferenceValue;
                    if (value) carried.UnionWith(AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(value), true));
                }
            }
            var entries = new SerializedObject(catalog).FindProperty("_entries");
            var pairs = new List<(Texture2D native, string resource)>();
            for (int i = 0; i < entries.arraySize; i++)
            {
                var native = entries.GetArrayElementAtIndex(i).FindPropertyRelative("native").objectReferenceValue as Texture2D;
                string resource = entries.GetArrayElementAtIndex(i).FindPropertyRelative("resource").stringValue;
                if (native && !string.IsNullOrEmpty(resource) && carried.Contains(AssetDatabase.GetAssetPath(native))) pairs.Add((native, resource));
            }
            if (pairs.Count == 0 && carried.Count > 0) throw new BuildFailedException("The town has no texture of the exterior catalog.");
            var natives = controller.FindProperty("_webExteriorNatives");
            var resources = controller.FindProperty("_webExteriorResources");
            natives.arraySize = resources.arraySize = pairs.Count;
            for (int i = 0; i < pairs.Count; i++)
            {
                natives.GetArrayElementAtIndex(i).objectReferenceValue = pairs[i].native;
                resources.GetArrayElementAtIndex(i).stringValue = pairs[i].resource;
            }
            Debug.Log($"[WebGL build] {pairs.Count} town textures paired with their HD sheet.");
        }

        private const string ExteriorCatalog = "Assets/AzureDreams/Resources/Town/BuildingExteriors/Catalog.asset";

        // While the player is built the packed sources sit in the staging folder.
        private static UnityEngine.Object FindStagedCatalog() => string.IsNullOrEmpty(WebDeferredPlayerBuild.StagedRoot) ? null :
            AssetDatabase.LoadMainAssetAtPath(WebDeferredPlayerBuild.StagedRoot + "/Town/BuildingExteriors/Catalog.asset");

        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || !WebDeferredPlayerBuild.Active) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var controller in root.GetComponentsInChildren<TowerGameController>(true))
                {
                    var serialized = new SerializedObject(controller);
                    var keys = serialized.FindProperty("_webDeferredFieldKeys");
                    keys.ClearArray();
                    foreach (string field in DeferredFields)
                    {
                        var property = serialized.FindProperty(field);
                        if (property == null || !property.objectReferenceValue) continue;
                        string key = Key(AssetDatabase.GetAssetPath(property.objectReferenceValue));
                        keys.InsertArrayElementAtIndex(keys.arraySize);
                        keys.GetArrayElementAtIndex(keys.arraySize - 1).stringValue = field + "\t" + key;
                        property.objectReferenceValue = null;
                    }
                    foreach (string field in DroppedFields)
                    {
                        var property = serialized.FindProperty(field);
                        if (property != null) property.objectReferenceValue = null;
                    }
                    WriteExteriorCopies(serialized);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
        }
    }
}
