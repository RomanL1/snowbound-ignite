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
    ///   Unity -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.BuildScript.BuildLinux
    ///   Unity -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.BuildScript.BuildWindows
    /// Add -releaseBuild to drop the Development options (for builds attached to a GitHub release).
    /// </summary>
    public static class BuildScript
    {
        const string MacOutPath = "Builds/macOS/SnowboundIgnite.app";
        const string LinuxOutPath = "Builds/Linux/SnowboundIgnite.x86_64";
        const string WindowsOutPath = "Builds/Windows/SnowboundIgnite.exe";

        public static void SetupAndBuildScene()
        {
            ProjectSetup.Apply();
            GreyboxBuilder.Build();
        }

        [MenuItem("Snowbound/Build macOS Player")]
        public static void BuildMac() => Build(BuildTarget.StandaloneOSX, MacOutPath);

        [MenuItem("Snowbound/Build Linux Player")]
        public static void BuildLinux() => Build(BuildTarget.StandaloneLinux64, LinuxOutPath);

        [MenuItem("Snowbound/Build Windows Player")]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, WindowsOutPath);

        static void Build(BuildTarget target, string outPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var options = new BuildPlayerOptions
            {
                scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, sc => sc.enabled), sc => sc.path),
                locationPathName = outPath,
                target = target,
                options = IsReleaseBuild() ? BuildOptions.None : BuildOptions.Development,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[Snowbound] Build {s.result}: {s.outputPath} errors={s.totalErrors} warnings={s.totalWarnings} size={s.totalSize / (1024 * 1024)}MB time={s.totalTime}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        static bool IsReleaseBuild() => Array.IndexOf(Environment.GetCommandLineArgs(), "-releaseBuild") >= 0;
    }
}
