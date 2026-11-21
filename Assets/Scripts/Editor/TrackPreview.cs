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
        /// <summary>
        /// Viewpoints in the course frame (eye, look target: local x, y, z), derived from the course: behind the start, on
        /// the approach to the middle kicker, a high overview, and running into the finish arch.
        /// </summary>
        static (string name, Vector3 eye, Vector3 look)[] Views(CourseInfo c)
        {
            float lip = c.KickerLipsZ.Length > 0 ? c.KickerLipsZ[c.KickerLipsZ.Length / 2] : c.Length * 0.6f;
            return new[]
            {
                ("start", new Vector3(0f, 3.2f, -2f), new Vector3(0f, 0.5f, 25f)),
                ("kicker", new Vector3(-6f, 3.5f, lip - 45f), new Vector3(2f, 4f, lip + 15f)),
                ("aerial", new Vector3(-160f, 180f, c.Length * 0.35f), new Vector3(0f, 0f, c.Length * 0.6f)),
                ("finish", new Vector3(5f, 4f, c.Length - 70f), new Vector3(0f, 6f, c.Length)),
            };
        }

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
                foreach (var g in UnityEngine.Object.FindObjectsByType<CourseGround>(FindObjectsSortMode.None)) g.Build();
                foreach (var sc in UnityEngine.Object.FindObjectsByType<MountainScenery>(FindObjectsSortMode.None)) sc.Build();
                // Gates, rings and snowflakes are spawned per mode at runtime; show them all.
                foreach (var cc in UnityEngine.Object.FindObjectsByType<CourseContent>(FindObjectsSortMode.None)) cc.SpawnAllForPreview();

                var sheet = new Texture2D(width * 2, height * 2, TextureFormat.RGB24, false);
                var shot = new Texture2D(width, height, TextureFormat.RGB24, false);
                var views = Views(course);
                Place(cam, course, views[0]);
                RenderInto(cam, rt); // first frame can come out unlit while materials load
                for (int i = 0; i < views.Length; i++)
                {
                    Place(cam, course, views[i]);
                    RenderInto(cam, rt);
                    if (rt == null) { Debug.LogError("[PREVIEW] render texture destroyed during render"); break; }
                    RenderTexture.active = rt;
                    shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    sheet.ReadPixels(new Rect(0, 0, width, height), (i % 2) * width, (1 - i / 2) * height);
                    RenderTexture.active = null;
                    shot.Apply();
                    string file = Path.Combine(outDir, $"{sceneName}_{views[i].name}.png");
                    File.WriteAllBytes(file, shot.EncodeToPNG());
                }
                sheet.Apply();
                string sheetFile = Path.Combine(outDir, $"{sceneName}_sheet.png");
                File.WriteAllBytes(sheetFile, sheet.EncodeToPNG());
                Debug.Log($"[PREVIEW] {sceneName}: {string.Join(", ", views.Select(v => v.name))} (left-right, top-bottom) -> {sheetFile}");
                if (rt != null) rt.Release();
            }
            EditorSettings.asyncShaderCompilation = asyncShaders;
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Place(Camera cam, CourseInfo course, (string name, Vector3 eye, Vector3 look) v)
        {
            Vector3 eye = course.ToWorld(v.eye);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(course.ToWorld(v.look) - eye, Vector3.up));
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
