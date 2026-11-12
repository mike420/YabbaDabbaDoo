using System.Collections.Generic;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// Picking the car up and putting it down somewhere else (this game's player only). Hover over the car and press the move key: a copy of
    /// the car follows where you aim, sitting on the ground (or the water) as the car would, red where it can't go. Scroll turns it, the
    /// attack button puts the car there, the block button or the move key again leaves it where it was.
    ///
    /// The car stays where it is until it is put down; then this game takes the car (no one is in it) and every game moves its copy at once.
    /// </summary>
    internal static class CarMover
    {
        private const float GrabRange = 8f;     // from the player to the car, to pick it up
        private const float PlaceRange = 12f;   // from the player to where it goes
        private const float AimRange = 40f;
        private const float TurnStep = 22.5f;   // degrees each click of the scroll wheel turns it
        private const float SteepestPlace = 30f;   // degrees: no steeper than this where it is put down
        private const float Lift = 0.12f;       // put down this far above the ground, so it settles onto it
        private const float LineWidth = 0.06f;
        private const float RingRadius = 0.7f;
        private const int RingPoints = 32;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color Blocked = new Color(0.95f, 0.25f, 0.2f);
        private static readonly RaycastHit[] s_hits = new RaycastHit[32];
        private static readonly Collider[] s_overlaps = new Collider[64];
        private static int s_groundMask = -1;
        private static int s_blockMask = -1;

        private static FlintstoneCar s_car;
        private static GameObject s_ghost;
        private static float s_yaw;
        private static bool s_valid;
        private static int s_tinted = -1;   // (the ghost's tint as last set: -1 none yet)
        private static Vector3 s_origin;
        private static float s_scroll;
        private static bool s_readingScroll;
        private static float s_padTurnAt;
        private static float s_quietUntil;   // the click that put it down (or cancelled) doesn't also swing a weapon

        private static LineRenderer s_line, s_fromRing, s_toRing;
        private static Texture2D s_dash;

        /// <summary>The car is being moved: the scroll wheel turns it rather than zooming, and the mouse buttons don't attack or block.</summary>
        internal static bool Active => s_car != null;

        internal static bool QuietCombat => Active || Time.time < s_quietUntil;

        /// <summary>The scroll wheel goes to the camera as usual, except while the car is being moved (see the ZInput patch).</summary>
        internal static bool ScrollTaken => Active && !s_readingScroll;

        /// <summary>The line under the car's name: the key that picks it up, when this player could.</summary>
        internal static string HoverLine(FlintstoneCar car)
        {
            Player me = Player.m_localPlayer;
            KeyCode key = MainConfig.moveKey.Value.MainKey;
            bool pad = ZInput.IsGamepadActive();
            if (!car.GetSettings().AllowMoving.Value || (key == KeyCode.None && !pad) || me == null || Active || !CanPickUp(me, car, out _))
            {
                return "";
            }
            return "\n[<color=yellow><b>" + (pad ? PadKeys() : MainConfig.moveKey.Value.ToString()) + "</b></color>] $ydd_move";
        }

        /// <summary>Every frame, from the plugin.</summary>
        internal static void Tick()
        {
            Player me = Player.m_localPlayer;
            if (Active)
            {
                if (me == null || me.IsDead() || me.IsAttached() || me.InPlaceMode() || !s_car.GetSettings().AllowMoving.Value
                    || !s_car.enabled || !s_car.CanBeMoved())
                {
                    Stop("$ydd_move_cancelled");
                    return;
                }
                Moving(me);
                return;
            }
            if (me == null || Typing() || !Pressed() || Patches.EasyRelocateCompat.Busy)
            {
                return;
            }
            GameObject hover = me.GetHoverObject();
            FlintstoneCar car = hover != null ? hover.GetComponentInParent<FlintstoneCar>() : null;
            if (car == null || !car.enabled || !car.GetSettings().AllowMoving.Value)
            {
                return;
            }
            if (!CanPickUp(me, car, out string why))
            {
                if (why != null)
                {
                    me.Message(MessageHud.MessageType.Center, why);
                }
                return;
            }
            Start(me, car);
        }

        private static bool CanPickUp(Player me, FlintstoneCar car, out string why)
        {
            why = null;
            if (me.IsAttached() || me.InPlaceMode() || me.IsDead())
            {
                return false;
            }
            if (!car.CanBeMoved())
            {
                why = "$msg_inuse";
                return false;
            }
            if (Flat(me.transform.position - car.transform.position).magnitude > GrabRange)
            {
                why = "$piece_toofar";
                return false;
            }
            if (!PrivateArea.CheckAccess(car.transform.position, 0f, flash: false))
            {
                why = "$msg_privatezone";
                return false;
            }
            return true;
        }

        private static void Start(Player me, FlintstoneCar car)
        {
            s_car = car;
            s_yaw = car.transform.eulerAngles.y;
            s_origin = car.transform.position;
            s_scroll = 0f;
            s_valid = false;
            s_tinted = -1;
            s_ghost = MakeGhost(car);
            MakeLines();
            Hud.HidePieceSelection();
            me.Message(MessageHud.MessageType.Center, Localization.instance.Localize(ZInput.IsGamepadActive() ? "$ydd_move_help_pad" : "$ydd_move_help").Replace("{key}", ZInput.IsGamepadActive() ? PadKeys() : MainConfig.moveKey.Value.ToString()));
        }

        private static void Moving(Player me)
        {
            // Scroll: turn it (a notch at a time, as the hammer does)
            s_readingScroll = true;
            s_scroll += ZInput.GetMouseScrollWheel();
            s_readingScroll = false;
            const float notch = 0.05f;
            while (s_scroll > notch)
            {
                s_scroll -= notch * 2f;
                s_yaw += TurnStep;
            }
            while (s_scroll < -notch)
            {
                s_scroll += notch * 2f;
                s_yaw -= TurnStep;
            }
            s_scroll = Mathf.Clamp(s_scroll, -notch, notch);
            float padTurn = PadTurn();
            if (padTurn != 0f && Time.time >= s_padTurnAt)
            {
                s_yaw += TurnStep * padTurn;   // (a step every little while it is held, as the game does for a piece)
                s_padTurnAt = Time.time + 0.2f;
            }

            bool found = Aim(me, out Vector3 at, out Quaternion rotation);
            if (found)
            {
                s_ghost.transform.SetPositionAndRotation(at, rotation);
            }
            s_ghost.SetActive(found);
            s_valid = found && Fits(me, at, rotation);
            if ((s_valid ? 1 : 0) != s_tinted)
            {
                s_tinted = s_valid ? 1 : 0;
                Tint(s_valid);
            }
            ShowLines(found, at);

            bool busy = Typing() || Hud.InRadial();
            if (!busy && (ZInput.GetButtonDown("Attack") || ZInput.GetButtonDown("JoyPlace")))
            {
                if (!s_valid)
                {
                    me.Message(MessageHud.MessageType.Center, "$msg_invalidplacement");
                    return;
                }
                s_car.MoveTo(at, rotation);
                Stop("$ydd_moved");
            }
            else if (!busy && (ZInput.GetButtonDown("Block") || Pressed()))
            {
                Stop("$ydd_move_cancelled");
            }
        }

        private static void Stop(string message)
        {
            s_car = null;
            s_quietUntil = Time.time + 0.5f;
            if (s_ghost != null)
            {
                Object.Destroy(s_ghost);
                s_ghost = null;
            }
            ShowLines(false, Vector3.zero);
            Player.m_localPlayer?.Message(MessageHud.MessageType.Center, message);
        }

        // ---- where it goes ------------------------------------------------------------------------------------------------

        /// <summary>
        /// Where the player is aiming, and the car there: its rollers on the ground (or on the water, where that is higher), tipped to the
        /// slope. <paramref name="at"/> and <paramref name="rotation"/> are for the car itself.
        /// </summary>
        private static bool Aim(Player me, out Vector3 at, out Quaternion rotation)
        {
            at = Vector3.zero;
            rotation = Quaternion.identity;
            Camera camera = Utils.GetMainCamera();
            if (camera == null)
            {
                return false;
            }
            Masks();
            Ray ray = new Ray(camera.transform.position, camera.transform.forward);
            if (!Cast(ray.origin, ray.direction, AimRange, out Vector3 point))
            {
                return false;
            }
            // Aiming at the water: the car goes where the line of sight meets the surface, not the bottom below it
            float water = Floating.GetLiquidLevel(point);
            if (water > point.y && ray.direction.y < -0.01f)
            {
                float along = (water - ray.origin.y) / ray.direction.y;
                if (along > 0f)
                {
                    point = ray.origin + ray.direction * along;
                }
            }

            // The rollers' four corners, each on what is under it
            FlintstoneCar car = s_car;
            Quaternion yaw = Quaternion.Euler(0f, s_yaw, 0f);
            float scale = car.transform.lossyScale.y;
            float front = car.FrontHub.z * scale, back = car.BackHub.z * scale;
            float side = car.m_halfTrack * scale;
            float middle = (front + back) * 0.5f;
            Vector3 centre = new Vector3(point.x, point.y, point.z);
            Vector3[] corner = new Vector3[4];
            float[] offsetZ = { front, front, back, back };
            float[] offsetX = { side, -side, side, -side };
            for (int i = 0; i < 4; i++)
            {
                Vector3 above = centre + yaw * new Vector3(offsetX[i], 0f, offsetZ[i] - middle) + Vector3.up * 4f;
                if (!Cast(above, Vector3.down, 10f, out Vector3 ground))
                {
                    return false;
                }
                ground.y = Mathf.Max(ground.y, Floating.GetLiquidLevel(ground));
                corner[i] = ground;
            }
            Vector3 frontMid = (corner[0] + corner[1]) * 0.5f, backMid = (corner[2] + corner[3]) * 0.5f;
            Vector3 rightMid = (corner[0] + corner[2]) * 0.5f, leftMid = (corner[1] + corner[3]) * 0.5f;
            Vector3 forward = (frontMid - backMid).normalized;
            Vector3 up = Vector3.Cross(forward, (rightMid - leftMid).normalized).normalized;
            if (up.y <= 0f)
            {
                return false;
            }
            rotation = Quaternion.LookRotation(forward, up);

            // The car's origin, so the rollers' bottoms sit on that ground
            float bottom = (car.m_frontAxle.localPosition.y - car.m_wheelRadius) * scale;
            Vector3 groundMiddle = (frontMid + backMid) * 0.5f;
            at = groundMiddle - rotation * new Vector3(0f, bottom, middle) + up * Lift;
            return true;
        }

        /// <summary>It can go there: near enough, not too steep, nothing in the way, and somewhere this player may build.</summary>
        private static bool Fits(Player me, Vector3 at, Quaternion rotation)
        {
            if (Flat(me.transform.position - at).magnitude > PlaceRange)
            {
                return false;
            }
            if (Vector3.Angle(rotation * Vector3.up, Vector3.up) > SteepestPlace)
            {
                return false;
            }
            if (!PrivateArea.CheckAccess(at, 0f, flash: false) || Location.IsInsideNoBuildLocation(at))
            {
                return false;
            }

            // The body (above the rollers' springs), a little smaller than it is: only something it would really be stuck in counts
            FlintstoneCar car = s_car;
            Vector3 scale = car.transform.lossyScale;
            Vector3 min = car.m_bodyMin, max = car.m_bodyMax;
            min.y = Mathf.Max(min.y, car.m_frontAxle.localPosition.y - car.m_wheelRadius + 0.35f);
            if (max.y <= min.y)
            {
                return true;
            }
            Vector3 half = Vector3.Scale((max - min) * 0.5f, scale) * 0.9f;
            Vector3 centre = at + rotation * Vector3.Scale((min + max) * 0.5f, scale);
            int count = Physics.OverlapBoxNonAlloc(centre, half, s_overlaps, rotation, s_blockMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = s_overlaps[i];
                if (hit == null || hit.GetComponentInParent<FlintstoneCar>() == car || car.IsSmall(hit))
                {
                    continue;
                }
                return false;
            }
            return true;
        }

        /// <summary>The nearest solid thing along the line (not the car being moved, nor the player).</summary>
        private static bool Cast(Vector3 from, Vector3 direction, float range, out Vector3 point)
        {
            point = Vector3.zero;
            int count = Physics.RaycastNonAlloc(from, direction, s_hits, range, s_groundMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = s_hits[i];
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<FlintstoneCar>() == s_car
                    || hit.collider.GetComponentInParent<Character>() != null)
                {
                    continue;
                }
                nearest = hit.distance;
                point = hit.point;
            }
            return nearest < float.MaxValue;
        }

        private static void Masks()
        {
            if (s_groundMask < 0)
            {
                s_groundMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
                s_blockMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "vehicle", "character", "character_net", "character_ghost");
            }
        }

        // ---- what the player sees -----------------------------------------------------------------------------------------

        /// <summary>A copy of how the car looks right now (its meshes only: nothing on it works).</summary>
        private static GameObject MakeGhost(FlintstoneCar car)
        {
            GameObject ghost = new GameObject("ydd_car_ghost");
            Transform root = car.transform;
            ghost.transform.localScale = root.lossyScale;
            foreach (MeshRenderer renderer in car.GetComponentsInChildren<MeshRenderer>())
            {
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (!renderer.enabled || filter == null || filter.sharedMesh == null)
                {
                    continue;
                }
                GameObject part = new GameObject(renderer.name);
                part.transform.SetParent(ghost.transform, false);
                Transform t = renderer.transform;
                part.transform.localPosition = root.InverseTransformPoint(t.position);
                part.transform.localRotation = Quaternion.Inverse(root.rotation) * t.rotation;
                part.transform.localScale = Divide(t.lossyScale, root.lossyScale);
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                MeshRenderer copy = part.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.shadowCastingMode = renderer.shadowCastingMode;
            }
            ghost.SetActive(false);
            return ghost;
        }

        private static Vector3 Divide(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x / Mathf.Max(0.0001f, b.x), a.y / Mathf.Max(0.0001f, b.y), a.z / Mathf.Max(0.0001f, b.z));
        }

        /// <summary>As the hammer's ghost: as it is where it can go, red where it can't.</summary>
        private static void Tint(bool valid)
        {
            if (s_ghost == null || MaterialMan.instance == null)
            {
                return;
            }
            if (valid)
            {
                MaterialMan.instance.ResetValue(s_ghost, ColorId);
                MaterialMan.instance.ResetValue(s_ghost, EmissionId);
            }
            else
            {
                MaterialMan.instance.SetValue(s_ghost, ColorId, Blocked);
                MaterialMan.instance.SetValue(s_ghost, EmissionId, Blocked * 0.7f);
            }
        }

        /// <summary>A dashed line on the ground from where the car is to where it would go, and a ring at each end.</summary>
        private static void MakeLines()
        {
            if (s_line != null)
            {
                return;
            }
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                return;
            }
            s_dash = new Texture2D(8, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < 8; i++)
            {
                s_dash.SetPixel(i, 0, i < 5 ? Color.white : Color.clear);
            }
            s_dash.Apply();
            GameObject holder = new GameObject("ydd_move_lines");
            Object.DontDestroyOnLoad(holder);
            s_line = Line(holder, shader, false);
            s_line.textureMode = LineTextureMode.Tile;
            s_line.material.mainTexture = s_dash;
            s_fromRing = Line(holder, shader, true);
            s_toRing = Line(holder, shader, true);
        }

        private static LineRenderer Line(GameObject holder, Shader shader, bool loop)
        {
            GameObject go = new GameObject(loop ? "ring" : "line");
            go.transform.SetParent(holder.transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = loop;
            line.widthMultiplier = LineWidth;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.material = new Material(shader) { renderQueue = 3100 };
            line.startColor = line.endColor = new Color(1f, 1f, 1f, 0.85f);
            line.enabled = false;
            return line;
        }

        private static void ShowLines(bool show, Vector3 to)
        {
            if (s_line == null)
            {
                return;
            }
            s_line.enabled = s_fromRing.enabled = s_toRing.enabled = show;
            if (!show)
            {
                return;
            }
            Vector3 from = OnGround(s_origin), end = OnGround(to);
            s_line.positionCount = 2;
            s_line.SetPosition(0, from);
            s_line.SetPosition(1, end);
            s_line.material.mainTextureScale = new Vector2(Mathf.Max(0.01f, Vector3.Distance(from, end) / 0.5f), 1f);
            Ring(s_fromRing, from);
            Ring(s_toRing, end);
            Color colour = s_valid ? new Color(1f, 1f, 1f, 0.85f) : new Color(Blocked.r, Blocked.g, Blocked.b, 0.85f);
            s_toRing.startColor = s_toRing.endColor = colour;
        }

        private static void Ring(LineRenderer ring, Vector3 centre)
        {
            ring.positionCount = RingPoints;
            for (int i = 0; i < RingPoints; i++)
            {
                float angle = i * Mathf.PI * 2f / RingPoints;
                ring.SetPosition(i, centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * RingRadius);
            }
        }

        private static Vector3 OnGround(Vector3 point)
        {
            Masks();
            Vector3 ground = Cast(point + Vector3.up * 2f, Vector3.down, 8f, out Vector3 hit) ? hit : point;
            ground.y = Mathf.Max(ground.y, Floating.GetLiquidLevel(ground)) + 0.05f;
            return ground;
        }

        // ---- input --------------------------------------------------------------------------------------------------------

        private static bool Pressed()
        {
            return MainConfig.Pressed(MainConfig.moveKey.Value) || PadPressed();
        }

        // On a controller: the alt button held (the left bumper, by default) and Y, the way the game's own alternative actions are done
        private static bool PadPressed()
        {
            return ZInput.IsGamepadActive() && ZInput.GetButton("JoyAltKeys") && ZInput.GetButtonDown("JoyButtonY");
        }

        private static string PadKeys()
        {
            return ZInput.instance.GetBoundKeyString("JoyAltKeys", true) + " + " + ZInput.instance.GetBoundKeyString("JoyButtonY", true);
        }

        // The game's own way to turn a piece you are placing, on a controller: the rotate button, and the right stick or the second button
        private static float PadTurn()
        {
            if (!ZInput.IsGamepadActive())
            {
                return 0f;
            }
            if (ZInput.InputLayout == InputLayout.Default)
            {
                float x = ZInput.GetJoyRightStickX();
                return ZInput.GetButton("JoyRotate") && Mathf.Abs(x) > 0.5f ? Mathf.Sign(x) : 0f;
            }
            return ZInput.GetButton("JoyRotate") ? -1f : ZInput.GetButton("JoyRotateRight") ? 1f : 0f;
        }

        private static bool Typing()
        {
            return (Chat.instance != null && Chat.instance.HasFocus()) || Console.IsVisible() || TextInput.IsVisible() || Menu.IsVisible()
                || InventoryGui.IsVisible() || Minimap.IsOpen() || StoreGui.IsVisible();
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
