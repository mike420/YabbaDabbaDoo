using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Networking;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// The airship's propeller sound (Assets/Sounds/helicopter-rotor.ogg, built into the mod): from the propeller, behind the captain,
    /// while it spins. It plays faster (and higher) the faster the propeller spins, slower as it winds down, and fades in and out with it.
    ///
    /// Unity can only read an Ogg file from disk, so the clip is written to BepInEx's cache once and loaded from there when the mod starts.
    /// </summary>
    internal sealed class AirshipSound : IDisposable
    {
        private const string FileName = "helicopter-rotor.ogg";
        private const float SlowPitch = 0.6f;   // how fast it plays at the propeller's slowest...
        private const float FastPitch = 1.5f;   // ...and at its fastest
        private const float Volume = 0.6f;

        private static AudioClip s_clip;
        private static bool s_loading;

        private readonly GameObject m_go;
        private readonly AudioSource m_source;

        /// <summary>Starts loading the clip (once), as the mod starts.</summary>
        internal static void Load(MonoBehaviour host)
        {
            if (s_clip != null || s_loading || host == null)
            {
                return;
            }
            s_loading = true;
            host.StartCoroutine(LoadClip());
        }

        private static IEnumerator LoadClip()
        {
            string path = null;
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                string resource = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(FileName, StringComparison.OrdinalIgnoreCase));
                if (resource == null)
                {
                    Jotunn.Logger.LogWarning("[YabbaDabbaDoo] The airship's propeller sound is not in the mod: the airship is silent.");
                    yield break;
                }
                string folder = Path.Combine(BepInEx.Paths.CachePath, YabbaDabbaDooMod.PluginName);
                Directory.CreateDirectory(folder);
                path = Path.Combine(folder, FileName);
                using (Stream stream = assembly.GetManifestResourceStream(resource))
                using (FileStream file = File.Create(path))
                {
                    stream.CopyTo(file);
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not write the airship's propeller sound to the cache: " + ex.Message);
                s_loading = false;
                yield break;
            }

            using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not load the airship's propeller sound: " + request.error);
                }
                else
                {
                    s_clip = DownloadHandlerAudioClip.GetContent(request);
                    if (s_clip != null)
                    {
                        s_clip.name = "ydd_airship_propeller";
                    }
                }
            }
            s_loading = false;
        }

        /// <param name="at">Where it comes from: the propeller's pivot, or a point behind the captain's seat.</param>
        internal AirshipSound(Transform parent, Vector3 at)
        {
            m_go = new GameObject("ydd_propeller_sound");
            m_go.transform.SetParent(parent, false);
            m_go.transform.position = at;
            m_source = m_go.AddComponent<AudioSource>();
            m_source.loop = true;
            m_source.playOnAwake = false;
            m_source.volume = 0f;
            m_source.spatialBlend = 1f;
            m_source.rolloffMode = AudioRolloffMode.Linear;
            m_source.minDistance = 4f;
            m_source.maxDistance = 50f;
            m_source.dopplerLevel = 0.3f;
            CarSound.UseGameMixer(m_source);
        }

        /// <summary>
        /// Every frame: <paramref name="spin"/> is how fast the propeller turns now, as a share of its fastest (0: still, silent); it fades
        /// in over the first part of its spin-up (<paramref name="audible"/>: the share it is fully heard from).
        /// </summary>
        internal void Tick(float spin, float audible)
        {
            if (m_source == null)
            {
                return;
            }
            if (m_source.clip == null && s_clip != null)
            {
                m_source.clip = s_clip;   // (loaded after this airship was)
            }
            spin = Mathf.Clamp01(spin);
            m_source.volume = Volume * MainConfig.engineVolume.Value * Mathf.Clamp01(spin / Mathf.Max(0.01f, audible));
            m_source.pitch = Mathf.Lerp(SlowPitch, FastPitch, spin);
            if (m_source.clip != null && m_source.volume > 0.001f && !m_source.isPlaying)
            {
                m_source.time = UnityEngine.Random.Range(0f, m_source.clip.length * 0.9f);   // (two airships side by side don't play in step)
                m_source.Play();
            }
            else if (m_source.volume <= 0.001f && m_source.isPlaying)
            {
                m_source.Stop();
            }
        }

        public void Dispose()
        {
            if (m_go != null)
            {
                UnityEngine.Object.Destroy(m_go);
            }
        }
    }
}
