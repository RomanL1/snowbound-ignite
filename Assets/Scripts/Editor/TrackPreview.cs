using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowbound.EditorTools
{
    /// <summary>
    /// Renders track scenes from fixed viewpoints so art passes can be checked without a window. Needs a GPU, so run
    /// batchmode WITHOUT -nographics:
    ///   Unity -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.TrackPreview.Render -logFile preview.log
    /// Optional: -scenes "Greybox_Mountain,Greybox_Ridge" (default: every track scene in the build), -out Builds/Preview/Tracks,
    /// -width 960. Writes one PNG per view plus &lt;Scene&gt;_sheet.png (2 x 2).
    /// </summary>
    public static class TrackPreview
    {
        /// <summary>Viewpoints in the course frame: camera position and look target (local x, y, z).</summary>
        static readonly (string name, Vector3 eye, Vector3 look)[] Views =
        {
            ("start", new Vector3(0f, 3.2f, -2f), new Vector3(0f, 0.5f, 25f)),      // rider-cam height behind the start
            ("kicker", new Vector3(-6f, 3.5f, 940f), new Vector3(2f, 4f, 1000f)),   // approaching the big mid-course kicker
            ("aerial", new Vector3(-70f, 70f, 600f), new Vector3(0f, 0f, 760f)),   // high side view, backdrop in frame
            ("finish", new Vector3(5f, 4f, 1465f), new Vector3(0f, 6f, 1530f)),    // running into the finish arch
        };

        [MenuItem("Snowbound/Render Track Preview")]
        public static void Render()
        {
            string outDir = Arg("-out") ?? "Builds/Preview/Tracks";
            int width = int.TryParse(Arg("-width"), out int w) ? w : 960;
            int height = width * 9 / 16;
            string[] scenes = Arg("-scenes")?.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray()
                ?? EditorBuildSettings.scenes.Select(s => Path.GetFileNameWithoutExtension(s.path)).Where(s => s != "FrontEnd").ToArray();
            Directory.CreateDirectory(outDir);
            bool asyncShaders = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = false;

            foreach (string sceneName in scenes)
            {
                EditorSceneManager.OpenScene($"Assets/Scenes/{sceneName}.unity", OpenSceneMode.Single);
                // Made after OpenScene, which unloads unreferenced assets.
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                var course = UnityEngine.Object.FindAnyObjectByType<CourseInfo>();
                var cam = Camera.main;
                if (course == null || cam == null) { Debug.LogError($"[PREVIEW] {sceneName}: no CourseInfo or main camera"); continue; }
                // The arcade camera would fight the placement; nothing ticks in edit mode, but keep it out of the way.
                foreach (var b in cam.GetComponents<MonoBehaviour>()) b.enabled = false;
                cam.aspect = (float)width / height;
                // Scenery is generated on load in play mode; build it here too (it is never saved).
                foreach (var sc in UnityEngine.Object.FindObjectsByType<MountainScenery>(FindObjectsSortMode.None)) sc.Build();
                // Gates, rings and snowflakes are spawned per mode at runtime; show them all.
                foreach (var cc in UnityEngine.Object.FindObjectsByType<CourseContent>(FindObjectsSortMode.None)) cc.SpawnAllForPreview();

                var sheet = new Texture2D(width * 2, height * 2, TextureFormat.RGB24, false);
                var shot = new Texture2D(width, height, TextureFormat.RGB24, false);
                Place(cam, course.transform, Views[0]);
                RenderInto(cam, rt); // first frame can come out unlit while materials load
                for (int i = 0; i < Views.Length; i++)
                {
                    Place(cam, course.transform, Views[i]);
                    RenderInto(cam, rt);
                    if (rt == null) { Debug.LogError("[PREVIEW] render texture destroyed during render"); break; }
                    RenderTexture.active = rt;
                    shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    sheet.ReadPixels(new Rect(0, 0, width, height), (i % 2) * width, (1 - i / 2) * height);
                    RenderTexture.active = null;
                    shot.Apply();
                    string file = Path.Combine(outDir, $"{sceneName}_{Views[i].name}.png");
                    File.WriteAllBytes(file, shot.EncodeToPNG());
                }
                sheet.Apply();
                string sheetFile = Path.Combine(outDir, $"{sceneName}_sheet.png");
                File.WriteAllBytes(sheetFile, sheet.EncodeToPNG());
                Debug.Log($"[PREVIEW] {sceneName}: {string.Join(", ", Views.Select(v => v.name))} (left-right, top-bottom) -> {sheetFile}");
                if (rt != null) rt.Release();
            }
            EditorSettings.asyncShaderCompilation = asyncShaders;
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Place(Camera cam, Transform course, (string name, Vector3 eye, Vector3 look) v)
        {
            Vector3 eye = course.TransformPoint(v.eye);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(course.TransformPoint(v.look) - eye, Vector3.up));
        }

        static void RenderInto(Camera cam, RenderTexture rt)
        {
            var req = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
