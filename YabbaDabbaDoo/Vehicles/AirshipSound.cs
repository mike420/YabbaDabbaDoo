using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// The airship's propeller sound (Assets/Sounds/helicopter-rotor.wav, built into the mod): from the propeller, behind the captain,
    /// while it spins. It plays faster (and higher) the faster the propeller spins, slower as it winds down, and fades in and out with it.
    ///
    /// The clip is a plain 16-bit PCM WAV, read straight from the mod's resources into an AudioClip: no file is written and no web
    /// request is used to load it.
    /// </summary>
    internal sealed class AirshipSound : IDisposable
    {
        private const string FileName = "helicopter-rotor.wav";
        private const float SlowPitch = 0.6f;   // how fast it plays at the propeller's slowest...
        private const float FastPitch = 1.5f;   // ...and at its fastest
        private const float Volume = 0.6f;

        private static AudioClip s_clip;
        private static bool s_tried;

        private readonly GameObject m_go;
        private readonly AudioSource m_source;

        /// <summary>Reads the clip from the mod (once), as the mod starts.</summary>
        internal static void Load()
        {
            if (s_tried)
            {
                return;
            }
            s_tried = true;
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                string resource = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(FileName, StringComparison.OrdinalIgnoreCase));
                if (resource == null)
                {
                    Jotunn.Logger.LogWarning("[YabbaDabbaDoo] The airship's propeller sound is not in the mod: the airship is silent.");
                    return;
                }
                using (Stream stream = assembly.GetManifestResourceStream(resource))
                {
                    s_clip = ReadWav(stream, "ydd_airship_propeller");
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not load the airship's propeller sound: " + ex.Message);
            }
        }

        /// <summary>A 16-bit PCM WAV (any channels, any rate) as an AudioClip.</summary>
        private static AudioClip ReadWav(Stream stream, string name)
        {
            using (BinaryReader reader = new BinaryReader(stream))
            {
                if (new string(reader.ReadChars(4)) != "RIFF")
                {
                    throw new InvalidDataException("not a WAV file");
                }
                reader.ReadInt32();
                if (new string(reader.ReadChars(4)) != "WAVE")
                {
                    throw new InvalidDataException("not a WAV file");
                }

                int channels = 0, rate = 0, bits = 0;
                while (stream.Position + 8 <= stream.Length)
                {
                    string id = new string(reader.ReadChars(4));
                    int size = reader.ReadInt32();
                    if (id == "fmt ")
                    {
                        short format = reader.ReadInt16();
                        channels = reader.ReadInt16();
                        rate = reader.ReadInt32();
                        reader.ReadInt32();   // byte rate
                        reader.ReadInt16();   // block align
                        bits = reader.ReadInt16();
                        if (format != 1 || bits != 16)
                        {
                            throw new InvalidDataException("only 16-bit PCM WAV is supported");
                        }
                        reader.BaseStream.Seek(size - 16, SeekOrigin.Current);
                    }
                    else if (id == "data")
                    {
                        if (channels == 0)
                        {
                            throw new InvalidDataException("WAV data before its format");
                        }
                        byte[] bytes = reader.ReadBytes(size);
                        float[] samples = new float[bytes.Length / 2];
                        for (int i = 0; i < samples.Length; i++)
                        {
                            samples[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;
                        }
                        // (filled through the reader as it is made: SetData has an overload taking a span, which this build can't see)
                        int read = 0;
                        return AudioClip.Create(name, samples.Length / channels, channels, rate, false, data =>
                        {
                            int count = Mathf.Min(data.Length, samples.Length - read);
                            Array.Copy(samples, read, data, 0, count);
                            read += count;
                        });
                    }
                    else
                    {
                        reader.BaseStream.Seek(size + (size & 1), SeekOrigin.Current);   // (chunks are padded to even sizes)
                    }
                }
                throw new InvalidDataException("no audio data in the WAV file");
            }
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
                m_source.clip = s_clip;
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
