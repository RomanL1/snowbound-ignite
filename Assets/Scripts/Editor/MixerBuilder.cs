using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace Snowbound.EditorTools
{
    /// <summary>
    /// Builds <c>Assets/Resources/GameMixer.mixer</c> (D6.2, D6.3): Master with Music, SFX, Wind and Foley groups, a
    /// Lowpass Simple on Music, a "Ground" start snapshot and an "Air" snapshot that closes the low-pass, and exposed
    /// MasterVolume / MusicVolume parameters. Unity has no public mixer authoring API, so this drives the internal editor
    /// classes through reflection. Rebuild after changing anything here:
    ///   Unity -batchmode -nographics -quit -projectPath . -executeMethod Snowbound.EditorTools.MixerBuilder.Build
    /// </summary>
    public static class MixerBuilder
    {
        public const string AssetPath = "Assets/Resources/" + AudioMix.ResourceName + ".mixer";

        const float OpenCutoff = 22000f;
        const float AirCutoff = 650f;   // Hz: muffled but the beat still reads
        const float AirWindBoost = 3f;  // dB: the wind rush takes over while the music is muffled

        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        static readonly Assembly Editor = typeof(UnityEditor.Editor).Assembly;

        [MenuItem("Snowbound/Build Audio Mixer")]
        public static void Build()
        {
            AssetDatabase.DeleteAsset(AssetPath);
            var mixer = CallStatic(Type("AudioMixerController"), "CreateMixerControllerAtPath", AssetPath);
            var master = Prop(mixer, "masterGroup");
            var ground = Prop(mixer, "TargetSnapshot");
            ((Object)ground).name = AudioMix.GroundSnapshot;

            object music = null, sfx = null, wind = null, foley = null;
            foreach (var name in AudioMix.Groups)
            {
                var group = Call(mixer, "CreateNewGroup", name, false);
                Call(mixer, "AddChildToParent", group, master);
                if (name == AudioMix.MusicGroup) music = group;
                else if (name == AudioMix.SfxGroup) sfx = group;
                else if (name == AudioMix.WindGroup) wind = group;
                else if (name == AudioMix.FoleyGroup) foley = group;
            }

            // D9.13: a child group for the procedural lead/pulse layers. Music volume and the Air low-pass still own it.
            var musicLead = Call(mixer, "CreateNewGroup", AudioMix.MusicLeadGroup, false);
            Call(mixer, "AddChildToParent", musicLead, music);

            var lowpass = Activator.CreateInstance(Type("AudioMixerEffectController"), "Lowpass Simple");
            Call(music, "InsertEffect", lowpass, 1); // after the group's Attenuation
            AssetDatabase.AddObjectToAsset((Object)lowpass, (Object)mixer);
            Call(lowpass, "PreallocateGUIDs");

            Call(mixer, "CloneNewSnapshotFromTarget", false);
            var snapshots = (Array)Prop(mixer, "snapshots");
            var air = snapshots.GetValue(snapshots.Length - 1);
            ((Object)air).name = AudioMix.AirSnapshot;

            Call(lowpass, "SetValueForParameter", mixer, ground, "Cutoff freq", OpenCutoff);
            Call(lowpass, "SetValueForParameter", mixer, air, "Cutoff freq", AirCutoff);
            Call(wind, "SetValueForVolume", mixer, air, AirWindBoost);
            Prop(mixer, "TargetSnapshot", ground);

            Expose(mixer, master, AudioMix.MasterParam);
            Expose(mixer, music, AudioMix.MusicParam);
            Expose(mixer, musicLead, AudioMix.MusicLeadParam);
            Expose(mixer, sfx, AudioMix.SfxParam);
            Expose(mixer, wind, AudioMix.WindParam);
            Expose(mixer, foley, AudioMix.FoleyParam);

            EditorUtility.SetDirty((Object)mixer);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
            Verify();
        }

        static void Expose(object mixer, object group, string name)
        {
            var guid = Call(group, "GetGUIDForVolume");
            var path = Activator.CreateInstance(Type("AudioGroupParameterPath"), group, guid);
            Call(mixer, "AddExposedParameter", path);

            // Exposed parameters get default names ("MyExposedParam"); rename the one for this GUID.
            var list = (Array)Prop(mixer, "exposedParameters");
            for (int i = 0; i < list.Length; i++)
            {
                var p = list.GetValue(i);
                var guidField = p.GetType().GetField("guid", Any);
                if (!guidField.GetValue(p).Equals(guid)) continue;
                p.GetType().GetField("name", Any).SetValue(p, name);
                list.SetValue(p, i);
            }
            Prop(mixer, "exposedParameters", list);
        }

        static void Verify()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AssetPath);
            if (mixer == null) throw new Exception($"[MIXER] {AssetPath} did not import");
            // FindMatchingGroups does partial path matching: "Master/Music" also matches "Master/Music/MusicLead",
            // so require at least one exact group name instead of exactly one match.
            foreach (var g in AudioMix.Groups)
                if (!System.Array.Exists(mixer.FindMatchingGroups("Master/" + g), m => m.name == g))
                    throw new Exception($"[MIXER] group {g} missing");
            if (!System.Array.Exists(mixer.FindMatchingGroups("Master/" + AudioMix.MusicGroup + "/" + AudioMix.MusicLeadGroup),
                    m => m.name == AudioMix.MusicLeadGroup))
                throw new Exception($"[MIXER] group {AudioMix.MusicLeadGroup} missing");
            if (!mixer.GetFloat(AudioMix.MusicLeadParam, out _))
                throw new Exception($"[MIXER] parameter {AudioMix.MusicLeadParam} missing");
            if (mixer.FindSnapshot(AudioMix.GroundSnapshot) == null || mixer.FindSnapshot(AudioMix.AirSnapshot) == null)
                throw new Exception("[MIXER] snapshots missing");
            Debug.Log($"[MIXER] built {AssetPath}: groups {string.Join(", ", AudioMix.Groups)}; snapshots " +
                      $"{AudioMix.GroundSnapshot}/{AudioMix.AirSnapshot}");
        }

        // ---------------------------------------------------------------- reflection helpers
        static Type Type(string name) => Editor.GetType("UnityEditor.Audio." + name, true);

        static object Invoke(Type type, object target, string method, object[] args)
        {
            foreach (var m in type.GetMethods(Any))
                if (m.Name == method && m.GetParameters().Length == args.Length) return m.Invoke(target, args);
            throw new MissingMethodException(type.Name, method);
        }

        static object Call(object target, string method, params object[] args) => Invoke(target.GetType(), target, method, args);

        static object CallStatic(Type type, string method, params object[] args) => Invoke(type, null, method, args);

        static object Prop(object target, string name) =>
            target.GetType().GetProperty(name, Any)?.GetValue(target) ?? throw new MissingMemberException(target.GetType().Name, name);

        static void Prop(object target, string name, object value) =>
            (target.GetType().GetProperty(name, Any) ?? throw new MissingMemberException(target.GetType().Name, name))
            .SetValue(target, value);
    }
}
