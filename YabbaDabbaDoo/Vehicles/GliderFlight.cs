using HarmonyLib;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// Flying with the glider, for the local player (everyone else just sees them move). Wearing it and running fast enough on the ground
    /// lifts you off; in the air the player's movement is this class's: speed, heading, pitch and bank are kept here and turned into the
    /// body's velocity each physics step, as the game's own debug-fly does. Slow and near the ground, you land.
    ///
    /// W / S: faster / slower. A / D: turn (leaning into it). Space: climb (and lose speed doing it).
    /// Left ctrl: dive (and gain speed). Too slow and the nose drops: that is how a stall ends, by diving back to speed.
    /// </summary>
    internal static class GliderFlight
    {
        // Controls and flight, tuned by feel: speeds are the settings'; the rest are here
        private const float TakeoffSpeed = 5.5f;      // m/s along the ground, running, to lift off
        private const float DoubleTap = 0.5f;         // seconds between the two Space presses
        private const float TakeoffHeight = 3f;       // metres above the ground at most when the second press comes (the first is a jump)
        private const float Grace = 1.2f;             // seconds after lift-off or landing before the other can happen
        private const float LandHeight = 2.5f;        // metres above the ground: lower than this and slow, you land
        private const float LandFactor = 0.8f;        // of the takeoff speed: slower than this near the ground, you land
        private const float GlidePitch = -3f;         // degrees the nose settles at with nothing held: a gentle sink
        private const float ClimbPitch = 25f, DivePitch = -25f, StallPitch = -8f;   // degrees: Space, ctrl, and where a stall drops the nose to
        private const float SinkSpeed = 3.5f;         // m/s it drops at while S slows it, with the nose level: it comes down as it slows, until it lands
        private const float SinkRate = 4f;           // m/s each second the drop builds up and eases off at
        private const float HoldPitch = 8f;          // degrees at most it tips to to get back to its height
        private const float PitchRate = 45f;          // degrees per second
        private const float BankTurn = 22f, BankRate = 70f;   // degrees: the bank A/D lean into, and how fast it comes
        private const float TurnPerBank = 1.1f;       // degrees per second of turn for each degree of bank
        private const float TurnKey = 30f;            // degrees per second A/D turn on their own
        private const float Accelerate = 4f, Brake = 6f;   // m/s each second, W and S
        private const float GravityPull = 2.5f;       // m/s each second a vertical drop adds to the speed (and a climb takes)
        private const float Prone = 30f;             // degrees the player (and the glider on their back) tip forward in flight: 0 is upright, 90 flat on their front
        private const float ProneRate = 110f;         // degrees per second they tip down at lift-off
        private const float PitchShown = 0.6f;        // how much of the pitch the body shows (the flight path takes all of it)
        private const float BankShown = 0.8f;         // how much of the bank the body shows

        internal const string Name = "$item_mm_flintstone_glider";

        private static bool s_flying;
        private static Player s_owner;
        private static float s_sink, s_speed, s_yaw, s_pitch, s_bank, s_timer, s_ready, s_prone, s_holdY, s_lastJump = -10f, s_takeoff = -10f;
        private static int s_mask = -1;
        private static bool s_holding;   // neither Space nor ctrl is held: it keeps the height it had

        private static readonly int FlagKey = "ydd_glide".GetStableHashCode();   // (by its hash: read every frame for every player)

        /// <summary>The local player is in the air on the glider.</summary>
        internal static bool Gliding => s_flying;

        /// <summary>Whoever it is is in the air on the glider: known for the local player, and for the others from what their game says.</summary>
        internal static bool IsGliding(Player player)
        {
            if (player == Player.m_localPlayer)
            {
                return s_flying;
            }
            return player.m_nview != null && player.m_nview.IsValid() && player.m_nview.GetZDO().GetBool(FlagKey);
        }

        private static void Flag(Player player, bool flying)
        {
            if (player.m_nview != null && player.m_nview.IsValid())
            {
                player.m_nview.GetZDO().Set(FlagKey, flying);
            }
        }

        internal static bool Worn(Player player)
        {
            ItemDrop.ItemData item = player.m_shoulderItem;
            return item != null && item.m_shared != null && item.m_shared.m_name == Name;
        }

        /// <summary>
        /// Each physics step for the local player, before the game moves them. False: the game's own movement is skipped (we moved them).
        /// </summary>
        internal static bool Control(Player player, float dt)
        {
            if (player != s_owner)
            {
                // A new player character (logged in again): nothing carries over from the last one's flight
                s_owner = player;
                s_flying = false;
                s_sink = 0f;
                s_prone = 0f;
                s_lastJump = s_takeoff = -10f;
            }
            if (s_flying && (!Worn(player) || player.IsDead() || player.IsAttached() || player.IsSwimming() || player.InIntro()))
            {
                Stop(player);
            }
            s_ready -= dt;
            if (!s_flying)
            {
                if (!Worn(player) || s_ready > 0f)
                {
                    return true;
                }
                TryTakeoff(player, dt);
                if (!s_flying)
                {
                    return true;
                }
            }
            return !Step(player, dt);
        }

        /// <summary>
        /// Each jump the player makes (from the game's controls): the second one soon after the first, while running, lifts off.
        /// </summary>
        internal static void NoteJump(Player player)
        {
            if (s_flying || player != Player.m_localPlayer || !Worn(player))
            {
                return;
            }
            float now = Time.time;
            if (now - s_lastJump <= DoubleTap)
            {
                s_takeoff = now;
                s_lastJump = -10f;
            }
            else
            {
                s_lastJump = now;
            }
        }

        private static void TryTakeoff(Player player, float dt)
        {
            if (Time.time - s_takeoff > 0.2f)
            {
                return;   // (no second press just now)
            }
            s_takeoff = -10f;
            Rigidbody body = player.m_body;
            Vector3 flat = body.linearVelocity;
            flat.y = 0f;
            bool running = player.m_run && player.m_moveDir.sqrMagnitude > 0.1f && !player.IsAttached() && !player.IsSwimming() && !player.IsDead()
                && !player.IsEncumbered() && flat.magnitude >= TakeoffSpeed && HeightAbove(player.transform.position) < TakeoffHeight;
            if (!running)
            {
                return;
            }
            s_flying = true;
            s_speed = Mathf.Max(flat.magnitude, MainConfig.GliderCruiseSpeed.Value * 0.6f);   // (a lift-off is as fast as the glider flies slowly)
            s_yaw = Quaternion.LookRotation(flat.sqrMagnitude > 0.01f ? flat : player.transform.forward).eulerAngles.y;
            s_pitch = 12f;   // (lifting off)
            s_bank = 0f;
            s_prone = 0f;
            s_sink = 0f;
            s_holding = true;
            s_holdY = player.transform.position.y + 2f;   // (a little lift to start with)
            s_timer = 0f;
            Flag(player, true);
            player.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize(ZInput.IsGamepadActive() ? "$ydd_glider_controls_pad" : "$ydd_glider_controls"));
        }

        private static bool Step(Player player, float dt)
        {
            Rigidbody body = player.m_body;
            bool input = player.TakeInput();
            // The keys, and on a controller the left stick (forward and back: faster and slower; sideways: turn), A (Jump) to climb and the
            // crouch button, held a moment, to dive: the way the game's own fly mode uses them
            Vector2 stick = input ? ZInput.GetJoyLeftStick() : Vector2.zero;
            bool faster = input && (ZInput.GetButton("Forward") || stick.y > 0.4f), slower = input && (ZInput.GetButton("Backward") || stick.y < -0.4f);
            bool left = input && ZInput.GetButton("Left"), right = input && ZInput.GetButton("Right");
            bool up = input && (ZInput.GetButton("Jump") || ZInput.GetButton("JoyJump"));
            bool down = input && (ZInput.GetKey(KeyCode.LeftControl) || ZInput.GetButtonPressedTimer("JoyCrouch") > 0.33f);

            float cruise = MainConfig.GliderCruiseSpeed.Value;
            float max = Mathf.Max(cruise, MainConfig.GliderMaxSpeed.Value);
            float stall = cruise * 0.3f;   // (under the speed you lift off at, or you would stall the moment you left the ground)
            s_timer += dt;

            // Something in the way (it stopped the body): the speed goes with it
            Vector3 was = body.linearVelocity;
            if (s_timer > 0.2f && was.magnitude < s_speed * 0.7f)
            {
                s_speed = Mathf.Max(0f, Mathf.Lerp(s_speed, was.magnitude, 0.5f));
            }

            // Speed: W and S, the climb and the dive (energy), and a pull back to a comfortable pace when nothing is held
            s_speed += ((faster ? Accelerate : 0f) - (slower ? Brake : 0f)) * dt;
            s_speed -= Mathf.Sin(s_pitch * Mathf.Deg2Rad) * GravityPull * dt;
            if (!faster && !slower)
            {
                s_speed = Mathf.MoveTowards(s_speed, cruise * 0.85f, 1.2f * dt);
            }
            s_speed = Mathf.Clamp(s_speed, 0f, max);

            // Pitch: Space climbs, ctrl dives, otherwise it settles; too slow and the nose drops whatever is held
            // With neither held, it keeps its height: the pitch is whatever brings it back to the height it was at when they let go
            float y = player.transform.position.y;
            bool free = !up && !down && !slower;   // (slowing down is a descent: it is not holding a height)
            if (free && !s_holding)
            {
                s_holdY = y + body.linearVelocity.y * 0.5f;   // (a little on, for the way it was still going up or down)
            }
            s_holding = free;
            float pitchWanted = up ? ClimbPitch : down ? DivePitch : slower ? 0f : Mathf.Clamp((s_holdY - y) * 0.8f, -HoldPitch, HoldPitch);
            if (s_speed < stall)
            {
                pitchWanted = Mathf.Lerp(Mathf.Min(pitchWanted, GlidePitch), StallPitch, 1f - s_speed / stall);
            }
            s_pitch = Mathf.MoveTowards(s_pitch, pitchWanted, PitchRate * dt);

            // Bank and turn: A and D turn (leaning into it); a bank turns the glider the way it leans
            float turnKey = Mathf.Abs(stick.x) > 0.2f ? Mathf.Clamp(stick.x, -1f, 1f) : (right ? 1f : 0f) - (left ? 1f : 0f);   // (the stick turns by how far it is pushed)
            float bankWanted = turnKey * BankTurn;
            s_bank = Mathf.MoveTowards(s_bank, bankWanted, BankRate * dt);
            float pace = Mathf.Clamp01(s_speed / cruise);   // (a slow glider hardly turns)
            s_yaw += (s_bank * TurnPerBank + turnKey * TurnKey) * pace * dt;

            body.useGravity = false;
            s_sink = Mathf.MoveTowards(s_sink, slower ? SinkSpeed : 0f, SinkRate * dt);   // (a drop that doesn't tip the nose)
            body.linearVelocity = Quaternion.Euler(-s_pitch, s_yaw, 0f) * Vector3.forward * s_speed + Vector3.down * s_sink;
            body.angularVelocity = Vector3.zero;
            // Face down, head the way it is going: tipped about the player's side-to-side axis (the head forward, the pitch raising it), then
            // banked about the line of flight (their own long axis, now)
            s_prone = Mathf.MoveTowards(s_prone, Prone, ProneRate * dt);
            body.rotation = Quaternion.Euler(0f, s_yaw, 0f) * Quaternion.Euler(s_prone - s_pitch * PitchShown, 0f, 0f) * Quaternion.AngleAxis(-s_bank * BankShown, Vector3.up);
            player.m_maxAirAltitude = player.transform.position.y;   // (a landing is not a fall)

            // The game's own movement, which sets these, is skipped: without this the animation stays on the last thing it was doing,
            // running. In the air, standing, is the pose the arms and legs are then moved from.
            player.m_zanim.SetFloat(Character.s_forwardSpeed, 0f);
            player.m_zanim.SetFloat(Character.s_sidewaySpeed, 0f);
            player.m_zanim.SetFloat(Character.s_turnSpeed, 0f);
            player.m_zanim.SetBool(Character.s_inWater, false);
            player.m_zanim.SetBool(Character.s_onGround, false);
            player.m_zanim.SetBool(Character.s_animatorFalling, false);
            player.m_zanim.SetBool(Character.s_flying, false);

            // Down: slow and near the ground, or on it
            float height = HeightAbove(player.transform.position);
            if (s_timer > Grace && ((height < LandHeight && s_speed < TakeoffSpeed * LandFactor) || (height < 0.7f && player.IsOnGround()) || height < 0.1f))
            {
                Stop(player);
                return false;
            }
            return true;
        }

        /// <summary>
        /// Where a player who logs out in flight is put, so they come back on the ground and not in the sky: on the ground below them or,
        /// over the sea, on the nearest land. Null: they are not flying (or no ground could be found: they are left where they are).
        /// </summary>
        internal static Vector3? LogoutSpot(Player player)
        {
            if (!s_flying || player != Player.m_localPlayer)
            {
                return null;
            }
            Vector3 at = player.transform.position;
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            if (s_mask < 0)
            {
                s_mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
            }
            // Straight down, if that is land (what is built there counts: they stand on it)
            if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 3000f, s_mask, QueryTriggerInteraction.Ignore) && hit.point.y > water + 0.1f)
            {
                return hit.point + Vector3.up * 0.3f;
            }
            // Over the sea: the nearest land, looking outwards in rings (the world's own terrain, which needs no part of it to be loaded)
            WorldGenerator world = WorldGenerator.instance;
            if (world == null)
            {
                return null;
            }
            for (float radius = 16f; radius <= 3000f; radius += 16f)
            {
                int around = Mathf.Max(12, (int)(radius / 8f));
                for (int i = 0; i < around; i++)
                {
                    float angle = i * Mathf.PI * 2f / around;
                    float x = at.x + Mathf.Cos(angle) * radius, z = at.z + Mathf.Sin(angle) * radius;
                    float height = world.GetHeight(x, z);
                    if (height > water + 1f)
                    {
                        return new Vector3(x, height + 0.3f, z);
                    }
                }
            }
            return null;
        }

        private static float HeightAbove(Vector3 position)
        {
            if (s_mask < 0)
            {
                s_mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
            }
            return Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 60f, s_mask, QueryTriggerInteraction.Ignore) ? hit.distance - 0.5f : 60f;
        }

        /// <summary>Back to the game's own movement: upright, still moving along, no fall damage for the way down.</summary>
        private static void Stop(Player player)
        {
            if (!s_flying)
            {
                return;
            }
            s_flying = false;
            Flag(player, false);
            s_ready = Grace;
            Rigidbody body = player.m_body;
            body.useGravity = true;
            body.rotation = Quaternion.Euler(0f, s_yaw, 0f);
            body.angularVelocity = Vector3.zero;
            player.m_maxAirAltitude = player.transform.position.y;
        }
    }

    /// <summary>The game's movement step for the local player: while they glide it is ours.</summary>
    [HarmonyPatch(typeof(Character), "UpdateMotion")]
    internal static class Character_UpdateMotion_Patch
    {
        private static bool Prefix(Character __instance, float dt)
        {
            Player player = __instance as Player;
            return player == null || player != Player.m_localPlayer || GliderFlight.Control(player, dt);
        }
    }

    /// <summary>
    /// A player wearing the glider takes no fall damage, flying or not; nor does one landing on the airship's deck (it moves under them:
    /// coming down with it can look like a fall).
    /// </summary>
    [HarmonyPatch(typeof(Character), nameof(Character.Damage))]
    internal static class Character_Damage_Patch
    {
        private static bool Prefix(Character __instance, HitData hit)
        {
            Player player = __instance as Player;
            if (player == null || hit == null || hit.m_hitType != HitData.HitType.Fall)
            {
                return true;
            }
            return !GliderFlight.Worn(player) && !(player.m_lastGroundBody != null && player.m_lastGroundBody.GetComponent<FlintstoneAirship>() != null);
        }
    }

    /// <summary>
    /// A worn glider's pilot, in flight: after the game has animated the player each frame, the arms are bent so the hands hold the
    /// glider's hand grips and the legs are raised (thighs forward, knees bent), as in a harness; eased in and out. For every player
    /// wearing one, the others' too. It runs before the strings, which follow the hands and calves from where these put them.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    internal class GliderPose : MonoBehaviour
    {
        // Legs trailing behind the body, a little up towards the glider on the back (degrees from straight back), the shins bent up a little more
        private const float ThighLift = 10f, ShinLift = 30f;

        private Player m_player;
        private Transform[] m_armLeft, m_armRight;
        private Transform[] m_legLeft, m_legRight;   // thigh, shin
        private Transform m_gripLeft, m_gripRight;
        private float m_weight;

        private void Start()
        {
            m_player = GetComponentInParent<Player>();
            if (m_player == null)
            {
                return;
            }
            m_armLeft = DriverArms.Bones(m_player, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, "LeftArm", "LeftForeArm", "LeftHand");
            m_armRight = DriverArms.Bones(m_player, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, "RightArm", "RightForeArm", "RightHand");
            m_legLeft = Leg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, "LeftUpLeg", "LeftLeg");
            m_legRight = Leg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, "RightUpLeg", "RightLeg");
            m_gripLeft = transform.Find("hand_grip_left");
            m_gripRight = transform.Find("hand_grip_right");
        }

        private Transform[] Leg(HumanBodyBones upper, HumanBodyBones lower, string upperName, string lowerName)
        {
            Transform thigh = GliderItem.Limb(m_player.gameObject, upper, upperName);
            Transform shin = GliderItem.Limb(m_player.gameObject, lower, lowerName);
            return thigh != null && shin != null ? new[] { thigh, shin } : null;
        }

        private void LateUpdate()
        {
            if (m_player == null)
            {
                return;
            }
            m_weight = Mathf.MoveTowards(m_weight, GliderFlight.IsGliding(m_player) ? 1f : 0f, Time.deltaTime * 3f);
            Transform body = m_player.transform;

            if (m_weight <= 0.001f)
            {
                return;
            }
            if (m_armLeft != null && m_gripLeft != null)
            {
                DriverArms.Reach(m_armLeft, m_gripLeft.position, Vector3.down - body.right * 0.6f, m_weight);
            }
            if (m_armRight != null && m_gripRight != null)
            {
                DriverArms.Reach(m_armRight, m_gripRight.position, Vector3.down + body.right * 0.6f, m_weight);
            }
            Raise(m_legLeft, body);
            Raise(m_legRight, body);
        }

        // A leg trailing: each bone swung to point where it should, whatever the animation had it doing (so it doesn't flap with it).
        // In the player's own space, up is the head and forward the front (down, in flight): behind is down the body, the back is -forward.
        private void Raise(Transform[] leg, Transform body)
        {
            if (leg == null)
            {
                return;
            }
            Quaternion thighWas = leg[0].localRotation, shinWas = leg[1].localRotation;
            Point(leg[0], leg[1], Trail(body, ThighLift));
            Point(leg[1], leg[1].childCount > 0 ? leg[1].GetChild(0) : null, Trail(body, ShinLift));
            leg[0].localRotation = Quaternion.Slerp(thighWas, leg[0].localRotation, m_weight);
            leg[1].localRotation = Quaternion.Slerp(shinWas, leg[1].localRotation, m_weight);
        }

        private static Vector3 Trail(Transform body, float lift)
        {
            float r = lift * Mathf.Deg2Rad;
            return -body.up * Mathf.Cos(r) - body.forward * Mathf.Sin(r);
        }

        // A bone turned so the line to the bone below it (the next joint) points along a direction
        private static void Point(Transform bone, Transform next, Vector3 direction)
        {
            if (next == null)
            {
                return;
            }
            Vector3 now = next.position - bone.position;
            if (now.sqrMagnitude > 1e-8f)
            {
                bone.rotation = Quaternion.FromToRotation(now, direction) * bone.rotation;
            }
        }
    }
}
