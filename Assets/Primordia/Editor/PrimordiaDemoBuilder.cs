using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Primordia.Editor
{
    public static class PrimordiaDemoBuilder
    {
        public const string OutputDirectory = "Builds/Primordia_Demo";
        public const string OutputExePath = "Builds/Primordia_Demo/Primordia_Demo.exe";

        [MenuItem("PRIMORDIA/Compilar Demo Windows x64 (Release)")]
        public static string BuildWindowsDemoRelease()
        {
            PrimordiaSceneBuilder.RebuildAll();

            if (Directory.Exists(OutputDirectory))
                Directory.Delete(OutputDirectory, true);
            Directory.CreateDirectory(OutputDirectory);

            PlayerSettings.productName = "PRIMORDIA: Macro-Genesis (Demo)";
            PlayerSettings.companyName = "Yayosil";
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);

            string[] scenes = { "Assets/Scenes/SampleScene.unity" };
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded || summary.totalErrors > 0)
            {
                throw new Exception($"[PRIMORDIA] Demo build failed: result={summary.result}, errors={summary.totalErrors}");
            }

            // Limpiar carpetas auxiliares de Unity que no deben enviarse a testers
            foreach (string dir in Directory.GetDirectories(OutputDirectory))
            {
                string name = Path.GetFileName(dir);
                if (name.EndsWith("_BackUpThisFolder_ButDontShipItWithYourGame", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith("_BurstDebugInformation_DoNotShip", StringComparison.OrdinalIgnoreCase))
                {
                    Directory.Delete(dir, true);
                }
            }

            AssetDatabase.SaveAssets();
            long exeBytes = File.Exists(OutputExePath) ? new FileInfo(OutputExePath).Length : 0;
            string resultMsg = $"BuildResult={summary.result}, Errors={summary.totalErrors}, Warnings={summary.totalWarnings}, ExeBytes={exeBytes}, Path={Path.GetFullPath(OutputExePath)}";
            Debug.Log($"[PRIMORDIA] Demo Release compilada: {resultMsg}");
            return resultMsg;
        }
    }
}
