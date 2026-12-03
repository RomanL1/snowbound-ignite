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
        public float FootOff;        // 0 = feet in the bindings, 1 = slipped out, free of the board (ubers)
        public float FootLift;       // how high the slipped-out feet are pulled
        public float FootKick;       // slipped-out feet pushed toward the toes (+) or the heels (-)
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

        static readonly string[] UberGrabs = { "Melon", "Indy", "Tailgrab", "Nosegrab", "Method", "Double Heelgrab" };

        /// <summary>D10.2: every uber has one fixed grab: the one its name mentions, else one picked by its name hash.</summary>
        public static string UberGrab(string name)
        {
            foreach (var g in UberGrabs)
                if (name.Contains(g)) return g;
            return UberGrabs[StableHash(name) % UberGrabs.Length];
        }

        /// <summary>
        /// D7.6 / D10.3: one pose sequence per roster uber name, over progress 0..1: grab the board (<see cref="UberGrab"/>),
        /// slip the feet out of the bindings, do the trick, catch, strap back in, let go. The name selects an archetype
        /// (vertical spin, flip, board spin, hand plant, method) and hashes its angles and foot lift. The grabbing hand
        /// keeps the board, except in the board-spin type, which tosses it and catches it again. All rotations are whole
        /// turns, so the rider and board come back to where they started.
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

            // Timeline weights.
            float p = Mathf.Clamp01(progress);
            float hold = Ramp(0f, 0.18f, p) * (1f - Ramp(0.9f, 1f, p));  // in the grab
            float off = Ramp(0.18f, 0.32f, p) * (1f - Ramp(0.7f, 0.86f, p)); // feet out of the bindings
            float u = Ramp(0.22f, 0.8f, p);                             // trick rotation, 0..1 of whole turns
            float wobble = Mathf.Sin(u * Mathf.PI * 2f * (1 + hash % 3)) * off;
            float side = hash % 2 == 0 ? 1f : -1f;

            TryGrab(UberGrab(name), out var grab);
            bool frontKeeps = grab.Front.OnBoard;
            HandTarget keeper = frontKeeps ? grab.Front : grab.Rear;
            HandTarget other = frontKeeps ? grab.Rear : grab.Front;
            float otherSide = frontKeeps ? 1f : -1f; // the free hand is on this end of the body
            float boardSide = keeper.Point.x < 0f ? -1f : 1f; // board leaves to the grabbed edge, feet kick the other way

            pose.HipDrop = grab.HipDrop * hold;
            // Once the feet are out the board is held well clear of the body, which leans away from it.
            pose.BoardLift = Mathf.Lerp(grab.BoardLift * hold, 0.46f + (hash % 3) * 0.03f, off);
            pose.BoardShift = Mathf.Lerp(grab.BoardShift * hold, 0.4f * boardSide, off);
            pose.BoardEuler = grab.BoardEuler * (hold * (1f - 0.6f * off));
            pose.TorsoPitch = Mathf.Lerp(grab.TorsoPitch * hold, -10f * boardSide, off);
            pose.TorsoRoll = grab.TorsoRoll * hold;
            pose.FootOff = off;
            pose.FootLift = (0.08f + (hash % 4) * 0.04f + (ignite ? 0.08f : 0f)) * off;
            pose.FootKick = -0.28f * boardSide * off;
            pose.FootSpread = (0.03f + (hash % 3) * 0.04f) * off;

            bool tossed = false;
            switch (kind)
            {
                case 1: // flip: nose-over-tail rotation with a tucked body
                    riderSpin = Quaternion.Euler(u * 360f, Mathf.Sin(u * Mathf.PI) * side * 18f, 0f);
                    pose.TorsoPitch = Mathf.Lerp(pose.TorsoPitch, -28f * boardSide, off) + wobble * 6f;
                    pose.BoardEuler += new Vector3(wobble * 10f, 0f, side * 20f * off);
                    other = HandTarget.Free(0.35f * otherSide, -0.2f, 0.35f);
                    break;
                case 2: // board spin: the board is tossed overhead, helicopters, and is caught again
                    float air = Ramp(0.28f, 0.44f, p) * (1f - Ramp(0.6f, 0.74f, p));
                    riderSpin = Quaternion.Euler(0f, u * 360f * side, wobble * 8f);
                    pose.TorsoPitch = Mathf.Lerp(pose.TorsoPitch, 0f, air);
                    pose.TorsoRoll = Mathf.Lerp(pose.TorsoRoll, 0f, off) + wobble * 12f;
                    pose.BoardLift = Mathf.Lerp(pose.BoardLift, 1.55f + (ignite ? 0.15f : 0f), air);
                    pose.BoardShift *= 1f - air * air; // rise beside the body, centre only once above the head
                    pose.BoardEuler = Vector3.Lerp(pose.BoardEuler, new Vector3(0f, 0f, 10f), air)
                                      + Vector3.up * (Ramp(0.3f, 0.72f, p) * 720f);
                    tossed = air > 0.15f;
                    other = HandTarget.Free(0.3f * otherSide, 0.5f, 0.1f);
                    break;
                case 3: // hand plant / crowd surf: lean back, feet high, free hand up
                    riderSpin = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI * 2f) * 18f);
                    pose.TorsoPitch = Mathf.Lerp(pose.TorsoPitch, -30f * boardSide, off) + wobble * 8f;
                    pose.FootLift += 0.18f * off;
                    other = HandTarget.Free(0.25f * otherSide, 0.58f, 0f);
                    break;
                case 4: // method: board pulled up and across, free hand high
                    riderSpin = Quaternion.Euler(wobble * 12f, 0f, -20f * off);
                    pose.TorsoPitch = Mathf.Lerp(pose.TorsoPitch, -18f * boardSide, off);
                    pose.BoardEuler += new Vector3(0f, 12f, 30f * boardSide) * off;
                    other = HandTarget.Free(0.35f * otherSide, 0.48f, -0.1f);
                    break;
                default: // vertical spin: body spins, board twisted against it, free arm out
                    riderSpin = Quaternion.Euler(0f, u * 360f, wobble * 10f);
                    pose.TorsoRoll += wobble * 18f;
                    pose.BoardEuler += new Vector3(0f, wobble * 12f, 0f);
                    other = HandTarget.Free(0.58f * otherSide, 0.15f, 0.05f);
                    break;
            }
            if (ignite)
            {
                // D7.6/d3.18: the signature Ignite Uber is bigger: an extra turn and a wilder body.
                pose.TorsoRoll += Mathf.Sin(u * Mathf.PI * 2f) * 12f;
                riderSpin *= Quaternion.Euler(0f, u * 360f, 0f);
            }

            HandTarget restF = HandTarget.Free(-0.45f, -0.25f, 0.1f), restR = HandTarget.Free(0.45f, -0.25f, 0.1f);
            bool holding = p > 0.04f && p < 0.93f;
            if (tossed) keeper = HandTarget.Free(-0.3f * otherSide, 0.5f, 0.1f);
            HandTarget front = frontKeeps ? keeper : other, rear = frontKeeps ? other : keeper;
            pose.Front = holding ? front : restF;
            pose.Rear = holding ? rear : restR;
            return true;
        }

        static float Ramp(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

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
