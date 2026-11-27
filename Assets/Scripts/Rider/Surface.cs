using System;
using UnityEngine;

namespace Snowbound
{
    public enum SurfaceType { PackedSnow, Powder, Ice, Rail, Slush }

    /// <summary>Handling modifiers for one surface (GDD §1.2). Values in <see cref="RiderTuning"/>.</summary>
    [Serializable]
    public struct SurfaceProfile
    {
        [Tooltip("Drag multiplier relative to packed snow.")]
        public float Friction;
        [Tooltip("Top speed multiplier (applies to tuck, boost and IGNITE caps).")]
        public float MaxSpeed;
        [Tooltip("Turn rate and edge grip multiplier.")]
        public float TurnGrip;

        public SurfaceProfile(float friction, float maxSpeed, float turnGrip)
        {
            Friction = friction;
            MaxSpeed = maxSpeed;
            TurnGrip = turnGrip;
        }

        public static SurfaceProfile Lerp(SurfaceProfile a, SurfaceProfile b, float t) => new SurfaceProfile(
            Mathf.Lerp(a.Friction, b.Friction, t), Mathf.Lerp(a.MaxSpeed, b.MaxSpeed, t), Mathf.Lerp(a.TurnGrip, b.TurnGrip, t));
    }

    /// <summary>Tags a collider with its surface. Colliders without one count as packed snow.</summary>
    public class Surface : MonoBehaviour
    {
        public SurfaceType Type = SurfaceType.PackedSnow;

        public static SurfaceType Of(Collider c) =>
            c != null && c.TryGetComponent<Surface>(out var s) ? s.Type : SurfaceType.PackedSnow;
    }
}
