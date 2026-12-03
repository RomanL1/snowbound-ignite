using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    /// <summary>Where a hand goes: a point on the board, or an offset from its shoulder.</summary>
    public struct HandTarget
    {
        public bool OnBoard;
        /// <summary>
        /// OnBoard: board point in half-extents, x = across (-1 heel edge .. +1 toe edge), y = height (-1 base .. +1 top),
        /// z = along (-1 tail .. +1 nose). Otherwise: offset from the shoulder in body space (x toward the tail,
        /// y up, z toward the toe edge, i.e. where the rider faces).
        /// </summary>
        public Vector3 Point;

        public static HandTarget Board(float across, float along, float height = 0f) =>
            new HandTarget { OnBoard = true, Point = new Vector3(across, height, along) };
        public static HandTarget Free(float x, float y, float z) => new HandTarget { Point = new Vector3(x, y, z) };
    }

    /// <summary>
    /// A full-body pose for the greybox rig. Lengths in metres, angles in degrees. Regular stance: the front hand is
    /// on the nose side, the rear hand on the tail side.
    /// </summary>
    public struct BodyPose
    {
        public float HipDrop;        // hips lowered from standing; legs bend to keep the feet on the board
        public float BoardLift;      // board pulled up toward the body (air)
        public float BoardShift;     // board moved toward the toe edge (+) or behind the rider (-)
        public Vector3 BoardEuler;   // x: nose down (+), y: yaw nose toward the toe side (+), z: toe edge up (+)
        public float TorsoPitch;     // lean toward the toes (+) or back over the heels (-)
        public float TorsoRoll;      // lean toward the nose (+) or the tail (-)
        public float FootLift;       // feet pulled off the bindings (uber poses)
        public float FootSpread;     // feet spread apart from the bindings
        public float KneeUp;         // 0 = knees bend toward the toes, 1 = knees point up (sitting)
        public HandTarget Front, Rear;

        public static readonly HandTarget FrontRest = HandTarget.Free(-0.1f, -0.55f, 0.05f);
        public static readonly HandTarget RearRest = HandTarget.Free(0.1f, -0.55f, 0.05f);

        public static BodyPose Stand => new BodyPose { Front = FrontRest, Rear = RearRest };
    }

    /// <summary>Pose table for grabs: base pose plus what the tweak adds.</summary>
    public static class RiderPoses
    {
        struct Grab
        {
            public BodyPose Pose;
            public Vector3 TweakEuler;
            public float TweakShift, TweakLift;
            public Vector3 TweakFreeHand; // added to whichever hand is free
        }

        static readonly Dictionary<string, Grab> Grabs = new Dictionary<string, Grab>
        {
            // Rear hand on the toe edge between the feet; front arm up for style.
            ["Indy"] = new Grab
            {
                Pose = new BodyPose
                {
                    HipDrop = 0.2f, BoardLift = 0.32f, TorsoPitch = 35f, TorsoRoll = -8f,
                    Rear = HandTarget.Board(1f, -0.12f), Front = HandTarget.Free(-0.4f, 0.3f, 0.1f),
                },
                TweakEuler = new Vector3(0f, 20f, 30f), TweakLift = 0.05f, TweakFreeHand = new Vector3(-0.1f, 0.15f, 0f),
            },
            // Front hand behind the front leg onto the heel edge.
            ["Melon"] = new Grab
            {
                Pose = new BodyPose
                {
                    HipDrop = 0.22f, BoardLift = 0.32f, BoardShift = -0.05f, TorsoPitch = 25f, TorsoRoll = 15f,
                    Front = HandTarget.Board(-1f, 0.12f), Rear = HandTarget.Free(0.45f, 0.2f, -0.1f),
                },
                TweakEuler = new Vector3(0f, -20f, -35f), TweakLift = 0.05f, TweakFreeHand = new Vector3(0.1f, 0.15f, 0f),
            },
            ["Tailgrab"] = new Grab
            {
                Pose = new BodyPose
                {
                    HipDrop = 0.25f, BoardLift = 0.3f, BoardEuler = new Vector3(25f, 0f, 0f), TorsoPitch = 25f, TorsoRoll = -30f,
                    Rear = HandTarget.Board(0f, -0.85f, 0.5f), Front = HandTarget.Free(-0.45f, 0.3f, 0.15f),
                },
                TweakEuler = new Vector3(15f, 25f, 0f), TweakLift = 0.05f, TweakFreeHand = new Vector3(-0.1f, 0.15f, 0f),
            },
            ["Nosegrab"] = new Grab
            {
                Pose = new BodyPose
                {
                    HipDrop = 0.25f, BoardLift = 0.3f, BoardEuler = new Vector3(-25f, 0f, 0f), TorsoPitch = 25f, TorsoRoll = 30f,
                    Front = HandTarget.Board(0f, 0.85f, 0.5f), Rear = HandTarget.Free(0.45f, 0.3f, 0.15f),
                },
                TweakEuler = new Vector3(-15f, -25f, 0f), TweakLift = 0.05f, TweakFreeHand = new Vector3(0.1f, 0.15f, 0f),
            },
            // Front hand on the heel edge, board pulled up behind the back, heel edge up, rear arm high.
            ["Method"] = new Grab
            {
                Pose = new BodyPose
                {
                    HipDrop = 0.25f, BoardLift = 0.5f, BoardShift = -0.3f, BoardEuler = new Vector3(0f, 0f, -65f),
                    TorsoPitch = -10f, TorsoRoll = 10f,
                    Front = HandTarget.Board(-1f, 0.2f), Rear = HandTarget.Free(0.3f, 0.55f, -0.05f),
                },
                TweakEuler = new Vector3(0f, 0f, -25f), TweakShift = -0.15f, TweakLift = 0.1f, TweakFreeHand = new Vector3(0.1f, 0.1f, 0f),
            },
            // Both hands on the heel edge, either side of the bindings.
            ["Double Heelgrab"] = new Grab
            {
                Pose = new BodyPose
                {
                    HipDrop = 0.25f, BoardLift = 0.35f, BoardShift = -0.15f, BoardEuler = new Vector3(0f, 0f, -20f),
                    TorsoPitch = 10f,
                    Front = HandTarget.Board(-1f, 0.3f), Rear = HandTarget.Board(-1f, -0.3f),
                },
                TweakEuler = new Vector3(0f, 0f, -30f), TweakShift = -0.1f, TweakLift = 0.1f,
            },
        };

        /// <summary>
        /// D7.6: one pose sequence per roster uber name. The name selects an archetype (vertical spin, flip, board spin,
        /// hand plant) and hashes its board angles, hand targets and foot lift, so every rider's 3–4 ubers (and their
        /// signature IGNITE uber) has its own readable motion instead of the shared placeholder spin.
        /// </summary>
        public static bool TryUber(string name, float progress, bool ignite, out BodyPose pose, out Quaternion riderSpin)
        {
            pose = BodyPose.Stand;
            riderSpin = Quaternion.identity;
            if (string.IsNullOrEmpty(name)) return false;
            int hash = StableHash(name);
            string lower = name.ToLowerInvariant();
            int kind;
            if (lower.Contains("flip") || lower.Contains("phoenix") || lower.Contains("eclipse") || lower.Contains("comet"))
                kind = 1;
            else if (lower.Contains("helicopter") || lower.Contains("headspin") || lower.Contains("cartwheel") ||
                     lower.Contains("roll") || lower.Contains("orbit") || lower.Contains("twist") || lower.Contains("split"))
                kind = 2;
            else if (lower.Contains("handstand") || lower.Contains("sky walk") || lower.Contains("snow angel") ||
                     lower.Contains("crowd surf") || lower.Contains("guitar") || lower.Contains("shred"))
                kind = 3;
            else if (lower.Contains("method") || lower.Contains("wildfire") || lower.Contains("grab") ||
                     lower.Contains("ice sculpture") || lower.Contains("feather"))
                kind = 4;
            else
                kind = 0;

            float t = Mathf.Repeat(progress, 1f);
            float a = t * Mathf.PI * 2f;
            float wobble = Mathf.Sin(a * (1.5f + (hash % 3)));
            pose.HipDrop = 0.04f + (hash % 4) * 0.025f;
            pose.BoardLift = 0.18f + (hash % 5) * 0.035f + (ignite ? 0.08f : 0f);
            pose.FootLift = 0.12f + (hash % 4) * 0.04f + (ignite ? 0.1f : 0f);
            pose.FootSpread = 0.02f + (hash % 3) * 0.03f;
            switch (kind)
            {
                case 1: // flip: nose-over-tail rotation with a tucked body
                    riderSpin = Quaternion.Euler(a * 360f, (hash % 2 == 0 ? 1f : -1f) * 18f, 0f);
                    pose.TorsoPitch = 42f + wobble * 8f;
                    pose.BoardEuler = new Vector3(-25f + wobble * 10f, 0f, (hash % 2 == 0 ? 1f : -1f) * 20f);
                    pose.Front = HandTarget.Free(-0.35f, -0.2f, 0.35f);
                    pose.Rear = HandTarget.Board((hash % 2 == 0 ? 1f : -1f), 0.15f);
                    break;
                case 2: // board spin: the board helicopters under the feet
                    riderSpin = Quaternion.Euler(0f, a * 240f * (hash % 2 == 0 ? 1f : -1f), wobble * 8f);
                    pose.TorsoPitch = 18f;
                    pose.TorsoRoll = wobble * 15f;
                    pose.BoardEuler = new Vector3(0f, a * 720f, 14f);
                    pose.BoardShift = 0.25f;
                    pose.Front = HandTarget.Free(-0.55f, 0.3f, 0.05f);
                    pose.Rear = HandTarget.Free(0.55f, 0.3f, 0.05f);
                    break;
                case 3: // hand plant / crowd surf: one hand down, feet high
                    riderSpin = Quaternion.Euler(0f, 0f, Mathf.Sin(a) * 18f);
                    pose.TorsoPitch = -50f + wobble * 10f;
                    pose.BoardLift = 0.45f + (hash % 3) * 0.06f;
                    pose.BoardEuler = new Vector3(0f, 0f, -35f);
                    pose.Front = HandTarget.Free(-0.25f, 0.85f, 0f);
                    pose.Rear = HandTarget.Board(-1f, 0.2f);
                    break;
                case 4: // method / grab: board pulled up and across, free hand high
                    riderSpin = Quaternion.Euler(wobble * 12f, 0f, -20f);
                    pose.TorsoPitch = -12f;
                    pose.BoardEuler = new Vector3(0f, 18f, -58f);
                    pose.BoardShift = -0.22f;
                    pose.BoardLift = 0.42f;
                    pose.Front = HandTarget.Board(-1f, 0.2f);
                    pose.Rear = HandTarget.Free(0.35f, 0.65f, -0.1f);
                    break;
                default: // vertical spin: feet off, arms out, body counter-rotating
                    riderSpin = Quaternion.Euler(0f, a * 540f, Mathf.Sin(a * 2f) * 10f);
                    pose.TorsoRoll = wobble * 18f;
                    pose.BoardEuler = new Vector3(0f, -a * 180f, 0f);
                    pose.Front = HandTarget.Free(-0.6f, 0.15f, 0.05f);
                    pose.Rear = HandTarget.Free(0.6f, 0.15f, 0.05f);
                    break;
            }
            if (ignite)
            {
                // D7.6/d3.18: the signature Ignite Uber is bigger: both hands trail fire and the board rides higher.
                pose.BoardLift += 0.12f;
                pose.TorsoRoll += Mathf.Sin(a) * 12f;
                riderSpin *= Quaternion.Euler(0f, a * 180f, 0f);
            }
            return true;
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char c in s) h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }

        /// <summary>Pose for a grab label from <see cref="TrickSystem.CurrentGrab"/> ("Tweaked " prefix = tweaked).</summary>
        public static bool TryGrab(string label, out BodyPose pose)
        {
            pose = default;
            if (string.IsNullOrEmpty(label)) return false;
            const string tweakedPrefix = "Tweaked ";
            bool tweaked = label.StartsWith(tweakedPrefix);
            if (!Grabs.TryGetValue(tweaked ? label.Substring(tweakedPrefix.Length) : label, out var g)) return false;
            pose = g.Pose;
            if (!tweaked) return true;
            pose.BoardEuler += g.TweakEuler;
            pose.BoardShift += g.TweakShift;
            pose.BoardLift += g.TweakLift;
            if (!pose.Front.OnBoard) pose.Front.Point += g.TweakFreeHand;
            if (!pose.Rear.OnBoard) pose.Rear.Point += g.TweakFreeHand;
            return true;
        }
    }
}
