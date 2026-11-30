using System.Collections.Generic;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// The airship: the captain's seat (the pilot's), passenger seats, a deck to stand on (climbed onto by its ladders), a chest. It stays level and only
    /// turns about its upright, so the deck never tips anyone off.
    ///
    /// Controls, like the glider's: Space takes off (one press, from the ground or the water) and climbs, left ctrl comes down, W / S
    /// faster / slower (down to hovering still), A / D turn (in place too). With neither Space nor ctrl held it keeps its height.
    /// Coming down onto the ground (or the water) lands it. E gets the pilot out; with no one at the controls (or out of fuel) it
    /// sinks gently down and lands by itself. It runs on fuel, as the cars do (the Airship settings), and tops up from its chest.
    ///
    /// Multiplayer: the seat is claimed through the owner, and the pilot's game is handed the airship (its ZDO), so the physics runs
    /// there and ZSyncTransform carries it to everyone else, as with the cars. Players on the deck ride it the way they ride a ship.
    /// </summary>
    internal class FlintstoneAirship : MonoBehaviour, IDoodadController, IGauges
    {
        internal const float Mass = 2000f;

        // Flight: the speeds, the climb and descent and the turn are the settings' (the Airship section); the rest, tuned by feel, are here
        private const float BrakeFactor = 1.6f;    // S slows it this much more strongly than W speeds it up
        // m/s each second the climb or descent builds up and eases off at: less than gravity's, so the deck never drops away from under
        // the people standing on it
        private const float VerticalRate = 4f;
        private const float Clearance = 1f;        // metres it keeps above the ground while holding its height (it rises over a hill)
        private const float TurnEase = 120f;       // degrees per second each second the turn builds up at
        private const float TakeoffLift = 4f;      // metres it rises to on its own at take-off
        private const float LandHeight = 0.4f;     // metres above the ground (or the water): coming down this low, it has landed
        private const float DriftDown = 1.5f;      // m/s it sinks at with no one at the controls
        private const float Grace = 1f;            // seconds after taking off before it can land
        private const float UseRange = 4f;
        private const string AttachAnimation = "attach_chair";

        private const string RpcClaim = "ydd_AirClaim";
        private const string RpcClaimed = "ydd_AirClaimed";
        private const string RpcRelease = "ydd_AirRelease";
        private const string PilotKey = "ydd_pilot";
        private const string FlyingKey = "ydd_flying";
        private const string FuelKey = "ydd_fuel";          // how much fuel is in it, in items (a float: it burns a little at a time)
        private const string RpcAddFuel = "ydd_AirAddFuel";

        private static readonly List<FlintstoneAirship> s_all = new List<FlintstoneAirship>();

        private static int s_groundMask = -1;
        private static int s_standMask = -1;
        private static readonly RaycastHit[] s_hits = new RaycastHit[16];

        // Set on the prefab by AirshipPrefab
        public Transform m_seat;
        public Vector3 m_detachOffset = new Vector3(0f, 0.5f, 0f);
        public Vector3 m_hullMin, m_hullMax;   // the hull, in its own space: where it stands on the ground
        public Transform m_propeller;          // the propeller's own pivot, spun about its forward (null: the model has none)

        private ZNetView m_nview;
        private Rigidbody m_body;
        private string m_name;
        private WaterVolume m_water;

        // The pilot's keys (their game owns the airship)
        private float m_throttle, m_turnIn;
        private bool m_run, m_up, m_down;
        private float m_inputAt = -99f;

        // The owner's flight
        private bool m_flying;
        private float m_speed, m_vertical, m_turn, m_holdY, m_flyingFor;
        private bool m_holding, m_wasOwner;
        private float m_seatCheckAt;

        // Fuel: what the owner has burnt and not yet written down, when the pilot was last told it is empty, the owner's next look
        // in the chest for more
        private float m_fuelUsed, m_fuelWarnAt, m_refuelAt;

        // Every game: the propeller, spun from how fast it moves (from where it is, so it needs nothing sent)
        private const float PropellerIdle = 300f;        // degrees per second while someone flies it, hovering still
        private const float PropellerPerSpeed = 100f;    // and this much more for each metre per second it goes
        private const float PropellerEase = 900f;        // degrees per second each second it spins up and winds down at
        private Quaternion m_propellerRest;
        private float m_propellerAngle, m_propellerRate, m_movedSpeed;
        private Vector3 m_lastPos;
        private Container m_chest;

        internal static IEnumerable<FlintstoneAirship> All => s_all;

        // ---- what the gauges read (the speedometer and the fuel gauge, while piloting) ------------------------------------------

        /// <summary>How fast it is going along its nose, in metres per second.</summary>
        public float Speed => m_body != null ? Vector3.Dot(m_body.linearVelocity, transform.forward) : 0f;

        public float CruiseSpeed => MainConfig.Airship.CruiseSpeed.Value;

        public float TopSpeed => Mathf.Max(CruiseSpeed, MainConfig.Airship.RunSpeed.Value);

        /// <summary>The item it runs on; null if it needs none (its Fuel Item setting is None, or names no item the game has).</summary>
        public ItemDrop FuelItem => FlintstoneCar.FuelPrefab(MainConfig.Airship.FuelItem?.Value);

        public int FuelCapacity => MainConfig.Airship.FuelCapacity != null ? MainConfig.Airship.FuelCapacity.Value : 0;

        /// <summary>How much fuel is in it, in items: every game can tell.</summary>
        public float Fuel => m_nview != null && m_nview.IsValid() ? Mathf.Max(0f, m_nview.GetZDO().GetFloat(FuelKey, 0f) - m_fuelUsed) : 0f;

        /// <summary>It can fly: it has fuel, or needs none.</summary>
        internal bool Fuelled => FuelItem == null || Fuel > 0f;

        internal static FlintstoneAirship Piloted(Player player) => player != null ? player.GetDoodadController() as FlintstoneAirship : null;

        /// <summary>
        /// Where a pilot who logs out is put, so they don't come back in the sky (with no one at the controls it comes down by itself):
        /// on the ground or the water below the seat. Null: they are not piloting one, or it is on the ground anyway.
        /// </summary>
        internal static Vector3? LogoutSpot(Player player)
        {
            FlintstoneAirship airship = Piloted(player);
            if (airship == null || !airship.m_nview.IsValid() || !airship.m_nview.GetZDO().GetBool(FlyingKey))
            {
                return null;
            }
            Vector3 seat = airship.m_seat.position;
            float floor = airship.FloorHeight(seat);
            return floor > -10000f ? new Vector3(seat.x, floor + 0.3f, seat.z) : (Vector3?)null;
        }

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_body = GetComponent<Rigidbody>();
            if (m_nview == null || m_body == null || m_nview.GetZDO() == null || m_seat == null)
            {
                enabled = false;   // the placement ghost
                return;
            }
            m_nview.Register<long>(RpcClaim, RPC_Claim);
            m_nview.Register<bool>(RpcClaimed, RPC_Claimed);
            m_nview.Register<long>(RpcRelease, RPC_Release);
            m_nview.Register<int>(RpcAddFuel, RPC_AddFuel);
            m_chest = GetComponentInChildren<Container>(true);

            Piece piece = GetComponent<Piece>();
            m_name = piece != null && !string.IsNullOrEmpty(piece.m_name) ? piece.m_name : "$piece_mm_flintstone_airship";
            m_body.mass = Mass;
            m_body.linearDamping = 0.5f;
            m_body.angularDamping = 4f;
            m_body.interpolation = RigidbodyInterpolation.Interpolate;
            // Level: it only turns. The frozen axes are the body's own spin axes, worked out from its colliders (the balloon's leans them),
            // so they are set square first, or turning would tip it
            m_body.inertiaTensorRotation = Quaternion.identity;
            m_body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            if (s_groundMask < 0)
            {
                s_groundMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain");
            }
            s_all.Add(this);
            m_propellerRest = m_propeller != null ? m_propeller.localRotation : Quaternion.identity;
            m_lastPos = transform.position;
        }

        /// <summary>
        /// Every game, every frame: the propeller turns while someone flies it (with fuel in it), a little hovering still and faster the
        /// faster it goes; with no one at the controls it winds down to a stop.
        /// </summary>
        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || m_nview == null || !m_nview.IsValid())
            {
                return;
            }
            Vector3 pos = transform.position;
            float moved = (pos - m_lastPos).magnitude / dt;
            m_lastPos = pos;
            m_movedSpeed = Mathf.Lerp(m_movedSpeed, Mathf.Min(moved, 60f), 1f - Mathf.Exp(-5f * dt));   // (smoothed: a jump of the synced position is not a burst)
            if (m_propeller == null)
            {
                return;
            }
            float wanted = Pilot != 0L && Fuelled ? PropellerIdle + PropellerPerSpeed * m_movedSpeed : 0f;
            m_propellerRate = Mathf.MoveTowards(m_propellerRate, wanted, PropellerEase * dt);
            if (m_propellerRate <= 0f)
            {
                return;
            }
            m_propellerAngle = Mathf.Repeat(m_propellerAngle + m_propellerRate * dt, 360f);
            m_propeller.localRotation = m_propellerRest * Quaternion.AngleAxis(m_propellerAngle, Vector3.forward);
        }

        private void OnDestroy()
        {
            s_all.Remove(this);
            Player me = Player.m_localPlayer;
            if (me != null && m_nview != null && m_nview.GetZDO() != null && (object)me.GetDoodadController() == this)
            {
                me.StopDoodadControl();   // (broken or taken apart under the pilot)
                if (me.IsAttached())
                {
                    me.AttachStop();
                }
            }
        }

        // ---- the pilot's seat -------------------------------------------------------------------------------------------------

        internal long Pilot => m_nview != null && m_nview.IsValid() ? m_nview.GetZDO().GetLong(PilotKey, 0L) : 0L;

        /// <summary>Someone is at the controls (the hammer can't take it apart meanwhile).</summary>
        internal bool Occupied() => Pilot != 0L;

        /// <summary>Someone other than this player is flying it (its chest can't be opened meanwhile: that would take it from them).</summary>
        internal bool PilotedByOther(Player player) => Pilot != 0L && Pilot != UserOf(player);

        private static long UserOf(Player player) => player.GetZDOID().UserID;

        internal string GetHoverName() => Localization.instance.Localize(m_name);

        internal string SeatHoverText()
        {
            Player me = Player.m_localPlayer;
            if (!m_nview.IsValid() || me == null)
            {
                return "";
            }
            if (Vector3.Distance(me.transform.position, m_seat.position) > UseRange)
            {
                return Localization.instance.Localize("<color=#888888>$piece_toofar</color>");
            }
            return Localization.instance.Localize(GetHoverName() + FuelHoverLine() + "\n[<color=yellow><b>$KEY_Use</b></color>] $ydd_fly" + FuelAddLine());
        }

        internal bool InteractSeat(Humanoid user, bool hold, bool alt)
        {
            // Shift+E: one of its fuel item from your inventory into the tank (held, one after another)
            if (alt && FuelItem != null && m_nview.IsValid())
            {
                return AddFuel(user, null);
            }
            Player player = user as Player;
            if (hold || player == null || !m_nview.IsValid() || player.IsAttached())
            {
                return false;
            }
            if (Vector3.Distance(player.transform.position, m_seat.position) > UseRange)
            {
                player.Message(MessageHud.MessageType.Center, "$piece_toofar");
                return true;
            }
            if (player.IsEncumbered())
            {
                player.Message(MessageHud.MessageType.Center, "$ydd_too_heavy");
                return true;
            }
            if (!PrivateArea.CheckAccess(transform.position))
            {
                return true;
            }
            m_nview.InvokeRPC(RpcClaim, UserOf(player));
            return true;
        }

        // The owner's game: the seat is free (or theirs already), and the pilot's game is handed the airship
        private void RPC_Claim(long sender, long userId)
        {
            if (!m_nview.IsValid() || !m_nview.IsOwner())
            {
                return;
            }
            long current = Pilot;
            if (current != 0L && current != userId && PilotHere(current))
            {
                m_nview.InvokeRPC(sender, RpcClaimed, false);
                return;
            }
            m_nview.GetZDO().Set(PilotKey, userId);
            ResetInput();
            m_nview.InvokeRPC(sender, RpcClaimed, true);
            m_nview.GetZDO().SetOwner(sender);
        }

        private void RPC_Claimed(long sender, bool granted)
        {
            Player me = Player.m_localPlayer;
            if (me == null || me.IsAttached())
            {
                return;
            }
            if (!granted)
            {
                me.Message(MessageHud.MessageType.Center, "$msg_inuse");
                return;
            }
            me.StartDoodadControl(this);
            me.AttachStart(m_seat, gameObject, hideWeapons: true, isBed: false, onShip: true, AttachAnimation, m_detachOffset, null);
            ControlsHint.Show(me, ZInput.IsGamepadActive() ? "$ydd_airship_controls_pad" : "$ydd_airship_controls");
        }

        private void RPC_Release(long sender, long userId)
        {
            if (!m_nview.IsValid() || !m_nview.IsOwner() || Pilot != userId)
            {
                return;
            }
            m_nview.GetZDO().Set(PilotKey, 0L);
            ResetInput();
        }

        /// <summary>That player is still in the world, near the airship (not logged out or gone).</summary>
        private bool PilotHere(long userId)
        {
            if (ZNet.instance == null)
            {
                return false;
            }
            foreach (ZDO zdo in ZNet.instance.GetAllCharacterZDOS())
            {
                if (zdo.m_uid.UserID == userId)
                {
                    return Vector3.Distance(zdo.GetPosition(), transform.position) < 20f;
                }
            }
            return false;
        }

        /// <summary>
        /// Just after a player got up from one of its seats (the pilot's or a passenger's): the game would stand them where they sat,
        /// inside the bench, and they would be shoved out of it (over the side, perhaps, high up). They are stood on the deck beside it
        /// instead: the first clear spot in front of it, behind, to either side, or a little further, moving along with the airship.
        /// </summary>
        internal void PlaceOnDeck(Player player, Transform attach)
        {
            const float radius = 0.4f, height = 1.9f;
            if (s_standMask < 0)
            {
                s_standMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
            }
            Vector3 seat = transform.InverseTransformPoint(attach.position);
            Vector2[] steps = { new Vector2(0f, 1f), new Vector2(0f, -1f), new Vector2(0.9f, 0f), new Vector2(-0.9f, 0f), new Vector2(0f, 1.7f), new Vector2(0f, -1.7f) };
            Vector3? chosen = null, first = null;
            foreach (Vector2 step in steps)
            {
                Vector3 local = new Vector3(
                    Mathf.Clamp(seat.x + step.x, m_hullMin.x + 0.5f, m_hullMax.x - 0.5f),
                    m_hullMin.y + 0.15f,   // (just over the deck's floor)
                    Mathf.Clamp(seat.z + step.y, m_hullMin.z + 0.5f, m_hullMax.z - 0.5f));
                Vector3 feet = transform.TransformPoint(local);
                first = first ?? feet;
                if (!Physics.CheckCapsule(feet + Vector3.up * (radius + 0.05f), feet + Vector3.up * (height - radius), radius, s_standMask, QueryTriggerInteraction.Ignore))
                {
                    chosen = feet;
                    break;
                }
            }
            Vector3 at = chosen ?? first.Value;   // (nowhere clear: the first, all the same)
            player.transform.position = at;
            Rigidbody body = player.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = at;
                body.linearVelocity = m_body != null ? m_body.GetPointVelocity(at) : Vector3.zero;
            }
        }

        // ---- fuel (as the cars' own) ----------------------------------------------------------------------------------------------

        /// <summary>A fuel item used on the captain's seat from the hotbar goes in the tank.</summary>
        internal bool UseItem(Humanoid user, ItemDrop.ItemData item) => FuelItem != null && AddFuel(user, item);

        /// <summary>
        /// One of its fuel item into the tank: the one used from the hotbar, or (null) one from the inventory. Taken from the player here,
        /// put in by the owner's game.
        /// </summary>
        private bool AddFuel(Humanoid user, ItemDrop.ItemData item)
        {
            ItemDrop fuel = FuelItem;
            if (fuel == null || user == null || !m_nview.IsValid())
            {
                return false;
            }
            string fuelName = fuel.m_itemData.m_shared.m_name;
            if (item != null && (item.m_dropPrefab == null || item.m_dropPrefab.name != fuel.name))
            {
                user.Message(MessageHud.MessageType.Center, "$msg_wontwork");
                return false;
            }
            if (Fuel > FuelCapacity - 0.01f)
            {
                user.Message(MessageHud.MessageType.Center, "$msg_itsfull");
                return false;
            }
            Inventory inventory = user.GetInventory();
            if (item != null)
            {
                inventory.RemoveItem(item, 1);
            }
            else if (inventory.CountItems(fuelName) > 0)
            {
                inventory.RemoveItem(fuelName, 1);
            }
            else
            {
                user.Message(MessageHud.MessageType.Center, "$msg_outof " + fuelName);
                return false;
            }
            user.Message(MessageHud.MessageType.Center, "$msg_added " + fuelName);
            m_nview.InvokeRPC(RpcAddFuel, 1);
            return true;
        }

        private void RPC_AddFuel(long sender, int count)
        {
            if (!m_nview.IsValid() || !m_nview.IsOwner())
            {
                return;
            }
            float now = Fuel;
            m_fuelUsed = 0f;
            m_nview.GetZDO().Set(FuelKey, Mathf.Min(Mathf.Max(FuelCapacity, now), now + count));
        }

        /// <summary>
        /// The owner's, every couple of seconds: the tank topped up from its fuel item in its own chest, as many whole ones as fit. As the
        /// cars do it (see FlintstoneCar.RefuelFromChest): on the chest's saved contents, never while the chest is open anywhere.
        /// </summary>
        private void RefuelFromChest()
        {
            ItemDrop fuel = FuelItem;
            if (fuel == null || m_chest == null || MainConfig.Airship.RefuelFromChest == null || !MainConfig.Airship.RefuelFromChest.Value)
            {
                return;
            }
            ZNetView chestView = m_chest.m_rootObjectOverride != null ? m_chest.m_rootObjectOverride : m_chest.GetComponent<ZNetView>();
            if (chestView == null || !chestView.IsValid() || !chestView.IsOwner() || !m_nview.IsOwner())
            {
                return;
            }
            if (m_chest.IsInUse() || m_nview.GetZDO().GetInt(ZDOVars.s_inUse) == 1 || chestView.GetZDO().GetInt(ZDOVars.s_inUse) == 1)
            {
                return;   // (someone has it open: hands off)
            }
            int room = Mathf.FloorToInt(FuelCapacity - Fuel + 0.001f);
            if (room < 1)
            {
                return;
            }
            ZDO chestZdo = chestView.GetZDO();
            byte[] saved = chestZdo.GetByteArray(ZDOVars.s_items);
            if (saved == null)
            {
                return;   // (never had anything in it)
            }
            Inventory shown = m_chest.GetInventory();
            Inventory contents = new Inventory("ydd_refuel", null, Mathf.Max(shown.GetWidth(), ChestSize.LoadWidth), shown.GetHeight());   // (wide: nothing saved outside the chest's size is dropped)
            contents.Load(new ZPackage(saved));
            string fuelName = fuel.m_itemData.m_shared.m_name;
            int take = Mathf.Min(room, contents.CountItems(fuelName));
            if (take < 1)
            {
                return;
            }
            contents.RemoveItem(fuelName, take);
            ZPackage package = new ZPackage();
            contents.Save(package);
            chestZdo.Set(ZDOVars.s_items, package.GetArray());

            float now = Fuel;
            m_fuelUsed = 0f;
            m_nview.GetZDO().Set(FuelKey, Mathf.Min(Mathf.Max(FuelCapacity, now), now + take));

            Player me = Player.m_localPlayer;
            if (me != null && Piloted(me) == this)
            {
                me.Message(MessageHud.MessageType.TopLeft, "$msg_added " + fuelName + (take > 1 ? " x" + take : ""));
            }
        }

        /// <summary>The owner's: fuel burnt over this distance, written to the ZDO a hundredth of an item at a time.</summary>
        private void BurnFuel(float metres)
        {
            if (FuelItem == null || MainConfig.Airship.FuelDistance == null)
            {
                return;
            }
            m_fuelUsed += metres / Mathf.Max(1f, MainConfig.Airship.FuelDistance.Value);
            if (m_fuelUsed >= 0.01f || Fuel <= 0f)
            {
                float left = Fuel;
                m_fuelUsed = 0f;
                m_nview.GetZDO().Set(FuelKey, left);
            }
        }

        // ( Fuel 3.2/5 Black Core )
        private string FuelHoverLine()
        {
            ItemDrop fuel = FuelItem;
            return fuel == null ? "" : "\n( $piece_fire_fuel " + Fuel.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "/" + FuelCapacity + " " + fuel.m_itemData.m_shared.m_name + " )";
        }

        // [Shift + E] Add Black Core
        private string FuelAddLine()
        {
            ItemDrop fuel = FuelItem;
            return fuel == null ? "" : "\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] $piece_smelter_add " + fuel.m_itemData.m_shared.m_name;
        }

        // ---- IDoodadController: the pilot's keys --------------------------------------------------------------------------------

        public void OnUseStop(Player player)
        {
            if (!m_nview.IsValid())
            {
                return;
            }
            m_nview.InvokeRPC(RpcRelease, UserOf(player));
            if (player.IsAttached())
            {
                player.AttachStop();
            }
        }

        public void ApplyControlls(Vector3 moveDir, Vector3 lookDir, bool run, bool autoRun, bool block)
        {
            m_inputAt = Time.time;
            m_throttle = Mathf.Clamp(moveDir.z, -1f, 1f);
            m_turnIn = Mathf.Clamp(moveDir.x, -1f, 1f);
            m_run = run;
            bool typing = Typing();
            m_up = !typing && (ZInput.GetButton("Jump") || ZInput.GetButton("JoyJump"));   // (the jump itself is kept from getting them out)
            m_down = !typing && (ZInput.GetKey(KeyCode.LeftControl) || ZInput.GetButton("Crouch") || ZInput.GetButtonPressedTimer("JoyCrouch") > 0.33f);
            if ((m_throttle > 0.1f || m_up) && !Fuelled && Time.time >= m_fuelWarnAt)
            {
                m_fuelWarnAt = Time.time + 4f;
                Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "$msg_outof " + FuelItem.m_itemData.m_shared.m_name);
            }
        }

        public Component GetControlledComponent() => this;

        public Vector3 GetPosition() => m_seat != null ? m_seat.position : transform.position;

        public bool IsValid() => this != null;

        private void ResetInput()
        {
            m_throttle = 0f;
            m_turnIn = 0f;
            m_run = m_up = m_down = false;
        }

        private static bool Typing()
        {
            return (Chat.instance != null && Chat.instance.HasFocus()) || Console.IsVisible() || TextInput.IsVisible() || Menu.IsVisible() || InventoryGui.IsVisible();
        }

        // ---- the owner's game: flight ------------------------------------------------------------------------------------------

        private void FixedUpdate()
        {
            if (!m_nview.IsValid() || !m_nview.IsOwner() || m_body.isKinematic)
            {
                m_wasOwner = false;
                return;
            }
            float dt = Time.fixedDeltaTime;
            m_flying = m_nview.GetZDO().GetBool(FlyingKey);   // (written by whichever game owned it last)
            if (!m_wasOwner)
            {
                // Just handed the airship (the pilot took the seat, or the last owner left): on from how it is moving now
                m_wasOwner = true;
                m_speed = Mathf.Max(0f, Vector3.Dot(m_body.linearVelocity, transform.forward));
                m_vertical = m_body.linearVelocity.y;
                m_holding = false;
                m_flyingFor = Grace;
            }
            if (Time.time >= m_seatCheckAt)
            {
                m_seatCheckAt = Time.time + 0.5f;
                long pilot = Pilot;
                if (pilot != 0L && !PilotHere(pilot))
                {
                    m_nview.GetZDO().Set(PilotKey, 0L);   // gone: the seat is free again
                }
            }
            if (Time.time >= m_refuelAt)
            {
                m_refuelAt = Time.time + 2f;
                RefuelFromChest();
            }
            // Under power: someone at the controls, and fuel in it. Without, it flies as if no one were at the controls (it sinks and lands)
            bool piloted = Pilot != 0L && Time.time - m_inputAt < 0.5f && Fuelled;
            if (!piloted)
            {
                ResetInput();
            }

            KeepLevel();
            float floor = FloorHeight();
            float height = transform.position.y + m_hullMin.y - floor;
            if (!m_flying && piloted && m_up)
            {
                TakeOff();
            }
            if (m_flying)
            {
                Fly(dt, piloted, height, floor);
            }
            else
            {
                Rest(dt, floor);
            }
        }

        /// <summary>Upright, whatever tipped it (a knock, a slope it landed on): only its heading is kept.</summary>
        private void KeepLevel()
        {
            // (the body's own pose: with interpolation on, the transform can be a step behind it)
            Quaternion now = m_body.rotation;
            if (Vector3.Angle(now * Vector3.up, Vector3.up) > 0.05f)
            {
                m_body.rotation = Quaternion.Euler(0f, now.eulerAngles.y, 0f);
            }
            Vector3 spin = m_body.angularVelocity;
            if (spin.x != 0f || spin.z != 0f)
            {
                m_body.angularVelocity = new Vector3(0f, spin.y, 0f);
            }
        }

        private void TakeOff()
        {
            m_flying = true;
            m_flyingFor = 0f;
            m_speed = 0f;
            m_vertical = 0f;
            m_holding = true;
            m_holdY = transform.position.y + TakeoffLift;
            m_nview.GetZDO().Set(FlyingKey, true);
        }

        private void Land()
        {
            m_flying = false;
            m_speed = 0f;
            m_vertical = 0f;
            m_turn = 0f;
            m_nview.GetZDO().Set(FlyingKey, false);
        }

        private void Fly(float dt, bool piloted, float height, float floor)
        {
            m_flyingFor += dt;
            m_body.AddForce(-Physics.gravity, ForceMode.Acceleration);   // (it floats: ZSyncTransform puts the body's gravity back each frame)
            float y = transform.position.y;

            // Speed: W faster (on to the top speed with Shift), S slower, down to hovering still
            VehicleSettings settings = MainConfig.Airship;
            float cruise = settings.CruiseSpeed.Value, topSpeed = Mathf.Max(cruise, settings.RunSpeed.Value), accelerate = settings.Acceleration.Value;
            float climb = settings.ClimbSpeed.Value, descend = settings.DescendSpeed.Value;
            float top = m_run ? topSpeed : cruise;
            if (m_throttle > 0.1f)
            {
                m_speed = Mathf.MoveTowards(m_speed, top * m_throttle, accelerate * dt);
            }
            else if (m_throttle < -0.1f || !piloted)
            {
                m_speed = Mathf.MoveTowards(m_speed, 0f, accelerate * BrakeFactor * dt);
            }
            m_speed = Mathf.Min(m_speed, topSpeed);

            // Up and down: Space climbs, ctrl comes down, neither keeps the height it had; no one at the controls, it sinks
            bool free = piloted && !m_up && !m_down;
            if (free && !m_holding)
            {
                m_holdY = y + m_body.linearVelocity.y * 0.4f;   // (a little on, for the way it was still going)
            }
            m_holding = free;
            if (free)
            {
                m_holdY = Mathf.Max(m_holdY, floor - m_hullMin.y + Clearance);
            }
            float wanted = !piloted ? -DriftDown : m_up ? climb : m_down ? -descend : Mathf.Clamp((m_holdY - y) * 1.5f, -climb, climb);
            m_vertical = Mathf.MoveTowards(m_vertical, wanted, VerticalRate * dt);
            if (height < 2f && m_vertical < 0f)
            {
                m_vertical = Mathf.Max(m_vertical, -Mathf.Max(1f, height * 2f));   // (it eases onto the ground, not into it)
            }

            // Turning: A and D, at any speed (it turns in place, too)
            m_turn = Mathf.MoveTowards(m_turn, m_turnIn * MainConfig.Airship.TurnRate.Value, TurnEase * dt);

            Vector3 velocity = transform.forward * m_speed + Vector3.up * m_vertical;
            m_body.linearVelocity = Vector3.Lerp(m_body.linearVelocity, velocity, 1f - Mathf.Exp(-6f * dt));
            if (piloted)
            {
                BurnFuel(m_body.linearVelocity.magnitude * dt);   // flying under power burns it, by the distance (hovering still burns none)
            }
            m_body.angularVelocity = Vector3.up * (m_turn * Mathf.Deg2Rad);

            // Down: it was brought down (ctrl, or no one at the controls) onto the ground or the water
            if (m_flyingFor > Grace && (m_down || !piloted) && m_vertical <= 0f && height < LandHeight)
            {
                Land();
            }
        }

        /// <summary>On the ground, or afloat on the water: it settles, and stays where it is.</summary>
        private void Rest(float dt, float floor)
        {
            float water = WaterLevel(transform.position);
            float bottom = transform.position.y + m_hullMin.y;
            bool afloat = bottom < water + 0.05f && water >= floor;
            Vector3 v = m_body.linearVelocity;
            if (afloat)
            {
                m_body.AddForce(-Physics.gravity, ForceMode.Acceleration);
                v.y = Mathf.Lerp(v.y, (water - bottom) * 2f, 1f - Mathf.Exp(-4f * dt));   // (it bobs up to sit on the water)
            }
            v.x *= Mathf.Exp(-2f * dt);
            v.z *= Mathf.Exp(-2f * dt);
            m_body.linearVelocity = v;
            m_body.angularVelocity *= Mathf.Exp(-4f * dt);
        }

        /// <summary>The height under the hull: the ground or what is built there, or the water if that is higher.</summary>
        private float FloorHeight() => FloorHeight(transform.TransformPoint(new Vector3((m_hullMin.x + m_hullMax.x) * 0.5f, m_hullMin.y + 0.5f, (m_hullMin.z + m_hullMax.z) * 0.5f)));

        private float FloorHeight(Vector3 centre)
        {
            float floor = -10000f;
            int count = Physics.RaycastNonAlloc(centre, Vector3.down, s_hits, 1000f, s_groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (s_hits[i].collider.attachedRigidbody != m_body && s_hits[i].point.y > floor)
                {
                    floor = s_hits[i].point.y;
                }
            }
            return Mathf.Max(floor, WaterLevel(centre));
        }

        /// <summary>
        /// The water's surface here: the game's water (found only from close to it), or the sea's level, which the sea, lakes and rivers
        /// all sit at (high above the sea, the game's own lookup finds none, and it would come down to the sea bed).
        /// </summary>
        private float WaterLevel(Vector3 at)
        {
            float sea = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : -10000f;
            return Mathf.Max(Floating.GetWaterLevel(at, ref m_water), sea);
        }
    }

    /// <summary>The airship's pilot seat (the bundle's SitPoint_Captain): E on it takes the controls.</summary>
    internal class AirshipSeat : MonoBehaviour, Hoverable, Interactable
    {
        public FlintstoneAirship m_airship;

        public string GetHoverName() => m_airship != null ? m_airship.GetHoverName() : "";

        public string GetHoverText() => m_airship != null ? m_airship.SeatHoverText() : "";

        public bool Interact(Humanoid user, bool hold, bool alt) => m_airship != null && m_airship.InteractSeat(user, hold, alt);

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => m_airship != null && m_airship.UseItem(user, item);

        public float GetHoverOffset() => 0f;
    }
}
