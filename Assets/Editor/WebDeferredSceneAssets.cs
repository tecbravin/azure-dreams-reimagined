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
            "_creaturePrefab", "_creatureDefinition", "_kewnePrefab", "_kewneDefinition",
            "_pulunpaPrefab", "_noisePrefab", "_trollPrefab", "_baloonPrefab", "_flamePrefab", "_cyclonePrefab",
            "_kohStatusFaces", "_kewneMenuPortrait", "_kewneStatusSheet", "_monsterMechanics"
        };
        private static readonly string[] DroppedFields = { "_elevatorSheet", "_prologueAngel" };
        private static readonly Regex FieldReference = new(
            @"(?m)^  (?<field>\w+): \{fileID: -?\d+, guid: (?<guid>[a-f0-9]{32}), type: \d+\}");

        internal static string Key(string path) => "DeferredScene/" + AssetDatabase.AssetPathToGUID(path);

        internal static IEnumerable<string> CollectPaths()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string scene in EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path))
                foreach (Match reference in FieldReference.Matches(File.ReadAllText(scene)))
                {
                    if (!DeferredFields.Contains(reference.Groups["field"].Value)) continue;
                    string path = AssetDatabase.GUIDToAssetPath(reference.Groups["guid"].Value);
                    if (!string.IsNullOrEmpty(path) && seen.Add(path)) yield return path;
                }
        }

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
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
        }
    }
}
