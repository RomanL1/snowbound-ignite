using System;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Procedurally generated placeholder sound effects. Clips are synthesized once on first use and cached, so the
    /// project needs no audio assets until real SFX replace these (swap the getters for serialized clips then).
    /// </summary>
    public static class SfxSynth
    {
        const int Rate = 44100;
        const float Tau = Mathf.PI * 2f;

        // Pentatonic steps above C5, used for rising IGNITE letters and chimes.
        static readonly float[] Pentatonic = { 523.25f, 587.33f, 659.25f, 783.99f, 880f, 1046.5f };

        static AudioClip _pop, _land, _landSloppy, _bail, _hit, _clank, _chime, _bank, _lost, _ignite, _uberRise,
            _uberState, _beep, _go, _finish, _wind, _carve, _grind, _boost, _powder, _ice, _powderLand, _iceLand, _grab,
            _crowd, _boostStart, _boostEmpty, _announcer, _musicLead, _musicPulse;
        static AudioClip[] _letters;

        // ---------------------------------------------------------------- one-shots
        public static AudioClip Pop => _pop ??= Make("sfx_pop", 0.28f, Pop_);
        public static AudioClip Land => _land ??= Make("sfx_land", 0.3f, Land_(0.6f, 0.15f));
        public static AudioClip LandSloppy => _landSloppy ??= Make("sfx_land_sloppy", 0.45f, Land_(0.5f, 0.6f));
        public static AudioClip Bail => _bail ??= Make("sfx_bail", 0.9f, Bail_);
        public static AudioClip Hit => _hit ??= Make("sfx_hit", 0.25f, Hit_);
        public static AudioClip RailClank => _clank ??= Make("sfx_clank", 0.45f, Clank_);
        public static AudioClip PowderLand => _powderLand ??= Make("sfx_powder_land", 0.6f, PowderLand_);
        public static AudioClip IceLand => _iceLand ??= Make("sfx_ice_land", 0.4f, IceLand_);
        public static AudioClip GrabRustle => _grab ??= Make("sfx_grab", 0.3f, Grab_);
        public static AudioClip TrickChime => _chime ??= Make("sfx_chime", 0.4f, Notes(0.11f, 0.3f, 1046.5f, 1318.5f));
        public static AudioClip ComboBanked => _bank ??= Make("sfx_bank", 0.55f, Notes(0.07f, 0.3f, 659.25f, 783.99f, 1046.5f, 1318.5f));
        public static AudioClip ComboLost => _lost ??= Make("sfx_lost", 0.5f, Notes(0.14f, 0.3f, 392f, 311.13f));
        public static AudioClip Ignite => _ignite ??= Make("sfx_ignite", 1.4f, Ignite_);
        public static AudioClip UberRise => _uberRise ??= Make("sfx_uber_rise", 0.8f, Riser_);
        public static AudioClip UberState => _uberState ??= Make("sfx_uber_state", 0.7f, Notes(0.05f, 0.4f, 1046.5f, 1567.98f, 2093f));
        public static AudioClip CountBeep => _beep ??= Make("sfx_beep", 0.18f, Tone(440f, 0.18f));
        public static AudioClip CountGo => _go ??= Make("sfx_go", 0.5f, Tone(880f, 0.5f));
        public static AudioClip Finish => _finish ??= Make("sfx_finish", 1.3f, Notes(0.12f, 0.8f, 523.25f, 659.25f, 783.99f, 1046.5f));
        public static AudioClip CrowdCheer => _crowd ??= Make("sfx_crowd_cheer", 3f, Crowd_);
        public static AudioClip BoostStart => _boostStart ??= Make("sfx_boost_start", 0.5f, BoostStart_);
        public static AudioClip BoostEmpty => _boostEmpty ??= Make("sfx_boost_empty", 0.22f, BoostEmpty_);
        /// <summary>D9.12 announcer sting hook (a short two-note cue until real voice exists).</summary>
        public static AudioClip AnnouncerSting => _announcer ??= Make("sfx_announcer", 0.5f, Notes(0.06f, 0.25f, 659.25f, 880f));

        /// <summary>D9.13 procedural music layers (8 s seamless loops, original).</summary>
        public static AudioClip MusicLeadLoop => _musicLead ??= MakeLoop("music_lead", 8f, MusicLead_);
        public static AudioClip MusicPulseLoop => _musicPulse ??= MakeLoop("music_pulse", 8f, MusicPulse_);

        /// <summary>Rising note for IGNITE letter <paramref name="index"/> (0..5).</summary>
        public static AudioClip IgniteLetter(int index)
        {
            _letters ??= new AudioClip[Pentatonic.Length];
            int i = Mathf.Clamp(index, 0, Pentatonic.Length - 1);
            return _letters[i] ??= Make($"sfx_letter_{i}", 0.35f, Tone(Pentatonic[i], 0.35f));
        }

        // ---------------------------------------------------------------- loops (seamless)
        public static AudioClip WindLoop => _wind ??= MakeLoop("sfx_wind", 2f, Wind_);
        public static AudioClip CarveLoop => _carve ??= MakeLoop("sfx_carve", 2f, Carve_);
        public static AudioClip PowderLoop => _powder ??= MakeLoop("sfx_powder", 2f, Powder_);
        public static AudioClip IceLoop => _ice ??= MakeLoop("sfx_ice", 1f, Ice_);
        public static AudioClip GrindLoop => _grind ??= MakeLoop("sfx_grind", 1f, Grind_);
        public static AudioClip BoostLoop => _boost ??= MakeLoop("sfx_boost", 1f, Boost_);

        static Func<float, float> MusicLead_()
        {
            // A slow, airy two-note pad; 8 s loop with integer cycles (220 / 330 / 440 Hz).
            return t =>
            {
                float swell = 0.5f + 0.5f * Mathf.Sin(Tau * 0.125f * t);
                return 0.055f * swell * (Mathf.Sin(Tau * 220f * t) + 0.6f * Mathf.Sin(Tau * 330f * t) + 0.35f * Mathf.Sin(Tau * 440f * t));
            };
        }

        static Func<float, float> MusicPulse_()
        {
            // A soft 2 Hz pulse on the beat, deliberately below the lead so it can duck under wind.
            return t =>
            {
                float beat = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Tau * 2f * t), 6f);
                return 0.05f * beat * Mathf.Sin(Tau * 110f * t);
            };
        }

        // ---------------------------------------------------------------- generators
        // Each generator returns a per-sample function of time; called in order, so it may keep filter state.

        static Func<float, float> Pop_()
        {
            var n = Noise(); var lp = new OnePole(0.15f);
            return t => lp.Run(n()) * Decay(t, 0.05f) * 0.9f + Sweep(t, 160f, 60f, 0.12f) * Decay(t, 0.08f) * 0.6f;
        }

        static Func<Func<float, float>> Land_(float thump, float crunch) => () =>
        {
            var n = Noise(); var lp = new OnePole(0.08f);
            return t => Sweep(t, 110f, 40f, 0.2f) * Decay(t, 0.09f) * thump + lp.Run(n()) * Decay(t, 0.12f) * crunch * 2f;
        };

        static Func<float, float> Bail_()
        {
            var n = Noise(); var lp = new OnePole(0.06f);
            return t => lp.Run(n()) * Decay(t, 0.3f) * 1.6f * (1f + 0.5f * Mathf.Sin(Tau * 13f * t))
                        + Sweep(t, 90f, 35f, 0.3f) * Decay(t, 0.15f) * 0.7f;
        }

        static Func<float, float> Hit_()
        {
            var n = Noise(); var lp = new OnePole(0.35f);
            return t => lp.Run(n()) * Decay(t, 0.03f) * 0.7f + Sweep(t, 220f, 80f, 0.1f) * Decay(t, 0.06f) * 0.7f;
        }

        static Func<float, float> Clank_()
        {
            return t => (Mathf.Sin(Tau * 520f * t) + 0.6f * Mathf.Sin(Tau * 1310f * t) + 0.35f * Mathf.Sin(Tau * 2270f * t))
                        * Decay(t, 0.09f) * 0.35f;
        }

        static Func<float, float> Ignite_()
        {
            var n = Noise(); var lp = new OnePole(0.1f);
            return t =>
            {
                float swell = Mathf.Clamp01(t / 0.25f) * Decay(Mathf.Max(0f, t - 0.25f), 0.45f);
                float chord = Mathf.Sin(Tau * 261.63f * t) + Mathf.Sin(Tau * 392f * t) + 0.7f * Mathf.Sin(Tau * 523.25f * t)
                              + 0.4f * Saw(130.81f * t);
                return (chord * 0.18f + lp.Run(n()) * 1.2f) * swell;
            };
        }

        static Func<float, float> Riser_()
        {
            var n = Noise(); var lp = new OnePole(0.05f);
            float phase = 0f;
            return t =>
            {
                float k = t / 0.8f;
                phase += (300f + 900f * k * k) / Rate;
                lp.A = 0.05f + 0.4f * k;
                return (Mathf.Sin(Tau * phase) * 0.25f + lp.Run(n()) * 0.5f) * k * Decay(Mathf.Max(0f, t - 0.7f), 0.03f);
            };
        }

        static Func<float, float> Wind_()
        {
            var n = Noise(); var lp = new OnePole(0.03f);
            // 0.5 Hz gust = one full cycle per 2 s loop
            return t => lp.Run(n()) * 3f * (0.75f + 0.25f * Mathf.Sin(Tau * 0.5f * t));
        }

        static Func<float, float> Carve_()
        {
            var n = Noise(); var lo = new OnePole(0.02f); var hi = new OnePole(0.3f);
            return t => { float x = n(); return (hi.Run(x) - lo.Run(x)) * 1.1f * (0.85f + 0.15f * Mathf.Sin(Tau * 3f * t)); };
        }

        // Rail grind: metal scrape and ring plus irregular clatter (edges knocking on the rail), D6.1.
        static Func<float, float> Grind_()
        {
            var n = Noise(); var lo = new OnePole(0.15f); var hi = new OnePole(0.6f);
            // clatter hits at fixed, uneven times so the 1 s loop doesn't sound metronomic
            float[] hits = { 0.07f, 0.19f, 0.26f, 0.44f, 0.58f, 0.63f, 0.81f, 0.92f };
            return t =>
            {
                float x = n();
                float scrape = (hi.Run(x) - lo.Run(x)) * 0.8f;
                float ring = Mathf.Sin(Tau * 1310f * t) * 0.12f + Mathf.Sin(Tau * 2270f * t) * 0.06f;
                float clatter = 0f;
                float lt = t - Mathf.Floor(t);
                foreach (float h in hits)
                {
                    float d = lt - h;
                    if (d >= 0f && d < 0.05f) clatter += Mathf.Sin(Tau * 3150f * d) * Decay(d, 0.008f);
                }
                return (scrape + ring) * (0.8f + 0.2f * Mathf.Sin(Tau * 22f * t)) + clatter * 0.25f;
            };
        }

        // Powder: soft, low, breathy hush with slow swells (board planing through deep snow).
        static Func<float, float> Powder_()
        {
            var n = Noise(); var lp = new OnePole(0.012f); var lp2 = new OnePole(0.05f);
            return t => (lp.Run(n()) * 5f + lp2.Run(n()) * 0.6f) * (0.7f + 0.3f * Mathf.Sin(Tau * 1f * t));
        }

        // Blue ice: thin, high, gritty scrape with a resonant chatter (edge skipping over ice).
        static Func<float, float> Ice_()
        {
            var n = Noise(); var lo = new OnePole(0.45f); var hi = new OnePole(0.95f);
            return t =>
            {
                float x = n();
                float hiss = (hi.Run(x) - lo.Run(x)) * 1.3f;
                float chatter = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Tau * 31f * t));
                float squeal = Mathf.Sin(Tau * 3520f * t + 2f * Mathf.Sin(Tau * 5f * t)) * 0.05f;
                return hiss * chatter + squeal;
            };
        }

        // Powder landing: deep muffled whump with a long soft spray tail.
        static Func<float, float> PowderLand_()
        {
            var n = Noise(); var lp = new OnePole(0.02f);
            return t => Sweep(t, 70f, 35f, 0.25f) * Decay(t, 0.12f) * 0.6f + lp.Run(n()) * 3f * Decay(t, 0.22f);
        }

        // Ice landing: sharp crack and a skittering scrape.
        static Func<float, float> IceLand_()
        {
            var n = Noise(); var lo = new OnePole(0.4f); var hi = new OnePole(0.9f);
            return t => { float x = n(); return (hi.Run(x) - lo.Run(x)) * Decay(t, 0.09f) * 1.4f + Mathf.Sin(Tau * 2600f * t) * Decay(t, 0.02f) * 0.3f; };
        }

        // Grab: short cloth/glove rustle.
        static Func<float, float> Grab_()
        {
            var n = Noise(); var lo = new OnePole(0.1f); var hi = new OnePole(0.5f);
            return t => { float x = n(); return (hi.Run(x) - lo.Run(x)) * Attack(t * 0.1f) * Decay(t, 0.07f) * 1.2f; };
        }

        // Boost: a turbine drone with a bright jet hiss, deliberately above the wind band so it cuts through.
        static Func<float, float> Boost_()
        {
            var n = Noise(201);
            var rumble = new OnePole(0.02f); var band = new OnePole(0.18f); var bright = new OnePole(0.55f);
            // 55/110/330/660 Hz and 7/16 Hz flutter all complete whole cycles in the 1 s loop
            return t =>
            {
                float x = n();
                float b = band.Run(x);
                float motor = Saw(55f * t) * 0.2f + Mathf.Sin(Tau * 110f * t) * 0.12f;
                float whine = (Mathf.Sin(Tau * 330f * t) * 0.07f + Mathf.Sin(Tau * 660f * t) * 0.035f)
                              * (0.85f + 0.15f * Mathf.Sin(Tau * 7f * t));
                float hiss = (bright.Run(x) - b) * 1.7f * (0.75f + 0.25f * Mathf.Sin(Tau * 16f * t));
                float air = (b - rumble.Run(x)) * 0.6f;
                return (motor + whine + hiss + air) * 0.8f;
            };
        }

        // Boost engage: a short jet whoosh with a rising turbine note.
        static Func<float, float> BoostStart_()
        {
            var n = Noise(202); var lp = new OnePole(0.12f); var hp = new OnePole(0.45f);
            return t =>
            {
                float x = n();
                float whoosh = (hp.Run(x) - lp.Run(x)) * Mathf.Clamp01(t / 0.025f) * Decay(t, 0.09f) * 1.4f;
                float rise = Sweep(t, 120f, 420f, 0.28f) * Mathf.Clamp01(t / 0.03f) * Decay(t, 0.16f) * 0.45f;
                float thump = Sweep(t, 90f, 55f, 0.12f) * Decay(t, 0.06f) * 0.4f;
                return whoosh + rise + thump;
            };
        }

        // Empty meter: a dry click and a short descending sputter, not another hit sound.
        static Func<float, float> BoostEmpty_()
        {
            var n = Noise(203); var lp = new OnePole(0.35f);
            return t =>
            {
                float tick = Mathf.Sin(Tau * 760f * t) * Decay(t, 0.01f) * 0.35f;
                float drop = Sweep(t, 220f, 80f, 0.12f) * Decay(t, 0.07f) * 0.5f;
                float puff = lp.Run(n()) * Mathf.Clamp01(t / 0.004f) * Decay(t, 0.045f) * 0.55f
                             * (0.7f + 0.3f * Mathf.Sin(Tau * 48f * t));
                return tick + drop + puff;
            };
        }

        // Finish-line crowd: broad roar, scheduled hand claps and a few whistles.
        static Func<float, float> Crowd_()
        {
            var roar = Noise(301); var mid = Noise(302); var clapNoise = Noise(303);
            var low = new OnePole(0.025f); var body = new OnePole(0.12f);
            var clapLo = new OnePole(0.25f); var clapHi = new OnePole(0.65f);
            var rng = new System.Random(304);

            const int clapCount = 90;
            var clapTime = new float[clapCount];
            var clapGain = new float[clapCount];
            for (int i = 0; i < clapCount; i++)
            {
                clapTime[i] = 0.08f + (float)rng.NextDouble() * 2.45f;
                clapGain[i] = 0.25f + (float)rng.NextDouble() * 0.75f;
            }
            Array.Sort(clapTime, clapGain);

            float[] whistleAt = { 0.35f, 1.05f, 1.85f };
            float[] whistleHz = { 1850f, 2250f, 2050f };
            float[] whistleLen = { 0.18f, 0.24f, 0.2f };

            int nextClap = 0;
            float clapEnv = 0f;
            float dt = 1f / Rate;
            return t =>
            {
                float swell = Mathf.Clamp01(t / 0.18f);
                float tail = t < 2.35f ? 1f : Mathf.Exp(-(t - 2.35f) / 0.28f);
                float env = swell * tail;

                float rumble = low.Run(roar()) * 2.6f + body.Run(mid()) * 0.9f;
                rumble *= 0.75f + 0.25f * Mathf.Sin(Tau * 1.7f * t + 0.6f);

                while (nextClap < clapCount && t >= clapTime[nextClap])
                {
                    clapEnv = Mathf.Max(clapEnv, clapGain[nextClap]);
                    nextClap++;
                }
                clapEnv *= Mathf.Exp(-dt / 0.014f);
                float c = clapNoise();
                float clap = (clapHi.Run(c) - clapLo.Run(c)) * clapEnv * 2.2f;

                float whistle = 0f;
                for (int i = 0; i < whistleAt.Length; i++)
                {
                    float lt = t - whistleAt[i];
                    if (lt < 0f || lt > whistleLen[i]) continue;
                    float u = lt / whistleLen[i];
                    float freq = whistleHz[i] * (0.9f + 0.2f * Mathf.Sin(u * Mathf.PI));
                    whistle += Mathf.Sin(Tau * freq * lt) * Mathf.Sin(u * Mathf.PI) * 0.04f;
                }

                return (rumble + clap + whistle) * env * 0.55f;
            };
        }

        static Func<Func<float, float>> Tone(float hz, float length) => () =>
            t => (Mathf.Sin(Tau * hz * t) + 0.3f * Mathf.Sin(Tau * hz * 2f * t)) * Attack(t) * Decay(t, length * 0.3f) * 0.45f;

        /// <summary>Notes played one after another every <paramref name="step"/> seconds, each ringing out.</summary>
        static Func<Func<float, float>> Notes(float step, float ring, params float[] hz) => () => t =>
        {
            float sum = 0f;
            for (int i = 0; i < hz.Length; i++)
            {
                float lt = t - i * step;
                if (lt < 0f) break;
                sum += (Mathf.Sin(Tau * hz[i] * lt) + 0.3f * Mathf.Sin(Tau * hz[i] * 2f * lt)) * Attack(lt) * Decay(lt, ring * 0.3f);
            }
            return sum * 0.3f;
        };

        // ---------------------------------------------------------------- building blocks
        static float Decay(float t, float tau) => Mathf.Exp(-t / tau);
        static float Attack(float t) => Mathf.Clamp01(t / 0.004f);
        static float Saw(float cycles) => 2f * (cycles - Mathf.Floor(cycles + 0.5f));
        static float Sweep(float t, float from, float to, float time)
        {
            // exponential pitch drop; phase is the integral of frequency
            float k = Mathf.Log(to / from) / time;
            float tt = Mathf.Min(t, time);
            float phase = from * (Mathf.Exp(k * tt) - 1f) / k + to * Mathf.Max(0f, t - time);
            return Mathf.Sin(Tau * phase);
        }

        static Func<float> Noise(int seed = 1337)
        {
            var rng = new System.Random(seed);
            return () => (float)(rng.NextDouble() * 2.0 - 1.0);
        }

        class OnePole
        {
            public float A;
            float _y;
            public OnePole(float a) => A = a;
            public float Run(float x) => _y += A * (x - _y);
        }

        static AudioClip Make(string name, float seconds, Func<Func<float, float>> gen)
        {
            var f = gen();
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            for (int i = 0; i < data.Length; i++) data[i] = f(i / (float)Rate);
            // short fade-out so nothing clicks at the end
            int fade = Mathf.Min(data.Length, Rate / 100);
            for (int i = 0; i < fade; i++) data[data.Length - 1 - i] *= i / (float)fade;
            return Build(name, data);
        }

        /// <summary>Renders <paramref name="seconds"/> plus a tail, then crossfades the tail into the head so the loop is seamless.</summary>
        static AudioClip MakeLoop(string name, float seconds, Func<Func<float, float>> gen)
        {
            var f = gen();
            int len = Mathf.RoundToInt(seconds * Rate), fade = Rate / 10;
            var raw = new float[len + fade];
            for (int i = 0; i < raw.Length; i++) raw[i] = f(i / (float)Rate);
            var data = new float[len];
            Array.Copy(raw, data, len);
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                data[i] = raw[i] * w + raw[len + i] * (1f - w);
            }
            return Build(name, data);
        }

        static AudioClip Build(string name, float[] data)
        {
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
