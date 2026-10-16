using System;
using System.Collections.Generic;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// A wake on the water behind the car, in every game (from where it is, so it needs nothing sent): a strip of foam from each
    /// trailing roller (the back ones, the front ones backing up), narrow where it leaves the roller, spreading out and fading away as
    /// it ages. Each strip is a mesh built here every frame from the points the roller has passed, each dropped after a few seconds: so
    /// it fades where it lies whatever the car does next (stops, leaves the water, drives off). The foam is made in code and drawn with
    /// the bundle's own particle glass (the lights' glow). A dedicated server makes none of this.
    /// </summary>
    internal sealed class CarWake : IDisposable
    {
        private const float Lasts = 3f;          // seconds a stretch of wake stays on the water
        private const float StartsAt = 0.8f;     // metres per second on the water before it leaves a wake
        private const float StopsAt = 0.5f;      // and below this it stops again (a little either way: no flicker)
        private const float Spacing = 0.3f;      // metres between the points of a strip
        private const float FoamRepeat = 4f;     // metres along the wake before the foam picture repeats
        private const float SeenFrom = 120f;     // no further than this from the camera
        private const int MostPoints = 160;

        private static Material s_material;

        private struct Point
        {
            public Vector3 At;
            public Vector3 Side;    // across the wake, flat
            public float Born;
            public float Along;     // metres of wake before it (the foam stays put on the water)
        }

        private sealed class Strip
        {
            public readonly List<Point> Points = new List<Point>();
            public GameObject Holder;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public Point Head;      // the roller itself, while it leaves a wake
            public bool Emitting;
        }

        private readonly FlintstoneCar m_car;
        private readonly Strip[] m_strips = new Strip[2];
        private readonly float m_width;
        private bool m_frontTrails;   // which rollers the wake comes from (it changes when it backs up)
        private bool m_moving;
        private WaterVolume m_water;

        // (reused while building the meshes)
        private static readonly List<Vector3> s_vertices = new List<Vector3>();
        private static readonly List<Vector2> s_uvs = new List<Vector2>();
        private static readonly List<Color32> s_colours = new List<Color32>();
        private static readonly List<int> s_triangles = new List<int>();

        internal CarWake(FlintstoneCar car)
        {
            m_car = car;
            m_width = Mathf.Max(0.5f, car.m_wheelRadius * 4f * car.transform.lossyScale.x);
            Material material = WakeMaterial(car);
            for (int i = 0; i < m_strips.Length; i++)
            {
                Strip strip = new Strip { Holder = new GameObject("ydd_wake") };
                strip.Mesh = new Mesh { name = "ydd_wake" };
                strip.Mesh.MarkDynamic();
                strip.Holder.AddComponent<MeshFilter>().sharedMesh = strip.Mesh;
                strip.Renderer = strip.Holder.AddComponent<MeshRenderer>();
                strip.Renderer.sharedMaterial = material;
                strip.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                strip.Renderer.receiveShadows = false;
                strip.Renderer.enabled = false;
                m_strips[i] = strip;
            }
        }

        /// <summary>Every frame: <paramref name="velocity"/> is how the car is moving (metres per second, world), <paramref name="speed"/> how fast along its nose.</summary>
        internal void Tick(Vector3 velocity, float speed)
        {
            Transform t = m_car.transform;
            float now = Time.time;
            Camera camera = Utils.GetMainCamera();
            bool seen = camera != null && (camera.transform.position - t.position).sqrMagnitude < SeenFrom * SeenFrom;
            float flatSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            m_moving = flatSpeed > (m_moving ? StopsAt : StartsAt);
            float radius = m_car.m_wheelRadius * t.lossyScale.y;

            // From the rollers at the back, or at the front while it backs up (a new wake: the old one would cut across under the car)
            bool front = speed < -0.3f || (m_frontTrails && speed < 0.3f);
            if (front != m_frontTrails)
            {
                m_frontTrails = front;
                Clear();
            }
            Vector3 axle = front ? m_car.FrontHub : m_car.BackHub;
            Vector3 across = Vector3.ProjectOnPlane(t.right, Vector3.up);
            across = across.sqrMagnitude > 0.01f ? across.normalized : Vector3.right;

            for (int i = 0; i < m_strips.Length; i++)
            {
                Strip strip = m_strips[i];
                if (m_car.m_singleTrack && i == 1)
                {
                    strip.Points.Clear();   // (a bike: one wake, from its one wheel)
                    strip.Emitting = false;
                    strip.Renderer.enabled = false;
                    continue;
                }
                float side = m_car.m_singleTrack ? 0f : i == 0 ? 1f : -1f;
                Vector3 hub = t.TransformPoint(axle + Vector3.right * (side * m_car.m_halfTrack));
                float level = Floating.GetWaterLevel(hub, ref m_water);
                bool wet = level > hub.y - radius + 0.05f && level < hub.y + radius * 2f;
                bool emit = wet && m_moving;
                Vector3 at = new Vector3(hub.x, level + 0.08f, hub.z);   // (just above the surface, over the little waves)

                // The oldest have faded: gone
                int old = 0;
                while (old < strip.Points.Count && now - strip.Points[old].Born > Lasts)
                {
                    old++;
                }
                if (old > 0)
                {
                    strip.Points.RemoveRange(0, old);
                }

                if (emit)
                {
                    int count = strip.Points.Count;
                    if (!strip.Emitting || count == 0)
                    {
                        // A fresh start: not joined to where the last wake ended (that one is left to fade where it lies)
                        strip.Points.Clear();
                        strip.Points.Add(new Point { At = at, Side = across, Born = now, Along = 0f });
                    }
                    else
                    {
                        Point last = strip.Points[count - 1];
                        float step = Vector3.Distance(last.At, at);
                        if (step >= Spacing)
                        {
                            strip.Points.Add(new Point { At = at, Side = across, Born = now, Along = last.Along + step });
                            if (strip.Points.Count > MostPoints)
                            {
                                strip.Points.RemoveAt(0);
                            }
                        }
                    }
                    Point newest = strip.Points[strip.Points.Count - 1];
                    strip.Head = new Point { At = at, Side = across, Born = now, Along = newest.Along + Vector3.Distance(newest.At, at) };
                }
                strip.Emitting = emit;

                bool show = seen && strip.Points.Count + (emit ? 1 : 0) >= 2;
                strip.Renderer.enabled = show;
                if (show)
                {
                    Build(strip, now);
                }
            }
        }

        /// <summary>The strip's mesh: two edges along its points, wider and fainter the older each is.</summary>
        private void Build(Strip strip, float now)
        {
            s_vertices.Clear();
            s_uvs.Clear();
            s_colours.Clear();
            s_triangles.Clear();
            int count = strip.Points.Count + (strip.Emitting ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                Point p = i < strip.Points.Count ? strip.Points[i] : strip.Head;
                float age = Mathf.Clamp01((now - p.Born) / Lasts);
                float half = m_width * (0.25f + 0.75f * age) * 0.5f;
                // Fades in just behind the roller, then away to nothing
                float alpha = 0.75f * Mathf.Clamp01(age / 0.05f) * Mathf.Pow(1f - age, 1.3f);
                Color32 colour = new Color32(240, 245, 255, (byte)(alpha * 255f));
                s_vertices.Add(p.At + p.Side * half);
                s_vertices.Add(p.At - p.Side * half);
                float u = p.Along / FoamRepeat;
                s_uvs.Add(new Vector2(u, 0f));
                s_uvs.Add(new Vector2(u, 1f));
                s_colours.Add(colour);
                s_colours.Add(colour);
                if (i > 0)
                {
                    int a = (i - 1) * 2;
                    s_triangles.Add(a);
                    s_triangles.Add(a + 2);
                    s_triangles.Add(a + 1);
                    s_triangles.Add(a + 1);
                    s_triangles.Add(a + 2);
                    s_triangles.Add(a + 3);
                }
            }
            Mesh mesh = strip.Mesh;
            mesh.Clear();
            mesh.SetVertices(s_vertices);
            mesh.SetUVs(0, s_uvs);
            mesh.SetColors(s_colours);
            mesh.SetTriangles(s_triangles, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>The car was moved (or the wake changed ends): no wake from where it was.</summary>
        internal void Clear()
        {
            foreach (Strip strip in m_strips)
            {
                strip.Points.Clear();
                strip.Emitting = false;
                if (strip.Renderer != null)
                {
                    strip.Renderer.enabled = false;
                }
            }
        }

        public void Dispose()
        {
            foreach (Strip strip in m_strips)
            {
                if (strip.Holder != null)
                {
                    UnityEngine.Object.Destroy(strip.Holder);
                }
                if (strip.Mesh != null)
                {
                    UnityEngine.Object.Destroy(strip.Mesh);
                }
            }
        }

        /// <summary>
        /// See-through foam: a copy of the bundle's particle glass (the lights' glow: the game strips shaders it doesn't use, and the bundle
        /// brings this one) with streaky foam painted in, drawn after the water.
        /// </summary>
        private static Material WakeMaterial(FlintstoneCar car)
        {
            if (s_material != null)
            {
                return s_material;
            }
            s_material = Glass(car);
            s_material.name = "ydd_wake";
            s_material.mainTexture = FoamTexture();
            s_material.renderQueue = 3100;   // after the water, or the water would draw over it
            return s_material;
        }

        /// <summary>A new copy of the bundle's see-through particle glass (or the nearest the game has), its tint set to show colours as given.</summary>
        internal static Material Glass(FlintstoneCar car)
        {
            Material material;
            Material basis = null;
            foreach (ParticleSystemRenderer glow in car.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (basis == null && glow.sharedMaterial != null && glow.sharedMaterial.shader != null && glow.sharedMaterial.shader.name.Contains("Particles"))
                {
                    basis = glow.sharedMaterial;
                }
            }
            if (basis != null)
            {
                material = new Material(basis);
            }
            else
            {
                Shader shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Sprites/Default");
                material = new Material(shader);
            }
            if (material.HasProperty("_TintColor"))
            {
                material.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));   // (this glass doubles what it is given)
            }
            return material;
        }

        /// <summary>
        /// Foam, along the wake (across the picture, repeating without a seam) and across it (down the picture): clumpy streaks, thicker
        /// at the two edges of the wake than down its middle, and soft at the very edges.
        /// </summary>
        private static Texture2D FoamTexture()
        {
            const int w = 128, h = 32;
            System.Random rnd = new System.Random(11);
            float[,] coarse = Grid(rnd, 8, 4), fine = Grid(rnd, 32, 8);
            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float edges = Mathf.Pow(Mathf.Sin(Mathf.PI * v), 0.5f);              // soft at the very edges
                float ridge = 0.55f + 0.45f * Mathf.Pow(Mathf.Abs(v * 2f - 1f), 1.5f); // thicker towards them
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float foam = 0.6f * Sample(coarse, u, v) + 0.4f * Sample(fine, u, v);
                    foam = Mathf.Clamp01((foam - 0.25f) * 1.8f);
                    float a = Mathf.Clamp01(edges * ridge * (0.25f + 0.75f * foam));
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, true);
            texture.name = "ydd_foam";
            texture.SetPixels32(pixels);
            texture.wrapModeU = TextureWrapMode.Repeat;
            texture.wrapModeV = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.Apply(true, true);
            return texture;
        }

        internal static float[,] Grid(System.Random rnd, int across, int down)
        {
            float[,] grid = new float[across, down + 1];
            for (int x = 0; x < across; x++)
            {
                for (int y = 0; y <= down; y++)
                {
                    grid[x, y] = (float)rnd.NextDouble();
                }
            }
            return grid;
        }

        /// <summary>Smooth noise from a grid: wraps around along u (so the picture repeats cleanly), not along v.</summary>
        internal static float Sample(float[,] grid, float u, float v)
        {
            int across = grid.GetLength(0), down = grid.GetLength(1) - 1;
            float gx = u * across, gy = v * down;
            int x0 = (int)gx % across, y0 = Mathf.Min((int)gy, down - 1);
            int x1 = (x0 + 1) % across;
            float fx = Mathf.SmoothStep(0f, 1f, gx - (int)gx), fy = Mathf.SmoothStep(0f, 1f, gy - y0);
            float top = Mathf.Lerp(grid[x0, y0], grid[x1, y0], fx);
            float bottom = Mathf.Lerp(grid[x0, y0 + 1], grid[x1, y0 + 1], fx);
            return Mathf.Lerp(top, bottom, fy);
        }
    }
}
