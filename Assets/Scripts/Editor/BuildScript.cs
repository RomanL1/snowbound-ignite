using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Snowbound.EditorTools
{
    /// <summary>
    /// Headless entry points:
    ///   Unity -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.BuildScript.SetupAndBuildScene
    ///   Unity -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.BuildScript.BuildMac
    /// </summary>
    public static class BuildScript
    {
        const string OutPath = "Builds/macOS/SnowboundIgnite.app";

        public static void SetupAndBuildScene()
        {
            ProjectSetup.Apply();
            GreyboxBuilder.Build();
        }

        [MenuItem("Snowbound/Build macOS Player")]
        public static void BuildMac()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
            var options = new BuildPlayerOptions
            {
                scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, sc => sc.enabled), sc => sc.path),
                locationPathName = OutPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[Snowbound] Build {s.result}: {s.outputPath} errors={s.totalErrors} warnings={s.totalWarnings} size={s.totalSize / (1024 * 1024)}MB time={s.totalTime}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
