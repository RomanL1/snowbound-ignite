using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowbound.EditorTools
{
    /// <summary>
    /// Player configuration: macOS (Metal, Universal) and Linux (Vulkan, OpenGL fallback).
    /// The active build target follows the editor's host OS. Idempotent.
    /// </summary>
    public static class ProjectSetup
    {
        [MenuItem("Snowbound/Apply Project Settings")]
        public static void Apply()
        {
            PlayerSettings.companyName = "Snowbound";
            PlayerSettings.productName = "SNOWBOUND IGNITE";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.snowbound.ignite");
            PlayerSettings.colorSpace = ColorSpace.Linear;

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneOSX, new[] { GraphicsDeviceType.Metal });

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64,
                new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLCore });

#if UNITY_EDITOR_OSX
            // Universal binary: Apple Silicon + Intel. The OSXStandalone API only exists where Mac build
            // support is installed, which a macOS editor always has.
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
#endif

            // Start windowed at a fixed size: no fullscreen-space transition or mode change on launch
            // (keeps the display pipeline quiet on high-refresh / VRR external monitors).
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;

            // vsync on for every quality level (FramePacing also enforces it at runtime).
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.vSyncCount = 1;
            }
            QualitySettings.SetQualityLevel(current, false);

            var hostTarget = Application.platform == RuntimePlatform.LinuxEditor
                ? BuildTarget.StandaloneLinux64
                : BuildTarget.StandaloneOSX;
            if (EditorUserBuildSettings.activeBuildTarget != hostTarget)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, hostTarget);

            AssetDatabase.SaveAssets();
            Debug.Log($"[Snowbound] Project settings applied: macOS Metal, Linux Vulkan/OpenGL, active target {hostTarget}.");
        }
    }
}
