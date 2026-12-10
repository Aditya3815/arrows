using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Android;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Arrows.GameEditor
{
    /// <summary>
    /// M2 build: ARM64 IL2CPP Development APK at Builds/Arrows-M2.apk (menu Arrows > M2 > Build Development APK, or batch
    /// <c>-executeMethod Arrows.GameEditor.M2Build.BuildApk</c>). Also adds the VIBRATE permission to the generated manifest, because the
    /// haptics go through AndroidJavaObject and Unity's own scan would not see them. Builds/PerfSpike.apk is never touched.
    /// </summary>
    public sealed class M2Build : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest)) { Debug.LogWarning("Arrows: no manifest at " + manifest + ", VIBRATE not added"); return; }
            var doc = XDocument.Load(manifest);
            XNamespace android = "http://schemas.android.com/apk/res/android";
            var root = doc.Root;
            foreach (var e in root.Elements("uses-permission")) if ((string)e.Attribute(android + "name") == "android.permission.VIBRATE") return;
            root.AddFirst(new XElement("uses-permission", new XAttribute(android + "name", "android.permission.VIBRATE")));
            doc.Save(manifest);
            Debug.Log("Arrows: VIBRATE permission added to " + manifest);
        }

        [MenuItem("Arrows/M2/Build Development APK")]
        public static void BuildApk()
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            EditorUserBuildSettings.buildAppBundle = false;

            var scenes = new List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            const string output = "Builds/Arrows-M2.apk";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(), locationPathName = output,
                target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.Development,
            });
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log("Arrows M2 build: " + report.summary.result + " -> " + report.summary.outputPath + " (" + report.summary.totalSize / (1024 * 1024) + " MB, " + report.summary.totalErrors + " errors)");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
