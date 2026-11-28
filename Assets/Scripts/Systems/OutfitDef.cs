using System;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// A cosmetic outfit scheme (D7.7, D7.17). Team keeps the rider's identity jacket/helmet; Neon and Gold lead
    /// with the scheme's jacket colour and blend the rider colour into the helmet. Textures are tileable, neutral
    /// Resources under <c>Resources/Textures/Riders</c> and the per-part <c>_BaseColor</c> tints them.
    /// </summary>
    [CreateAssetMenu(menuName = "Snowbound/Outfit")]
    public class OutfitDef : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        [Tooltip("Order in the front end's outfit row.")]
        public int SortOrder;
        [Tooltip("-1 = free. N = Gold on every track of tier N (0-based).")]
        public int RewardTier = -1;

        [Header("Colours")]
        public Color JacketAccent = Color.white;
        [Range(0, 1)] public float JacketMix;
        public Color Pants = new Color(0.12f, 0.15f, 0.22f);
        public Color HelmetAccent = Color.white;
        [Range(0, 1)] public float HelmetMix;
        public Color Goggles = new Color(0.02f, 0.02f, 0.04f);
        public bool Scarf;
        public Color ScarfColor = new Color(0.9f, 0.92f, 1f);

        [Header("Tileable textures under Resources/Textures/Riders (no extension)")]
        public string JacketTexture = "jacket_puffer";
        public string PantsTexture = "pants_weave";
        public string HelmetTexture = "helmet_brushed";
        public string ScarfTexture = "scarf_knit";
    }

    /// <summary>Loads the shared outfit schemes from <c>Resources/Outfits</c> and answers the unlock rules (D7.17).</summary>
    public static class Outfits
    {
        static OutfitDef[] _all;

        /// <summary>All schemes, sorted for the front end. Empty when the assets are missing.</summary>
        public static OutfitDef[] All
        {
            get
            {
                if (_all != null) return _all;
                var loaded = Resources.LoadAll<OutfitDef>("Outfits");
                Array.Sort(loaded, (a, b) => a.SortOrder.CompareTo(b.SortOrder));
                _all = loaded;
                return _all;
            }
        }

        public static OutfitDef Default => All.Length > 0 ? All[0] : null;

        public static OutfitDef Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var o in All) if (o != null && o.Id == id) return o;
            return null;
        }

        /// <summary>Team is free; every other scheme needs Gold on every track of its tier.</summary>
        public static bool Owned(GameData g, SaveData s, OutfitDef o) =>
            o != null && (o.RewardTier < 0 || (s != null && s.UnlockedOutfits.Contains(o.Id))
                          || (g != null && s != null && Progression.TierGold(g, s, o.RewardTier)));

        /// <summary>The equipped scheme, falling back to the free one when the save's pick is missing or locked.</summary>
        public static OutfitDef Selected(GameData g, SaveData s)
        {
            var o = s != null ? Find(s.SelectedOutfit) : null;
            return Owned(g, s, o) ? o : Default;
        }
    }
}
