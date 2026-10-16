using System;
using System.Collections.Generic;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// Skid marks on the ground while the car skids on the handbrake, in every game (the handbrake comes through the ZDO, the rest from
    /// where it is): a dark streak under each end of both rollers (under each wheel, on the bike), following the ground. Each skid leaves marks of its own that stay where
    /// they lie for <see cref="Lasts"/> seconds, the oldest end fading out first, whatever the car does next. Not on the water. Each mark
    /// is a mesh built here from the points its roller passed, drawn with the bundle's particle glass. A dedicated server makes none.
    /// </summary>
    internal sealed class CarSkids : IDisposable
    {
        private const float Lasts = 30f;         // seconds a stretch of mark stays on the ground
        private const float FadeFor = 5f;        // the last of them fading out
        private const float StartsAt = 1.5f;     // metres per second skidding before it marks the ground
        private const float Spacing = 0.25f;     // metres between the points of a mark
        private const float Lift = 0.03f;        // above the ground (no flicker against it)
        private const float MarkRepeat = 3f;     // metres along a mark before its picture repeats
        private const float SeenFrom = 150f;     // no further than this from the camera
        private const int MostPoints = 400;      // in one mark (a longer skid carries on in a new one)
        private const int MostMarks = 64;        // at once, for this car (past that the oldest go early)

        private static Material s_material;
        private static int s_groundMask = -1;
        private static readonly RaycastHit[] s_hits = new RaycastHit[8];

        private struct Point
        {
            public Vector3 At;
            public Vector3 Side;    // across the mark, along the ground
            public float Born;
            public float Along;     // metres of mark before it
            public float Alpha;     // how dark (the harder the skid, the darker)
        }

        private sealed class Mark
        {
            public readonly List<Point> Points = new List<Point>();
            public GameObject Holder;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public bool Dirty;
            public float BuiltAt;
        }

        private readonly FlintstoneCar m_car;
        private readonly Rigidbody m_body;
        private readonly Mark[] m_active = new Mark[4];   // the mark each end of each roller is laying down, if it is
        private readonly List<Mark> m_marks = new List<Mark>();
        private readonly Stack<Mark> m_spare = new Stack<Mark>();
        private readonly float m_width;
        private WaterVolume m_water;

        // (reused while building the meshes)
        private static readonly List<Vector3> s_vertices = new List<Vector3>();
        private static readonly List<Vector2> s_uvs = new List<Vector2>();
        private static readonly List<Color32> s_colours = new List<Color32>();
        private static readonly List<int> s_triangles = new List<int>();

        internal CarSkids(FlintstoneCar car)
        {
            m_car = car;
            m_body = car.GetComponent<Rigidbody>();
            m_width = Mathf.Max(0.2f, car.m_wheelRadius * 0.6f * car.transform.lossyScale.x);
            if (s_groundMask < 0)
            {
                s_groundMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain");
            }
        }

        /// <summary>Every frame: <paramref name="velocity"/> is how the car is moving (metres per second, world), <paramref name="locked"/> whether its rollers are on the handbrake.</summary>
        internal void Tick(Vector3 velocity, bool locked)
        {
            Transform t = m_car.transform;
            float now = Time.time;
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            float flatSpeed = flat.magnitude;
            bool skidding = locked && flatSpeed > StartsAt;
            float radius = m_car.m_wheelRadius * t.lossyScale.y;
            float alpha = Mathf.Lerp(0.35f, 0.8f, Mathf.Clamp01((flatSpeed - StartsAt) / 6f));

            for (int i = 0; i < m_active.Length; i++)
            {
                Vector3 axle = i < 2 ? m_car.FrontHub : m_car.BackHub;
                float side = m_car.m_singleTrack ? 0f : i % 2 == 0 ? 1f : -1f;
                Vector3 hub = t.TransformPoint(axle + Vector3.right * (side * m_car.m_halfTrack));
                if (!skidding || m_car.m_singleTrack && i % 2 == 1 || !Ground(hub, radius, out RaycastHit hit))
                {
                    m_active[i] = null;   // (that mark is done: it stays where it lies)
                    continue;
                }
                Vector3 at = hit.point + hit.normal * Lift;
                Mark mark = m_active[i] ?? (m_active[i] = NewMark());
                List<Point> points = mark.Points;
                if (points.Count == 0)
                {
                    points.Add(new Point { At = at, Side = Across(hit.normal, flat), Born = now, Along = 0f, Alpha = alpha });
                    continue;
                }
                Point last = points[points.Count - 1];
                float step = Vector3.Distance(last.At, at);
                if (step < Spacing)
                {
                    continue;
                }
                if (step > Spacing * 8f)
                {
                    // A jump (it was moved, or lagged across): a new mark here rather than a streak across the gap
                    mark = m_active[i] = NewMark();
                    mark.Points.Add(new Point { At = at, Side = Across(hit.normal, flat), Born = now, Along = 0f, Alpha = alpha });
                    continue;
                }
                Point next = new Point { At = at, Side = Across(hit.normal, at - last.At), Born = now, Along = last.Along + step, Alpha = alpha };
                points.Add(next);
                mark.Dirty = true;
                if (points.Count >= MostPoints)
                {
                    // A long skid carries on in a new mark, joined to this one
                    mark = m_active[i] = NewMark();
                    mark.Points.Add(next);
                }
            }

            // The oldest stretches have faded: gone. A mark with nothing left to show goes back to be used again.
            Camera camera = Utils.GetMainCamera();
            for (int m = m_marks.Count - 1; m >= 0; m--)
            {
                Mark mark = m_marks[m];
                List<Point> points = mark.Points;
                int old = 0;
                while (old < points.Count && now - points[old].Born > Lasts)
                {
                    old++;
                }
                if (old > 0)
                {
                    points.RemoveRange(0, old);
                    mark.Dirty = true;
                }
                bool active = Array.IndexOf(m_active, mark) >= 0;
                if (points.Count < 2 && !active || m_marks.Count > MostMarks && !active && m == 0)
                {
                    Recycle(m);
                    continue;
                }
                if (points.Count > 0 && now - points[0].Born > Lasts - FadeFor && now - mark.BuiltAt > 0.1f)
                {
                    mark.Dirty = true;   // fading: a little fainter every so often
                }
                bool show = points.Count >= 2 && camera != null
                    && (camera.transform.position - points[points.Count / 2].At).sqrMagnitude < SeenFrom * SeenFrom;
                mark.Renderer.enabled = show;
                if (show && mark.Dirty)
                {
                    Build(mark, now);
                }
            }
        }

        /// <summary>The ground under a roller's end, if the roller is on it (not in the air, not on the water, not on the car itself).</summary>
        private bool Ground(Vector3 hub, float radius, out RaycastHit ground)
        {
            ground = default;
            bool found = false;
            int count = Physics.RaycastNonAlloc(hub, Vector3.down, s_hits, radius + 0.35f, s_groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = s_hits[i];
                if (hit.collider.attachedRigidbody != null || hit.distance <= 0f && hit.point == Vector3.zero)
                {
                    continue;   // the car's own parts (or anything else that moves), or something the ray started inside
                }
                if (!found || hit.distance < ground.distance)
                {
                    ground = hit;
                    found = true;
                }
            }
            return found && Floating.GetWaterLevel(hub, ref m_water) < ground.point.y + 0.05f;
        }

        /// <summary>Across the mark: flat along the ground, square to the way it is going.</summary>
        private static Vector3 Across(Vector3 normal, Vector3 heading)
        {
            Vector3 side = Vector3.Cross(normal, heading);
            return side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
        }

        /// <summary>The mark's mesh: two edges along its points, faint at its very start and fading out at its oldest end.</summary>
        private void Build(Mark mark, float now)
        {
            s_vertices.Clear();
            s_uvs.Clear();
            s_colours.Clear();
            s_triangles.Clear();
            float half = m_width * 0.5f;
            List<Point> points = mark.Points;
            for (int i = 0; i < points.Count; i++)
            {
                Point p = points[i];
                float fade = Mathf.Clamp01((Lasts - (now - p.Born)) / FadeFor) * Mathf.Clamp01(0.3f + p.Along / 0.6f);
                Color32 colour = new Color32(38, 33, 28, (byte)(p.Alpha * fade * 255f));
                s_vertices.Add(p.At + p.Side * half);
                s_vertices.Add(p.At - p.Side * half);
                float u = p.Along / MarkRepeat;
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
            Mesh mesh = mark.Mesh;
            mesh.Clear();
            mesh.SetVertices(s_vertices);
            mesh.SetUVs(0, s_uvs);
            mesh.SetColors(s_colours);
            mesh.SetTriangles(s_triangles, 0);
            mesh.RecalculateBounds();
            mark.Dirty = false;
            mark.BuiltAt = now;
        }

        private Mark NewMark()
        {
            Mark mark;
            if (m_spare.Count > 0)
            {
                mark = m_spare.Pop();
            }
            else
            {
                mark = new Mark { Holder = new GameObject("ydd_skid") };
                mark.Mesh = new Mesh { name = "ydd_skid" };
                mark.Mesh.MarkDynamic();
                mark.Holder.AddComponent<MeshFilter>().sharedMesh = mark.Mesh;
                mark.Renderer = mark.Holder.AddComponent<MeshRenderer>();
                mark.Renderer.sharedMaterial = SkidMaterial(m_car);
                mark.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mark.Renderer.receiveShadows = false;
            }
            mark.Points.Clear();
            mark.Renderer.enabled = false;
            mark.Dirty = true;
            m_marks.Add(mark);
            return mark;
        }

        private void Recycle(int index)
        {
            Mark mark = m_marks[index];
            m_marks.RemoveAt(index);
            mark.Points.Clear();
            mark.Mesh.Clear();
            mark.Renderer.enabled = false;
            m_spare.Push(mark);
        }

        /// <summary>The car was moved: the marks it was laying down end where it was (they stay there to fade).</summary>
        internal void Break()
        {
            for (int i = 0; i < m_active.Length; i++)
            {
                m_active[i] = null;
            }
        }

        public void Dispose()
        {
            foreach (Mark mark in m_marks)
            {
                Destroy(mark);
            }
            foreach (Mark mark in m_spare)
            {
                Destroy(mark);
            }
            m_marks.Clear();
            m_spare.Clear();
        }

        private static void Destroy(Mark mark)
        {
            if (mark.Holder != null)
            {
                UnityEngine.Object.Destroy(mark.Holder);
            }
            if (mark.Mesh != null)
            {
                UnityEngine.Object.Destroy(mark.Mesh);
            }
        }

        /// <summary>See-through dark streaks: a copy of the bundle's particle glass with the marks' picture in, drawn after the ground.</summary>
        private static Material SkidMaterial(FlintstoneCar car)
        {
            if (s_material != null)
            {
                return s_material;
            }
            s_material = CarWake.Glass(car);
            s_material.name = "ydd_skid";
            s_material.mainTexture = SkidTexture();
            s_material.renderQueue = 3000;
            if (s_material.HasProperty("_InvFade"))
            {
                // The game's soft particles (on by default) fade this glass out where it nears the ground, and the marks lie on it: the
                // fade is made so short it never shows (past the inspector's range, which only the inspector keeps to)
                s_material.SetFloat("_InvFade", 1000f);
            }
            return s_material;
        }

        /// <summary>
        /// Along the mark (across the picture, repeating without a seam) and across it (down the picture): fine streaks running its length
        /// where the stone scraped, in patches a little darker and lighter, soft at the two edges.
        /// </summary>
        private static Texture2D SkidTexture()
        {
            const int w = 64, h = 32;
            System.Random rnd = new System.Random(23);
            float[,] streaks = CarWake.Grid(rnd, 2, 20), patches = CarWake.Grid(rnd, 6, 3);
            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float edges = Mathf.Clamp01(Mathf.Sin(Mathf.PI * v) * 1.6f);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float a = edges * (0.45f + 0.55f * CarWake.Sample(streaks, u, v)) * (0.7f + 0.3f * CarWake.Sample(patches, u, v));
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, true);
            texture.name = "ydd_skid";
            texture.SetPixels32(pixels);
            texture.wrapModeU = TextureWrapMode.Repeat;
            texture.wrapModeV = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.Apply(true, true);
            return texture;
        }
    }
}
