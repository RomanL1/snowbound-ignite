using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowbound.EditorTools
{
    /// <summary>macOS / Apple Silicon / Metal player configuration. Idempotent.</summary>
    public static class ProjectSetup
    {
        [MenuItem("Snowbound/Apply macOS Project Settings")]
        public static void Apply()
        {
            PlayerSettings.companyName = "Snowbound";
            PlayerSettings.productName = "SNOWBOUND IGNITE";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.snowbound.ignite");
            PlayerSettings.colorSpace = ColorSpace.Linear;

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneOSX, new[] { GraphicsDeviceType.Metal });

            // Universal binary: Apple Silicon + Intel.
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;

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

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);

            AssetDatabase.SaveAssets();
            Debug.Log("[Snowbound] macOS settings applied: Metal only, Universal (x64+ARM64), Input System.");
        }
    }
}
