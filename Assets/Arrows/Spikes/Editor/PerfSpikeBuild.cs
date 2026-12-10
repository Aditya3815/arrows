// THROWAWAY (plan Task 1), editor side of the perf spike. Delete with Assets/Arrows/Spikes.
// Why it exists: PerfSpike creates everything at runtime and finds the URP/Lit shader by name, so the shader would be
// stripped from a player build. This adds it to "Always Included Shaders" and applies the Android settings from the plan.
using System.Collections.Generic;
using System.IO;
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
        public static void ApplyAndroidSettings() => ApplyAndroidSettings(AndroidArchitecture.ARM64);

        static void ApplyAndroidSettings(AndroidArchitecture arch)
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = arch;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.enableFrameTimingStats = true;   // lets the spike report CPU/GPU frame time
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            EditorUserBuildSettings.buildAppBundle = false;
            AssetDatabase.SaveAssets();
            Debug.Log("PerfSpike: Android settings applied (IL2CPP, " + arch + ", target API 36, frame timing stats on).");
        }

        // Phone build: ARM64 only (plan constraint).
        [MenuItem("Arrows/Perf Spike/Build Development APK")]
        public static void BuildDevelopmentApk() => Build(AndroidArchitecture.ARM64, "Builds/PerfSpike.apk");

        // Emulator build: x86-64 only (the emulator image is x86_64). Frame times from it are NOT valid for the perf gate.
        [MenuItem("Arrows/Perf Spike/Build Emulator APK")]
        public static void BuildEmulatorApk() => Build(AndroidArchitecture.X86_64, "Builds/PerfSpike-x86_64.apk");

        static void Build(AndroidArchitecture arch, string outputPath)
        {
            ApplyAndroidSettings(arch);
            EnsureLitShaderIncluded();

            var scenes = new List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log("PerfSpike build (" + arch + "): " + report.summary.result + " -> " + report.summary.outputPath +
                      " (" + report.summary.totalSize / (1024 * 1024) + " MB, " + report.summary.totalErrors + " errors)");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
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
