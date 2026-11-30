using System;
using System.Collections.Generic;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// The car's sounds, made in code (no sound files): a one-cylinder engine thump that climbs through four gears, the roll of the
    /// rollers on the ground (louder with speed), a squeal in hard corners, and a thump on landing a jump. They go through the game's
    /// own mixer so its volume settings apply. A dedicated server makes none of this.
    ///
    /// From the VehicleSound of Quad's Four Wheelers (github.com/HardHeadHackerHead/valheim-mods, MIT).
    /// </summary>
    internal sealed class CarSound : IDisposable
    {
        private static AudioClip s_engineClip, s_rollClip, s_skidClip, s_thudClip, s_hornClip, s_beepClip, s_splashClip;
        private static UnityEngine.Audio.AudioMixerGroup s_mixer;
        private static int s_mixerTries;
        // (AudioClip.SetData has an overload the build can't see the types of: called by name)
        private static readonly System.Reflection.MethodInfo SetData = typeof(AudioClip).GetMethod("SetData", new[] { typeof(float[]), typeof(int) });

        private readonly GameObject m_go;
        private AudioSource m_engine, m_roll, m_skid, m_horn, m_beep, m_hits;
        private float m_rev;
        private int m_gear;
        private bool m_honking;
        private readonly VehicleSettings m_settings;
        private readonly float m_hornPitch;
        private string m_hornChoice;   // the horn sound it has now (its vehicle's Horn Sound setting, when it last looked)
        private bool m_recorded;       // one of the bundle's horns, not the one made in code

        /// <summary>The Horn Sound setting's choices: the horn made in code, or one of the bundle's sfx_horn_01_ydd to sfx_horn_06_ydd.</summary>
        internal const string BuiltInHorn = "Built-in";
        internal static readonly string[] HornChoices = { BuiltInHorn, "Horn 1", "Horn 2", "Horn 3", "Horn 4", "Horn 5", "Horn 6" };
        private static readonly Dictionary<string, AudioClip> s_recordedHorns = new Dictionary<string, AudioClip>();

        /// <param name="hornPitch">How high the horn made in code and the reversing beep sound (1: the car's; the bike's are higher, and beep quicker).</param>
        /// <param name="settings">Its vehicle's settings: the horn sound it uses.</param>
        internal CarSound(Transform root, float hornPitch = 1f, VehicleSettings settings = null)
        {
            m_settings = settings;
            m_hornPitch = hornPitch;
            m_go = new GameObject("Sounds");
            m_go.transform.SetParent(root, false);
            m_go.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            try
            {
                m_engine = Make("Engine", EngineClip());
                m_roll = Make("Roll", RollClip());
                m_skid = Make("Skid", SkidClip());
                m_horn = Make("Horn", HornClip());
                m_horn.maxDistance = 80f;   // a horn carries
                m_horn.pitch = hornPitch;
                m_beep = Make("Beep", BeepClip());
                m_beep.maxDistance = 40f;
                m_beep.pitch = hornPitch;
                m_hits = Make("Hits", null);   // one-offs (a landing, a splash), at full volume: their own loudness is in the call
                m_hits.loop = false;
                m_hits.volume = 1f;
            }
            catch (Exception e)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] No car sounds: " + e.Message);
            }
        }

        private AudioSource Make(string name, AudioClip clip)
        {
            AudioSource s = m_go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.volume = 0f;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 4f;
            s.maxDistance = 45f;
            s.dopplerLevel = 0.3f;
            UseGameMixer(s);
            return s;
        }

        /// <summary>The game's sound effects mixer (its volume setting applies), found from any of its own sounds; tried a few times only.</summary>
        internal static void UseGameMixer(AudioSource s)
        {
            if (s_mixer == null && s_mixerTries++ < 20)
            {
                foreach (AudioSource like in Resources.FindObjectsOfTypeAll<AudioSource>())
                {
                    if (like != null && like.outputAudioMixerGroup != null)
                    {
                        s_mixer = like.outputAudioMixerGroup;
                        break;
                    }
                }
            }
            if (s_mixer != null)
            {
                s.outputAudioMixerGroup = s_mixer;
            }
        }

        /// <summary>
        /// Every frame: the engine climbs through four gears (the revs fall back at each change), the rollers roll louder with speed and
        /// squeal when cornering hard (<paramref name="slip"/>: 0 to 1).
        /// </summary>
        internal void Tick(bool driven, float speedFraction, bool grounded, float slip)
        {
            float dt = Time.deltaTime;
            if (m_engine != null)
            {
                float g = speedFraction * 4.2f;
                int gear = Mathf.Min(3, (int)g);
                float inGear = Mathf.Clamp01(g - gear);
                if (driven && gear > m_gear)
                {
                    m_rev = Mathf.Max(0.1f, m_rev - 0.3f);   // a gear change: the revs drop, then climb again
                }
                m_gear = driven ? gear : 0;
                float target = driven ? 0.2f + 0.8f * inGear : 0f;
                m_rev = Mathf.MoveTowards(m_rev, target, dt * (target > m_rev ? 2.4f : 1.2f));
                float vol = driven ? (0.14f + 0.4f * m_rev) * MainConfig.engineVolume.Value : 0f;
                m_engine.volume = Mathf.MoveTowards(m_engine.volume, vol, dt * 0.8f);
                m_engine.pitch = 0.7f + 1.6f * m_rev + Mathf.Sin(Time.time * 6.1f) * 0.015f;
                Run(m_engine);
            }
            if (m_roll != null)
            {
                float vol = grounded ? Mathf.Clamp01(speedFraction * 1.6f) * 0.3f : 0f;
                m_roll.volume = Mathf.MoveTowards(m_roll.volume, vol, dt * 1.2f);
                m_roll.pitch = 0.75f + 0.7f * speedFraction;
                Run(m_roll);
            }
            if (m_skid != null)
            {
                float vol = grounded ? slip * 0.35f : 0f;
                m_skid.volume = Mathf.MoveTowards(m_skid.volume, vol, dt * 3f);
                m_skid.pitch = 0.9f + 0.3f * speedFraction;
                Run(m_skid);
            }
        }

        /// <summary>The horn on or off (it swells in and dies away quickly rather than clicking).</summary>
        internal void Horn(bool on) => m_honking = on;

        /// <summary>
        /// Every frame, whether the car is driven or not. The horn made in code swells in while the key is held and dies away when it is
        /// let go; one of the bundle's plays from the start when the key goes down, over again while it is held, and to its end once let go.
        /// </summary>
        internal void TickHorn()
        {
            if (m_horn == null)
            {
                return;
            }
            ChooseHorn();
            float full = 0.6f * MainConfig.hornVolume.Value;
            if (!m_recorded)
            {
                float target = m_honking ? full : 0f;
                m_horn.volume = Mathf.MoveTowards(m_horn.volume, target, Time.deltaTime * (m_honking ? 12f : 8f));
                Run(m_horn);
                return;
            }
            m_horn.volume = full;
            if (full <= 0.001f)
            {
                m_horn.Stop();
            }
            else if (m_honking)
            {
                m_horn.loop = true;
                if (!m_horn.isPlaying)
                {
                    m_horn.time = 0f;
                    m_horn.Play();
                }
            }
            else
            {
                m_horn.loop = false;   // (let go: it plays to the end, and stops there)
            }
        }

        /// <summary>The horn sound from its vehicle's setting, swapped in when that setting changes (it may, while the game runs).</summary>
        private void ChooseHorn()
        {
            string choice = m_settings?.HornSound?.Value ?? BuiltInHorn;
            if (choice == m_hornChoice)
            {
                return;
            }
            m_hornChoice = choice;
            AudioClip recorded = RecordedHorn(choice);
            m_recorded = recorded != null;
            m_horn.Stop();
            m_horn.volume = 0f;
            m_horn.clip = recorded != null ? recorded : HornClip();
            m_horn.pitch = m_recorded ? 1f : m_hornPitch;   // (a recording plays as it is: higher it would only sound sped up)
            m_horn.loop = true;
        }

        /// <summary>The bundle's horn for a choice of "Horn 1" to "Horn 6" (its sfx_horn_0N_ydd's sound); null for the one made in code.</summary>
        private static AudioClip RecordedHorn(string choice)
        {
            if (string.IsNullOrEmpty(choice) || !choice.StartsWith("Horn ") || !int.TryParse(choice.Substring(5), out int number))
            {
                return null;
            }
            if (s_recordedHorns.TryGetValue(choice, out AudioClip known))
            {
                return known;
            }
            AudioClip clip = null;
            string prefab = "sfx_horn_" + number.ToString("00") + "_ydd";
            try
            {
                GameObject sfx = YabbaDabbaDooMod.ydd != null ? YabbaDabbaDooMod.ydd.LoadAsset<GameObject>(prefab) : null;
                ZSFX zsfx = sfx != null ? sfx.GetComponent<ZSFX>() : null;
                if (zsfx != null && zsfx.m_audioClips != null && zsfx.m_audioClips.Length > 0)
                {
                    clip = zsfx.m_audioClips[0];
                }
                else if (sfx != null && sfx.GetComponent<AudioSource>() != null)
                {
                    clip = sfx.GetComponent<AudioSource>().clip;
                }
            }
            catch (Exception e)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not load " + prefab + ": " + e.Message);
            }
            if (clip == null)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] No sound in the asset bundle for the horn \"" + choice + "\" (" + prefab + "): the built-in horn is used.");
            }
            s_recordedHorns[choice] = clip;
            return clip;
        }

        /// <summary>
        /// Every frame: the reversing beep while it backs up. Each time it starts backing up the beeping starts from the top (a beep at
        /// once, not part way through a pause); it stops when it does.
        /// </summary>
        internal void TickBeep(bool reversing)
        {
            if (m_beep == null)
            {
                return;
            }
            float volume = 0.45f * MainConfig.reverseBeepVolume.Value;
            if (reversing && volume > 0.001f)
            {
                m_beep.volume = volume;
                if (!m_beep.isPlaying)
                {
                    m_beep.time = 0f;
                    m_beep.Play();
                }
            }
            else if (m_beep.isPlaying)
            {
                m_beep.Stop();
            }
        }

        /// <summary>A landing after a jump: a thump, louder for a harder landing.</summary>
        internal void Thud(float strength)
        {
            if (m_hits == null)
            {
                return;
            }
            try
            {
                m_hits.PlayOneShot(ThudClip(), Mathf.Clamp01(strength));
            }
            catch (Exception)
            {
            }
        }

        /// <summary>A splash of water, louder for a bigger one (0 to 1); each a little higher or lower so the spray doesn't repeat itself.</summary>
        internal void Splash(float strength)
        {
            if (m_hits == null)
            {
                return;
            }
            try
            {
                m_hits.pitch = UnityEngine.Random.Range(0.8f, 1.2f);
                m_hits.PlayOneShot(SplashClip(), Mathf.Clamp01(strength) * 0.7f);
            }
            catch (Exception)
            {
            }
        }

        private static void Run(AudioSource s)
        {
            if (s.volume > 0.001f && !s.isPlaying)
            {
                s.Play();
            }
            else if (s.volume <= 0.001f && s.isPlaying)
            {
                s.Stop();
            }
        }

        public void Dispose()
        {
            if (m_go != null)
            {
                UnityEngine.Object.Destroy(m_go);
            }
        }

        /// <summary>A second of a one-cylinder four-stroke: 26 slow thumps, each a low tone and a puff of noise dying away, softened. Loops cleanly (whole thumps); the pitch sets how fast it runs.</summary>
        private static AudioClip EngineClip()
        {
            if (s_engineClip != null)
            {
                return s_engineClip;
            }
            const int rate = 44100, firings = 26, per = rate / firings, n = per * firings;
            float[] data = new float[n];
            System.Random rnd = new System.Random(11);
            for (int f = 0; f < firings; f++)
            {
                float amp = 0.8f + 0.2f * (float)rnd.NextDouble(), tone = 88f + 14f * (float)rnd.NextDouble();
                for (int i = 0; i < per; i++)
                {
                    float t = i / (float)rate, env = Mathf.Exp(-t / 0.014f);
                    float noise = (float)rnd.NextDouble() * 2f - 1f;
                    data[f * per + i] = amp * env * (0.8f * Mathf.Sin(2f * Mathf.PI * tone * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * tone * t) + 0.3f * noise);
                }
            }
            float lp = 0f, lp2 = 0f, peak = 0.001f;
            for (int k = 0; k < n; k++)
            {
                data[k] += 0.12f * Mathf.Sin(2f * Mathf.PI * firings * k / rate);
                lp += (data[k] - lp) * 0.25f;
                lp2 += (lp - lp2) * 0.3f;
                data[k] = lp2;
                peak = Mathf.Max(peak, Mathf.Abs(lp2));
            }
            for (int k = 0; k < n; k++)
            {
                data[k] *= 0.8f / peak;
            }
            s_engineClip = AudioClip.Create("ydd_car_engine", n, 1, rate, false);
            SetData.Invoke(s_engineClip, new object[] { data, 0 });
            return s_engineClip;
        }

        /// <summary>A second of squeal: noise with the low and high ends taken off (a band round a kilohertz), loops cleanly.</summary>
        private static AudioClip SkidClip()
        {
            if (s_skidClip != null)
            {
                return s_skidClip;
            }
            const int rate = 22050, n = rate * 2, fade = 2000;
            float[] data = new float[n];
            System.Random rnd = new System.Random(9);
            float lo = 0f, lo2 = 0f, peak = 0.001f;
            for (int k = 0; k < n; k++)
            {
                float white = (float)rnd.NextDouble() * 2f - 1f;
                lo += (white - lo) * 0.5f;          // the top end off
                lo2 += (white - lo2) * 0.08f;       // the low end, taken away again
                data[k] = (lo - lo2) * (0.75f + 0.25f * Mathf.Sin(k * 0.0031f));
                peak = Mathf.Max(peak, Mathf.Abs(data[k]));
            }
            for (int k = 0; k < fade; k++)
            {
                float a = k / (float)fade;
                data[k] = data[k] * a + data[n - fade + k] * (1f - a);
            }
            float[] cut = new float[n - fade];
            Array.Copy(data, fade, cut, 0, n - fade);
            for (int k = 0; k < cut.Length; k++)
            {
                cut[k] *= 0.8f / peak;
            }
            s_skidClip = AudioClip.Create("ydd_car_skid", n - fade, 1, rate, false);
            SetData.Invoke(s_skidClip, new object[] { cut, 0 });
            return s_skidClip;
        }

        /// <summary>A short low thump: a sine that falls from 90 to 40 Hz with a puff of noise, dying away in a third of a second.</summary>
        private static AudioClip ThudClip()
        {
            if (s_thudClip != null)
            {
                return s_thudClip;
            }
            const int rate = 22050, n = rate / 3;
            float[] data = new float[n];
            System.Random rnd = new System.Random(3);
            float phase = 0f, lp = 0f;
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)rate, env = Mathf.Exp(-t / 0.07f);
                float freq = Mathf.Lerp(90f, 40f, Mathf.Clamp01(t / 0.2f));
                phase += 2f * Mathf.PI * freq / rate;
                lp += (((float)rnd.NextDouble() * 2f - 1f) - lp) * 0.25f;
                data[k] = env * (0.9f * Mathf.Sin(phase) + 0.5f * lp);
            }
            s_thudClip = AudioClip.Create("ydd_car_thud", n, 1, rate, false);
            SetData.Invoke(s_thudClip, new object[] { data, 0 });
            return s_thudClip;
        }

        /// <summary>
        /// Half a second of a splash: a hiss of noise that bursts in and washes away (bright at first, duller as it goes), with a few
        /// falling droplet blips in it.
        /// </summary>
        private static AudioClip SplashClip()
        {
            if (s_splashClip != null)
            {
                return s_splashClip;
            }
            const int rate = 22050, n = rate / 2;
            float[] data = new float[n];
            System.Random rnd = new System.Random(5);
            float lp = 0f, lp2 = 0f;
            float[] dropAt = { 0.06f, 0.11f, 0.17f, 0.24f, 0.31f };
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)rate;
                float env = Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t / 0.12f);
                float noise = (float)rnd.NextDouble() * 2f - 1f;
                float bright = Mathf.Lerp(0.6f, 0.15f, Mathf.Clamp01(t / 0.3f));   // the filter closes as it dies away
                lp += (noise - lp) * bright;
                lp2 += (lp - lp2) * 0.08f;
                float s = env * (0.7f * (lp - lp2) + 0.5f * lp2);
                foreach (float at in dropAt)
                {
                    float d = t - at;
                    if (d > 0f && d < 0.04f)
                    {
                        float freq = Mathf.Lerp(1400f, 700f, d / 0.04f);
                        s += 0.25f * Mathf.Exp(-d / 0.012f) * Mathf.Sin(2f * Mathf.PI * freq * d);
                    }
                }
                data[k] = s;
            }
            s_splashClip = AudioClip.Create("ydd_car_splash", n, 1, rate, false);
            SetData.Invoke(s_splashClip, new object[] { data, 0 });
            return s_splashClip;
        }

        /// <summary>
        /// A second of a two-tone car horn: two buzzy notes a major third apart (a square-ish wave each, softened), every partial a whole
        /// number of cycles a second so it loops without a click.
        /// </summary>
        private static AudioClip HornClip()
        {
            if (s_hornClip != null)
            {
                return s_hornClip;
            }
            const int rate = 44100, n = rate;
            float[] data = new float[n];
            float lp = 0f, peak = 0.001f;
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)rate;
                float sample = 0f;
                foreach (float tone in new[] { 400f, 500f })
                {
                    for (int h = 1; h <= 7; h += 2)   // odd harmonics: the reedy buzz of a horn
                    {
                        sample += Mathf.Sin(2f * Mathf.PI * tone * h * t) / h;
                    }
                }
                lp += (sample - lp) * 0.45f;   // the harshest top taken off
                data[k] = lp;
            }
            for (int pass = 0; pass < 2; pass++)
            {
                for (int k = 0; k < n; k++)
                {
                    if (pass == 0)
                    {
                        peak = Mathf.Max(peak, Mathf.Abs(data[k]));
                    }
                    else
                    {
                        data[k] *= 0.8f / peak;
                    }
                }
            }
            s_hornClip = AudioClip.Create("ydd_car_horn", n, 1, rate, false);
            SetData.Invoke(s_hornClip, new object[] { data, 0 });
            return s_hornClip;
        }

        /// <summary>
        /// A second of reversing beep: a half-second beep at 1 kHz (a pure tone with a touch of its third harmonic, so it cuts through the
        /// engine), eased in and out so it doesn't click, then silence. Looped, it beeps once a second.
        /// </summary>
        private static AudioClip BeepClip()
        {
            if (s_beepClip != null)
            {
                return s_beepClip;
            }
            const int rate = 44100, n = rate, beep = rate / 2, edge = rate / 200;
            float[] data = new float[n];
            for (int k = 0; k < beep; k++)
            {
                float t = k / (float)rate;
                float envelope = Mathf.Min(1f, Mathf.Min(k, beep - k) / (float)edge);
                data[k] = 0.8f * envelope * (0.85f * Mathf.Sin(2f * Mathf.PI * 1000f * t) + 0.15f * Mathf.Sin(2f * Mathf.PI * 3000f * t));
            }
            s_beepClip = AudioClip.Create("ydd_car_beep", n, 1, rate, false);
            SetData.Invoke(s_beepClip, new object[] { data, 0 });
            return s_beepClip;
        }

        /// <summary>Two seconds of rolling on dirt: softened noise, the end faded into the start so it loops without a click.</summary>
        private static AudioClip RollClip()
        {
            if (s_rollClip != null)
            {
                return s_rollClip;
            }
            const int rate = 22050, n = rate * 2, fade = 2000;
            float[] data = new float[n];
            System.Random rnd = new System.Random(5);
            float lp = 0f, lp2 = 0f, peak = 0.001f;
            for (int k = 0; k < n; k++)
            {
                lp += (((float)rnd.NextDouble() * 2f - 1f) - lp) * 0.18f;
                lp2 += (lp - lp2) * 0.4f;
                data[k] = lp2;
            }
            for (int k = 0; k < fade; k++)
            {
                float a = k / (float)fade;
                data[k] = data[k] * a + data[n - fade + k] * (1f - a);
            }
            for (int k = 0; k < n; k++)
            {
                peak = Mathf.Max(peak, Mathf.Abs(data[k]));
            }
            for (int k = 0; k < n; k++)
            {
                data[k] *= 0.8f / peak;
            }
            s_rollClip = AudioClip.Create("ydd_car_roll", n - fade, 1, rate, false);
            float[] cut = new float[n - fade];
            Array.Copy(data, fade, cut, 0, n - fade);
            SetData.Invoke(s_rollClip, new object[] { cut, 0 });
            return s_rollClip;
        }
    }
}
