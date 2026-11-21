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
