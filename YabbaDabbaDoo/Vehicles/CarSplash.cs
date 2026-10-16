using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// Water splashing up around the rollers, in every game (from where the car is, so it needs nothing sent): a big splash where a
    /// roller drops into the water (off a bank, or landing a jump), and spray thrown up by the leading rollers while it drives on the
    /// water, more of it and bigger the faster it goes. The splash is the game's own (a raft hitting the water); the sound is made in
    /// code like the others. A dedicated server makes none of this.
    /// </summary>
    internal sealed class CarSplash
    {
        // The game's own splashes, the first one there is
        private static readonly string[] EffectNames = { "vfx_WaterImpact_Raft", "vfx_WaterImpact_Karve", "vfx_water_surface" };
        private static GameObject s_effect;
        private static bool s_looked;

        private const float SeenFrom = 90f;      // no further than this from the camera: nobody would see it
        private const float SprayFrom = 1.5f;    // metres per second on the water before it throws up spray
        private const float SplashLasts = 3f;    // seconds before a splash (and its ripples) is taken away

        private readonly FlintstoneCar m_car;
        private readonly bool[] m_wet = new bool[4];
        private readonly float[] m_next = new float[4];
        private WaterVolume m_water;

        internal CarSplash(FlintstoneCar car)
        {
            m_car = car;
        }

        /// <summary>
        /// Every frame: <paramref name="velocity"/> is how the car is moving (metres per second, world), <paramref name="speed"/> how
        /// fast along its nose (negative backing up).
        /// </summary>
        internal void Tick(Vector3 velocity, float speed, CarSound sound)
        {
            Transform t = m_car.transform;
            Camera camera = Utils.GetMainCamera();
            bool seen = camera != null && (camera.transform.position - t.position).sqrMagnitude < SeenFrom * SeenFrom;
            float radius = m_car.m_wheelRadius * t.lossyScale.y;
            float across = Mathf.Abs(speed);
            float fraction = Mathf.Clamp01(across / Mathf.Max(1f, m_car.TopSpeed));
            float sinking = -velocity.y;
            float sideways = new Vector2(velocity.x, velocity.z).magnitude;

            for (int i = 0; i < 4; i++)
            {
                if (m_car.m_singleTrack && i % 2 == 1)
                {
                    continue;   // (a bike: one splash for each wheel)
                }
                Vector3 axle = i < 2 ? m_car.FrontHub : m_car.BackHub;
                float side = m_car.m_singleTrack ? 0f : i % 2 == 0 ? 1f : -1f;
                Vector3 hub = t.TransformPoint(axle + Vector3.right * (side * m_car.m_halfTrack));
                float level = Floating.GetWaterLevel(hub, ref m_water);

                // In the water: its bottom under the surface, but not sunk under it altogether (no splash from the bottom of a lake)
                bool wet = level > hub.y - radius + 0.05f && level < hub.y + radius * 2f;
                bool was = m_wet[i];
                m_wet[i] = wet;
                if (!wet || !seen || Time.time < m_next[i])
                {
                    continue;
                }

                Vector3 point = new Vector3(hub.x, level, hub.z);
                if (!was && (sinking > 1.2f || sideways > 3f))
                {
                    // Into the water: a splash, bigger the harder it comes down or the faster it drives in
                    float strength = Mathf.Clamp01(Mathf.Max(sinking / 6f, sideways / 12f));
                    Splash(point, velocity, 0.7f + 0.6f * strength);
                    sound?.Splash(0.4f + 0.6f * strength);
                    m_next[i] = Time.time + 0.3f;
                }
                else if (across > SprayFrom && (i < 2) == (speed > 0f))
                {
                    // Driving on the water: the rollers in front throw up spray, out to their side
                    Splash(point + t.right * (side * 0.3f), velocity, 0.4f + 0.5f * fraction);
                    sound?.Splash(0.12f + 0.25f * fraction);
                    m_next[i] = Time.time + Mathf.Lerp(0.4f, 0.12f, fraction) * Random.Range(0.8f, 1.2f);
                }
            }
        }

        private static void Splash(Vector3 point, Vector3 velocity, float scale)
        {
            GameObject prefab = Effect();
            if (prefab == null)
            {
                return;
            }
            Vector3 heading = new Vector3(velocity.x, 0f, velocity.z);
            Quaternion rotation = heading.sqrMagnitude > 0.01f ? Quaternion.LookRotation(heading) : Quaternion.identity;
            GameObject splash = Object.Instantiate(prefab, point, rotation);
            splash.transform.localScale = prefab.transform.localScale * scale;

            // One splash, then gone. The game's own splash has a timer that only starts when the game's effect code starts it (or
            // when it is shared over the network), so made here it would stay for good, and its ripples go on spreading where it was.
            foreach (ParticleSystem particles in splash.GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.MainModule main = particles.main;
                main.loop = false;
            }
            Object.Destroy(splash, SplashLasts);
        }

        /// <summary>The game's splash, once the game has its prefabs; null if none of them is there (then it is only heard).</summary>
        private static GameObject Effect()
        {
            if (s_looked || ZNetScene.instance == null)
            {
                return s_effect;
            }
            s_looked = true;
            foreach (string name in EffectNames)
            {
                GameObject prefab = ZNetScene.instance.GetPrefab(name) ?? Jotunn.Managers.PrefabManager.Cache.GetPrefab<GameObject>(name);
                if (prefab != null && prefab.GetComponent<ZNetView>() == null)   // (one that is shared over the network can't be made here)
                {
                    s_effect = prefab;
                    return s_effect;
                }
            }
            Jotunn.Logger.LogWarning("[YabbaDabbaDoo] No water splash effect found: the car only sounds like it splashes.");
            return null;
        }
    }
}
