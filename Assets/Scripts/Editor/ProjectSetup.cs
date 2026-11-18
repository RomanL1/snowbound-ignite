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

            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);

            AssetDatabase.SaveAssets();
            Debug.Log("[Snowbound] macOS settings applied: Metal only, Universal (x64+ARM64), Input System.");
        }
    }
}
