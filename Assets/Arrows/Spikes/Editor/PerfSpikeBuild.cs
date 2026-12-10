// THROWAWAY (plan Task 1), editor side of the perf spike. Delete with Assets/Arrows/Spikes.
// Why it exists: PerfSpike creates everything at runtime and finds the URP/Lit shader by name, so the shader would be
// stripped from a player build. This adds it to "Always Included Shaders" and applies the Android settings from the plan.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Arrows.Spikes
{
    public sealed class PerfSpikeBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            EnsureLitShaderIncluded();
        }

        [MenuItem("Arrows/Perf Spike/Apply Android Settings")]
        public static void ApplyAndroidSettings()
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.enableFrameTimingStats = true;   // lets the spike report CPU/GPU frame time
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            EditorUserBuildSettings.buildAppBundle = false;
            AssetDatabase.SaveAssets();
            Debug.Log("PerfSpike: Android settings applied (IL2CPP, ARM64, target API 36, frame timing stats on).");
        }

        [MenuItem("Arrows/Perf Spike/Build Development APK")]
        public static void BuildDevelopmentApk()
        {
            ApplyAndroidSettings();
            EnsureLitShaderIncluded();

            var scenes = new List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = "Builds/PerfSpike.apk",
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("PerfSpike build: " + report.summary.result + " -> " + report.summary.outputPath);
        }

        static void EnsureLitShaderIncluded()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { Debug.LogError("PerfSpike: URP/Lit shader not found"); return; }

            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0) { Debug.LogError("PerfSpike: GraphicsSettings.asset not loadable"); return; }

            var so = new SerializedObject(assets[0]);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;

            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("PerfSpike: added URP/Lit to Always Included Shaders.");
        }
    }
}
