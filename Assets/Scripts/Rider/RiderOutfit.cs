using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Applies an <see cref="OutfitDef"/> to the greybox rider's part materials (D7.17). The textures are neutral and
    /// tileable, so each part's <c>_BaseColor</c> tints them; the jacket and helmet follow the scheme/rider blend.
    /// Also builds/toggles the scarf accessory. Works in play and edit mode (the pose preview).
    /// </summary>
    public static class RiderOutfit
    {
        static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color DefaultPants = new Color(0.12f, 0.15f, 0.22f);
        static readonly Color DefaultGoggles = new Color(0.02f, 0.02f, 0.04f);

        /// <summary>Final jacket colour for a rider in a scheme (rider identity blended toward the scheme accent).</summary>
        public static Color JacketColor(RiderDef def, OutfitDef outfit)
        {
            var c = def != null ? def.Color : Color.white;
            return outfit != null ? Color.Lerp(c, outfit.JacketAccent, outfit.JacketMix) : c;
        }

        /// <summary>Final helmet colour for a rider in a scheme.</summary>
        public static Color HelmetColor(RiderDef def, OutfitDef outfit)
        {
            var c = def != null ? def.Color : Color.white;
            return outfit != null ? Color.Lerp(c, outfit.HelmetAccent, outfit.HelmetMix) : c;
        }

        /// <summary>Applies the player's or AI's outfit. Safe before <see cref="RiderVisual.Awake"/> (it ensures the rig).</summary>
        public static void Apply(RivalSystem rider, RiderDef def, OutfitDef outfit)
        {
            if (rider == null) return;
            var visual = rider.GetComponentInChildren<RiderVisual>(true);
            if (visual != null) visual.EnsureReady();
            ApplyTo(visual != null ? visual.transform : rider.transform,
                JacketColor(def, outfit), HelmetColor(def, outfit), outfit, visual != null ? visual.Scarf : null);
        }

        /// <summary>Edit-mode default used by the pose preview, which never runs Session.Cast.</summary>
        public static void ApplyDefault(RiderVisual visual)
        {
            if (visual == null) return;
            var jacket = PartColor(visual.transform, "Torso", new Color(0.95f, 0.18f, 0.2f));
            var helmet = PartColor(visual.transform, "Helmet", jacket);
            ApplyTo(visual.transform, jacket, helmet, Outfits.Default, visual.Scarf);
        }

        static void ApplyTo(Transform root, Color jacket, Color helmet, OutfitDef outfit, Transform scarf)
        {
            if (root == null) return;
            var jacketTex = Tex(outfit != null ? outfit.JacketTexture : null);
            var pantsTex = Tex(outfit != null ? outfit.PantsTexture : null);
            var helmetTex = Tex(outfit != null ? outfit.HelmetTexture : null);
            var scarfTex = Tex(outfit != null ? outfit.ScarfTexture : null);
            var pants = outfit != null ? outfit.Pants : DefaultPants;
            var goggles = outfit != null ? outfit.Goggles : DefaultGoggles;
            var scarfColor = outfit != null ? outfit.ScarfColor : jacket;

            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                switch (mr.gameObject.name)
                {
                    case "Torso": case "Arm": case "ArmL": case "ArmFore": case "ArmLFore":
                        Set(mr, jacketTex, jacket);
                        break;
                    case "Helmet":
                        Set(mr, helmetTex, helmet);
                        break;
                    case "LegL": case "LegR": case "ShinL": case "ShinR":
                        Set(mr, pantsTex, pants);
                        break;
                    case "ScarfCollar": case "ScarfTail":
                        Set(mr, scarfTex, scarfColor);
                        break;
                    case "Goggles":
                        SetColor(mr, goggles);
                        break;
                }
            }
            if (scarf != null) scarf.gameObject.SetActive(outfit != null && outfit.Scarf);
        }

        static void Set(MeshRenderer mr, Texture2D tex, Color color)
        {
            var mat = mr.material;
            mat.SetTexture(BaseMap, tex);
            mat.SetColor(BaseColor, color);
        }

        static void SetColor(MeshRenderer mr, Color color) => mr.material.SetColor(BaseColor, color);

        static Color PartColor(Transform root, string part, Color fallback)
        {
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                if (mr.gameObject.name == part && mr.sharedMaterial != null && mr.sharedMaterial.HasProperty(BaseColor))
                    return mr.sharedMaterial.GetColor(BaseColor);
            return fallback;
        }

        static Texture2D Tex(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (Textures.TryGetValue(name, out var tex)) return tex;
            tex = Resources.Load<Texture2D>($"Textures/Riders/{name}");
            Textures[name] = tex;
            return tex;
        }
    }
}
