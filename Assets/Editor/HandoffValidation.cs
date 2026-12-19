using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HandoffValidation
{
    [Serializable] public class Report
    {
        public string version;
        public string[] scenes, dependencies, assets, missingScripts, missingReferences;
    }
    public static void Audit()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var errors = new System.Collections.Generic.List<string>();
        var refs = new System.Collections.Generic.List<string>();
        foreach (var path in scenes)
        {
            if (!File.Exists(path)) throw new Exception("Missing scene: " + path);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject) > 0)
                        errors.Add(path + ":" + tr.name);
                    foreach (var c in tr.GetComponents<Component>())
                    {
                        if (c == null) continue;
                        var so = new SerializedObject(c); var p = so.GetIterator();
                        while (p.Next(true))
                            if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == null && !p.objectReferenceEntityIdValue.Equals(default(UnityEngine.EntityId)))
                                refs.Add(path + ":" + tr.name + ":" + p.propertyPath);
                    }
                }
        }
        var resources = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") && p.Contains("/Resources/") && !AssetDatabase.IsValidFolder(p));
        var roots = scenes.Concat(resources).Concat(new[] {"Assets/Settings/UniversalRP.asset", "Assets/Settings/DefaultVolumeProfile.asset", "Assets/Settings/UniversalRenderPipelineGlobalSettings.asset"}).Where(File.Exists).ToArray();
        var report = new Report { version = Application.unityVersion, scenes = scenes,
            dependencies = AssetDatabase.GetDependencies(roots, true), assets = AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/") && !AssetDatabase.IsValidFolder(p)).ToArray(),
            missingScripts = errors.ToArray(), missingReferences = refs.ToArray() };
        Directory.CreateDirectory("Builds/Handoff");
        File.WriteAllText("Builds/Handoff/DependencyAudit.json", JsonUtility.ToJson(report, true));
        EditorSceneManager.OpenScene(scenes[0], OpenSceneMode.Single);
        if (errors.Count + refs.Count > 0) throw new Exception("Scene validation failed: " + errors.Count + " scripts, " + refs.Count + " references");
        Debug.Log("HANDOFF_AUDIT_OK " + report.dependencies.Length + " dependencies");
    }
    public static void BuildAndroid()
    {
        Audit();
        var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
            locationPathName = "Builds/Handoff/TankArtillery_Handoff.apk", target = BuildTarget.Android,
            options = BuildOptions.Development });
        File.WriteAllText("Builds/Handoff/AndroidBuild.txt", result.summary.result + "\nErrors: " + result.summary.totalErrors + "\nWarnings: " + result.summary.totalWarnings + "\nBytes: " + result.summary.totalSize);
        if (result.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new Exception("Android build failed");
    }
}
