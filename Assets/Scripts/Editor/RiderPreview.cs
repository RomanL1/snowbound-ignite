using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowbound.EditorTools
{
    /// <summary>
    /// Renders the rider prefab in every <see cref="RiderVisual"/> pose from four angles, so poses can be checked
    /// without a window. Needs a GPU, so run batchmode WITHOUT -nographics:
    ///   Unity -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.RiderPreview.Render -logFile preview.log
    /// Optional: -poses "Double Heelgrab,Melon" (substring match), -out Builds/Preview, -size 384,
    /// -rider Kaito, -outfit neon (team / neon / gold).
    /// Writes one PNG per pose (downhill | broadside | back three-quarter | high three-quarter) plus sheet.png with all rows.
    /// </summary>
    public static class RiderPreview
    {
        const string PrefabPath = "Assets/Prefabs/Rider.prefab";

        static readonly (string name, Vector2 orbit)[] Views =
        {
            ("downhill", new Vector2(0f, 8f)),
            ("broadside", new Vector2(90f, 8f)),
            ("back34", new Vector2(215f, 15f)),
            ("high34", new Vector2(45f, 40f)),
        };

        static IEnumerable<(string name, RiderVisual.PoseInput pose)> Poses()
        {
            RiderVisual.PoseInput Ground() => new RiderVisual.PoseInput { State = RiderState.Grounded };
            RiderVisual.PoseInput Air(string grab = null) => new RiderVisual.PoseInput { State = RiderState.Air, Grab = grab };

            yield return ("Idle", Ground());
            var crouch = Ground(); crouch.Charging = true; crouch.JumpCharge = 1f; yield return ("Crouch", crouch);
            var tuck = Ground(); tuck.Tuck = true; yield return ("Tuck", tuck);
            var carve = Ground(); carve.Lean = 1f; yield return ("Carve", carve);
            var brake = Ground(); brake.Brake = true; yield return ("Brake", brake);
            var shove = Ground(); shove.Shove = true; yield return ("Shove", shove);
            yield return ("Air", Air());
            foreach (var g in new[] { "Melon", "Indy", "Tailgrab", "Nosegrab", "Method", "Double Heelgrab" })
            {
                yield return (g, Air(g));
                yield return ($"Tweaked {g}", Air($"Tweaked {g}"));
            }
            var grind = new RiderVisual.PoseInput { State = RiderState.Grinding, Lean = 0.6f }; yield return ("Grind", grind);
            var nose = Ground(); nose.Press = 1f; yield return ("Nose Manual", nose);
            var tail = Ground(); tail.Press = -1f; yield return ("Tail Manual", tail);
            var uber = Air(); uber.Uber = true; uber.UberSpin = 120f; yield return ("Uber", uber);
            // D10.3: the uber timeline, for a held-board uber and a tossed-board one.
            foreach (var name in new[] { "Phoenix Flip", "Board Helicopter" })
                foreach (float t in new[] { 0.15f, 0.3f, 0.5f, 0.75f, 0.95f })
                {
                    var u = Air(); u.Uber = true; u.UberName = name; u.UberProgress = t;
                    yield return ($"Phase {name} {t:0.00}", u);
                }
            // D7.6: every roster uber gets its own row (and the signature IGNITE uber a bigger one).
            var game = GameData.Instance;
            if (game != null)
            {
                foreach (var def in game.Riders)
                {
                    if (def == null) continue;
                    if (def.UberNames != null)
                        foreach (var name in def.UberNames)
                        {
                            var u = Air(); u.Uber = true; u.UberName = name; u.UberProgress = 0.45f;
                            yield return ($"{def.Id}: {name}", u);
                        }
                    if (!string.IsNullOrEmpty(def.IgniteUberName))
                    {
                        var u = Air(); u.Uber = true; u.UberName = def.IgniteUberName; u.UberProgress = 0.45f; u.UberIgnite = true;
                        yield return ($"{def.Id}: {def.IgniteUberName} (IGNITE)", u);
                    }
                }
            }
            foreach (var (label, t) in new[] { ("Falling", 0.1f), ("Down", 0.4f), ("Sitting", 1f) })
                yield return ($"Wipeout {label}", new RiderVisual.PoseInput { State = RiderState.Wipeout, WipeoutProgress = t });
        }

        [MenuItem("Snowbound/Render Rider Pose Preview")]
        public static void Render()
        {
            string outDir = Arg("-out") ?? "Builds/Preview";
            int size = int.TryParse(Arg("-size"), out int s) ? s : 384;
            string[] filter = Arg("-poses")?.Split(',').Select(f => f.Trim()).Where(f => f.Length > 0).ToArray();
            var poses = Poses().Where(p => filter == null || filter.Any(f => p.name.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            Directory.CreateDirectory(outDir);
            // Async compile draws a flat placeholder for shaders not yet compiled, which spoils the first frames.
            bool asyncShaders = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = false;

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.7f);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var cam = new GameObject("PreviewCam").AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.78f, 0.84f, 0.9f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            // A plain copy, not a prefab instance: RiderVisual reparents parts to build its rig, which a linked
            // prefab instance refuses.
            var rider = UnityEngine.Object.Instantiate(prefab);
            var visual = rider.GetComponentInChildren<RiderVisual>(true);
            // The preview never runs Session.Cast: pick the outfit/rider colour here so the art can be checked.
            var game = GameData.Instance;
            string riderId = Arg("-rider");
            var def = game != null ? game.Rider(riderId) : null;
            if (def == null && game != null && game.Riders.Length > 0) def = game.Riders[0];
            var outfit = Outfits.Find(Arg("-outfit")) ?? Outfits.Default;
            RiderOutfit.Apply(rider.GetComponent<RivalSystem>(), def, outfit);
            // Trails and particles would only add noise to a still frame.
            foreach (var r in rider.GetComponentsInChildren<Renderer>(true))
                if (r is TrailRenderer || r is ParticleSystemRenderer || r is LineRenderer) r.enabled = false;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = Vector3.one * 3f;
            var groundMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.93f, 0.95f, 1f) };
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var row = new Texture2D(size * Views.Length, size, TextureFormat.RGB24, false);
            // Do not build one sheet taller than Unity's 8K texture limit: a roster of ~50 ubers would exceed it.
            const int SheetRows = 12;
            int sheetRows = Mathf.Min(SheetRows, poses.Count);
            var sheet = new Texture2D(size * Views.Length, size * sheetRows, TextureFormat.RGB24, false);
            int sheetIndex = 0;

            // The first frame comes out unlit grey (materials still loading), so throw one away.
            cam.transform.SetPositionAndRotation(new Vector3(0f, 1f, 10f), Quaternion.Euler(0f, 180f, 0f));
            RenderInto(cam, rt);

            for (int i = 0; i < poses.Count; i++)
            {
                var (name, pose) = poses[i];
                visual.SnapPose(pose);
                Bounds b = RiderBounds(rider);
                ground.transform.position = new Vector3(b.center.x, pose.State == RiderState.Air ? b.min.y - 0.6f : b.min.y - 0.01f, b.center.z);
                float extent = Mathf.Max(b.extents.x, b.extents.y, b.extents.z);
                cam.orthographicSize = extent * 1.25f;

                for (int v = 0; v < Views.Length; v++)
                {
                    Vector2 o = Views[v].orbit;
                    Quaternion rot = Quaternion.Euler(o.y, o.x + 180f, 0f); // yaw 0 looks at the rider's front (+Z)
                    cam.transform.SetPositionAndRotation(b.center - rot * Vector3.forward * 10f, rot);
                    RenderInto(cam, rt);
                    RenderTexture.active = rt;
                    row.ReadPixels(new Rect(0, 0, size, size), v * size, 0);
                    sheet.ReadPixels(new Rect(0, 0, size, size), v * size, (sheetRows - 1 - (i % SheetRows)) * size);
                    RenderTexture.active = null;
                }
                row.Apply();
                string file = Path.Combine(outDir, name.Replace(' ', '_') + ".png");
                File.WriteAllBytes(file, row.EncodeToPNG());
                Debug.Log($"[PREVIEW] {name} -> {file}");
                if ((i + 1) % SheetRows == 0 || i == poses.Count - 1)
                {
                    sheet.Apply();
                    int first = sheetIndex * SheetRows;
                    int count = Mathf.Min(SheetRows, poses.Count - first);
                    string sheetFile = Path.Combine(outDir, $"sheet_{sheetIndex + 1}.png");
                    File.WriteAllBytes(sheetFile, sheet.EncodeToPNG());
                    Debug.Log($"[PREVIEW] sheet {sheetIndex + 1} rows: {string.Join(", ", poses.Skip(first).Take(count).Select(p => p.name))}; columns: {string.Join(", ", Views.Select(v => v.name))} -> {sheetFile}");
                    sheetIndex++;
                    if (first + SheetRows < poses.Count)
                    {
                        UnityEngine.Object.DestroyImmediate(sheet);
                        sheet = new Texture2D(size * Views.Length, size * Mathf.Min(SheetRows, poses.Count - first - SheetRows), TextureFormat.RGB24, false);
                        sheetRows = sheet.height / size;
                    }
                }
            }

            rt.Release();
            EditorSettings.asyncShaderCompilation = asyncShaders;
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void RenderInto(Camera cam, RenderTexture rt)
        {
            var req = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
        }

        static Bounds RiderBounds(GameObject rider)
        {
            var rs = rider.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
