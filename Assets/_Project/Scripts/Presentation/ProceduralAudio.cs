using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Synthesised placeholder SFX (original, no licensing). Replace with recorded or licensed foley for
    /// production. The routing in <see cref="AudioFeedback"/> stays the same.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;

        public static AudioClip[] Footsteps { get; private set; }
        public static AudioClip Reload { get; private set; }
        public static AudioClip Explosion { get; private set; }
        public static AudioClip HitMarker { get; private set; }
        public static AudioClip KillConfirm { get; private set; }
        public static AudioClip Bounce { get; private set; }
        public static AudioClip Shout { get; private set; }
        public static AudioClip DoorMove { get; private set; }
        public static AudioClip Kick { get; private set; }
        public static AudioClip Tinnitus { get; private set; }
        public static AudioClip Cuffs { get; private set; }
        static readonly Dictionary<WeaponClass, AudioClip> shots = new Dictionary<WeaponClass, AudioClip>();
        static bool initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { initialized = false; shots.Clear(); }

        public static AudioClip Shot(WeaponClass c) => shots.TryGetValue(c, out var a) ? a : shots[WeaponClass.AssaultRifle];

        public static void Init()
        {
            if (initialized) return;
            initialized = true;

            //                                          len   decay bright thump freq  seed
            shots[WeaponClass.AssaultRifle] = Gunshot("ar", 0.32f, 22f, 0.55f, 0.55f, 90f, 1);
            shots[WeaponClass.SMG] = Gunshot("smg", 0.22f, 32f, 0.7f, 0.35f, 120f, 2);
            shots[WeaponClass.Shotgun] = Gunshot("sg", 0.5f, 12f, 0.35f, 0.9f, 60f, 3);
            shots[WeaponClass.Sniper] = Gunshot("sniper", 0.9f, 9f, 0.6f, 0.8f, 55f, 4);
            shots[WeaponClass.LMG] = Gunshot("lmg", 0.34f, 18f, 0.45f, 0.65f, 75f, 5);
            shots[WeaponClass.Pistol] = Gunshot("pistol", 0.22f, 30f, 0.65f, 0.4f, 110f, 6);

            Footsteps = new[] { Footstep(11), Footstep(12), Footstep(13) };
            Reload = MakeReload();
            Explosion = MakeExplosion();
            HitMarker = Tone("hit", 0.07f, 1900f, 1700f, 60f, 0.5f);
            KillConfirm = Tone("kill", 0.18f, 1200f, 1800f, 18f, 0.5f);
            Bounce = Click("bounce", 0.05f, 2600f, 21);
            shots[WeaponClass.Taser] = Buzz("taser", 0.35f, 61);
            Shout = Voice("shout", 71);
            DoorMove = Click("door", 0.12f, 320f, 81);
            Kick = Gunshot("kick", 0.35f, 18f, 0.12f, 1f, 48f, 91);
            Tinnitus = Tone("tinnitus", 2.6f, 3200f, 3000f, 1.1f, 0.18f);
            Cuffs = Click("cuffs", 0.18f, 3400f, 101);
        }

        static AudioClip Create(string name, float[] data)
        {
            var clip = AudioClip.Create("bz_" + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Gunshot(string name, float len, float decay, float bright, float thump, float freq, int seed)
        {
            int n = (int)(Rate * len);
            var d = new float[n];
            var r = new System.Random(seed);
            float lp = 0f, rumble = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(r.NextDouble() * 2.0 - 1.0);
                lp += bright * (noise - lp);
                rumble += 0.03f * (noise - rumble);
                float env = Mathf.Exp(-t * decay);
                float crack = t < 0.003f ? (1f - t / 0.003f) * noise : 0f;
                float f = freq * (1f + 2f * Mathf.Exp(-t * 40f));
                phase += 2f * Mathf.PI * f / Rate;
                float body = Mathf.Sin(phase) * Mathf.Exp(-t * decay * 0.6f) * thump;
                float tail = rumble * Mathf.Exp(-t * decay * 0.22f) * 2.2f;
                d[i] = Mathf.Clamp((lp * env + crack * 0.9f + body + tail) * 0.85f, -1f, 1f);
            }
            return Create(name, d);
        }

        static AudioClip Footstep(int seed)
        {
            int n = (int)(Rate * 0.11f);
            var d = new float[n];
            var r = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(r.NextDouble() * 2.0 - 1.0);
                lp += 0.12f * (noise - lp);
                float env = t < 0.004f ? t / 0.004f : Mathf.Exp(-(t - 0.004f) * 55f);
                d[i] = lp * env * 2.2f;
            }
            return Create("step" + seed, d);
        }

        static AudioClip MakeReload()
        {
            int n = (int)(Rate * 0.5f);
            var d = new float[n];
            var r = new System.Random(31);
            float[] at = { 0.0f, 0.28f, 0.36f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float s = 0f;
                foreach (float a in at)
                {
                    float lt = t - a;
                    if (lt < 0f || lt > 0.06f) continue;
                    float env = Mathf.Exp(-lt * 90f);
                    s += ((float)(r.NextDouble() * 2.0 - 1.0) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2400f * lt) * 0.5f) * env;
                }
                d[i] = s * 0.7f;
            }
            return Create("reload", d);
        }

        static AudioClip MakeExplosion()
        {
            int n = (int)(Rate * 1.8f);
            var d = new float[n];
            var r = new System.Random(41);
            float lp = 0f, lp2 = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(r.NextDouble() * 2.0 - 1.0);
                lp += 0.08f * (noise - lp);
                lp2 += 0.01f * (noise - lp2);
                phase += 2f * Mathf.PI * (38f + 60f * Mathf.Exp(-t * 6f)) / Rate;
                float env = t < 0.01f ? t / 0.01f : Mathf.Exp(-(t - 0.01f) * 2.6f);
                d[i] = Mathf.Clamp((lp * 1.4f + lp2 * 5f + Mathf.Sin(phase) * 0.6f) * env, -1f, 1f);
            }
            return Create("explosion", d);
        }

        static AudioClip Tone(string name, float len, float f0, float f1, float decay, float vol)
        {
            int n = (int)(Rate * len);
            var d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                phase += 2f * Mathf.PI * Mathf.Lerp(f0, f1, t / len) / Rate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * decay) * vol;
            }
            return Create(name, d);
        }

        static AudioClip Buzz(string name, float len, int seed)
        {
            int n = (int)(Rate * len);
            var d = new float[n];
            var r = new System.Random(seed);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float saw = Mathf.Repeat(t * 120f, 1f) * 2f - 1f;
                float crackle = r.NextDouble() < 0.08 ? (float)(r.NextDouble() * 2.0 - 1.0) : 0f;
                d[i] = (saw * 0.35f + crackle * 0.6f) * Mathf.Exp(-t * 4f);
            }
            return Create(name, d);
        }

        /// <summary>Two-syllable barked command: a buzzy glottal source through two moving formants.</summary>
        static AudioClip Voice(string name, int seed)
        {
            int n = (int)(Rate * 0.7f);
            var d = new float[n];
            var r = new System.Random(seed);
            float lp1 = 0f, lp2 = 0f, bp1 = 0f, bp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                bool syl2 = t > 0.32f;
                float st = syl2 ? t - 0.34f : t;
                float env = st < 0f ? 0f : Mathf.Min(1f, st * 40f) * Mathf.Exp(-st * (syl2 ? 4f : 6f));
                float f0 = (syl2 ? 150f : 175f) * (1f - st * 0.3f);
                float src = (Mathf.Repeat(t * f0, 1f) * 2f - 1f) + (float)(r.NextDouble() - 0.5) * 0.2f;
                float c1 = 2f * Mathf.PI * (syl2 ? 600f : 750f) / Rate, c2 = 2f * Mathf.PI * (syl2 ? 1100f : 1250f) / Rate;
                // crude resonators (state-variable style)
                lp1 += c1 * bp1; bp1 += c1 * (src - lp1 - 0.25f * bp1);
                lp2 += c2 * bp2; bp2 += c2 * (src - lp2 - 0.3f * bp2);
                d[i] = Mathf.Clamp((bp1 * 0.5f + bp2 * 0.35f) * env * 0.6f, -1f, 1f);
            }
            return Create(name, d);
        }

        static AudioClip Click(string name, float len, float f, int seed)
        {
            int n = (int)(Rate * len);
            var d = new float[n];
            var r = new System.Random(seed);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                d[i] = ((float)(r.NextDouble() * 2.0 - 1.0) * 0.4f + Mathf.Sin(2f * Mathf.PI * f * t) * 0.6f) * Mathf.Exp(-t * 120f);
            }
            return Create(name, d);
        }
    }

}
