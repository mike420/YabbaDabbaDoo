using System;
using System.Collections.Generic;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// The drivable Flintstone car, and the bike (the same, with one seat, handlebars and wheels one behind the other: everything you see
    /// of it leans into the turns). Modelled on the ground vehicle of Quad's Four Wheelers (github.com/HardHeadHackerHead/valheim-mods,
    /// MIT): no WheelColliders, each corner of the two rollers is a sphere cast down with a spring and a damper, and the drive sets the
    /// speed along the ground and takes out the sideways slide. The rollers only roll; the body itself yaws to turn.
    ///
    /// Multiplayer: the seats are claimed through the car's owner, and whoever takes the driver's seat is handed the car (its ZDO), so the
    /// physics runs on the driver's game and ZSyncTransform carries it to everyone else. Every game spins the rollers from how it moves.
    /// </summary>
    internal class FlintstoneCar : MonoBehaviour, Hoverable, Interactable, IDoodadController, IGauges
    {
        internal const int DriverSeat = 0;
        internal const int PassengerSeat = 1;
        internal const float Mass = 600f;

        private const float Travel = 0.35f;     // how far each corner's spring can move (long and soft: it rides over the bumps)
        private const float Damping = 0.45f;    // of the springs' bounce (1: none at all, lower: a softer, floatier ride)
        private const float SpringRise = 4f;    // metres per second a spring can be pushed in at most: an edge or a step is taken in a moment, not a jolt
        private const float SmallHeight = 0.5f; // anything shorter than this (and not wide: see Small) it rolls over as if it weren't there
        private const float SmallWidth = 1.5f;
        private const float UseRange = 4f;
        private const float MinRadius = 3.5f;   // its tightest turning circle while moving
        private const string AttachAnimation = "attach_chair";
        private const float SteeringWheelTurn = 120f;   // degrees the steering wheel turns at full lock

        private const string RpcClaim = "ydd_Claim";
        private const string RpcClaimed = "ydd_Claimed";
        private const string RpcRelease = "ydd_Release";
        private const string RpcRight = "ydd_Right";
        private const string RpcHorn = "ydd_Horn";
        private const string RpcMoved = "ydd_Moved";
        // Its values in its ZDO, by their names' hashes (worked out once: the names are hashed on every read and write otherwise, and some
        // are read every frame by every game). The same keys as by name, so what is saved is unchanged.
        private static readonly int[] SeatKeys = { "ydd_driver".GetStableHashCode(), "ydd_passenger".GetStableHashCode() };
        private static readonly int SteerKey = "ydd_steer".GetStableHashCode();
        private static readonly int BrakeKey = "ydd_brake".GetStableHashCode();
        private static readonly int HandbrakeKey = "ydd_handbrake".GetStableHashCode();
        private static readonly int FuelKey = "ydd_fuel".GetStableHashCode();          // how much fuel is in it, in items (a float: it burns a little at a time)
        private const string RpcAddFuel = "ydd_AddFuel";
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private static readonly List<FlintstoneCar> s_all = new List<FlintstoneCar>();
        private static readonly List<int> s_expired = new List<int>();   // (the smashed things it no longer needs to remember)
        private static int s_groundMask = -1;
        private static readonly RaycastHit[] s_hits = new RaycastHit[16];
        private static readonly Collider[] s_smashHits = new Collider[64];
        private static int s_smashMask = -1;
        private static int s_exitMask = -1;
        private static int s_creatureMask = -1;
        private static readonly Dictionary<Collider, bool> s_small = new Dictionary<Collider, bool>();
        private static readonly Dictionary<string, ItemDrop> s_fuelItems = new Dictionary<string, ItemDrop>();
        private const float SmashDamage = 5000f;
        private static readonly float[] s_rollerProfile = { 0.45f, 0.75f, 0.95f, -0.45f, -0.75f, -0.95f };   // where the suspension feels, as fractions of the roller's radius ahead (+) and behind (-)
        private const float SteepestClimb = 45f;   // degrees: the hill power fades out from here to half again as steep (it won't climb walls)
        private const float WaterSpeed = 0.7f;   // afloat, it goes this much of its speed on land
        private const float RunOverSpeed = 3f;   // m/s a vehicle without a Smash Speed setting (the bike) must go to run creatures over
        private const float WaterGrip = 0.5f;    // and holds its line this much as well (it drifts a little, like a boat)
        private const float SlideFrom = 4f;      // m/s: below this the handbrake only stops it; above, the rollers lose their grip
        private const float SlideFull = 5f;      // m/s more and it slides as much as it ever does
        private const float HandbrakeStop = 6f;  // m/s^2 the locked rollers take off it (less than the brake: it slides on)

        // Set on the prefab by CarPrefab (Instantiate copies them to each car)
        public Transform[] m_seats;
        public Transform m_frontAxle;
        public Transform m_backAxle;
        public float m_wheelRadius = 0.575f;
        public float m_halfTrack = 1.3f;
        public float m_steeringRim = 0.25f;   // how far its rim is from its centre, in the car's space
        public Transform m_steeringWheel;   // a pivot on the steering column (null: the model has none)
        public Vector3 m_steeringAxis = Vector3.up;   // the column, in the car's space, pointing at the driver
        public Light[] m_headLights, m_tailLights;
        public Vector3 m_bodyMin, m_bodyMax;   // the whole car (frame and rollers), in its own space: what it smashes through is just ahead
        public Renderer[] m_headLenses, m_tailLenses;
        public GameObject m_headSwitch, m_tailSwitch;   // the model's own lights: everything under each switches on and off together
        public Light[] m_headSpots;   // the headlights' spot lights: their range and beam from the settings (Headlight Range, Headlight Spot Angle)
        private float m_spotRange = -1f, m_spotAngle = -1f;   // what they were last given
        private float[] m_spotInner;   // each one's own bright core, as the model has it (narrowed to fit a narrower beam, from this each time)
        public Color m_headGlow = new Color(1f, 0.93f, 0.75f) * 2.2f, m_tailGlow = new Color(1f, 0.1f, 0.05f);
        public float m_mass = Mass;
        public float m_steeringTurn = SteeringWheelTurn;   // degrees the steering wheel (or the handlebars) turn at full lock
        public Vector3[] m_grips;        // handlebars: where the two hands hold (left, right), in the steering pivot's space; null: a steering wheel's rim
        public Transform m_leanPivot;    // a bike: what you see of it (and its rider) leans about this into a turn; null: it doesn't lean
        public float m_leanMax = 30f;    // degrees, at most
        public bool m_singleTrack;       // its wheels run one behind the other: one mark, wake and splash for each
        public string m_driveText = "$ydd_drive";
        public float m_hornPitch = 1f;   // its horn and reversing beep (the bike's are higher)
        public bool m_bike;              // the bike: its own speeds, and it never drives on water (in deep water it floats and stalls)
        public bool m_fourByFour;        // the 4x4: a two-seat car with settings of its own
        public bool m_single;            // the one-seat car: its own settings (it never drives on water or smashes anything, as the bike)
        public bool m_wheelie;           // the jump key pulls a wheelie (the bike) instead of the handbrake (the car)
        public float m_wheelieMax = 35f; // degrees the front comes up
        // Its springs (the car's by default; the bike's are longer and softer, see BikePrefab)
        public float m_travel = Travel, m_damping = Damping, m_springRise = SpringRise;
        public float m_feelRadius;       // how far ahead its wheels feel an edge coming, as if this big (0: their own size)
        private float[] m_tailIntensity;   // (the model's own tail lamps as they come: braking brightens them from there)

        private ZNetView m_nview;
        private Rigidbody m_body;
        private Collider[] m_colliders;
        private Vector3[] m_mounts;
        private Vector3 m_frontRest, m_backRest;   // the axles' centres, in its own space, as built (a bike's lean moves them a little)
        private Quaternion m_frontSpinRest, m_backSpinRest, m_steeringRest, m_leanRest;
        private float m_lean;
        private float m_wheelieAngle, m_wheeliePeak;
        private Vector3 m_leanRestPos;
        private string m_name;
        private WaterVolume m_water;

        // The driver's keys (their game owns the car)
        private float m_throttle, m_steerIn, m_steer;
        private bool m_run, m_brake, m_handbrake, m_padHorn;
        private float m_inputAt = -99f;
        private float m_slide;            // 0 to 1: how much it is sliding on the handbrake (it eases off after letting go)
        private float m_turnSign = 1f;    // which way the steering turns it (backwards when backing up), kept while it slides
        private bool m_handbrakeWritten;

        // The owner's check that the people in the seats are still there
        private readonly bool[] m_seatValid = new bool[2];
        private float m_seatCheckAt;
        private float m_stuckFor, m_flippedFor;
        private readonly float[] m_compress = new float[4];   // each corner's spring, as it was a moment ago
        private float m_clearAt;
        private float m_claimedAt = -99f;   // this game asked for a seat: the answer and the seat's new user arrive in either order

        // Every game: how fast it rolls, for the rollers
        private Vector3 m_lastPos;
        private float m_speed, m_spin;

        // Every game: the steering wheel, from the owner's steering (synced through the ZDO)
        private float m_steerShown, m_steerWritten, m_steerWrittenAt;

        // The sounds: every game hears the engine and the rolling; the owner, who knows the springs, the landings
        private CarSound m_sound;
        private SmashCollector m_collector;   // what it smashes, picked up into its chest (the cars)
        private CarSplash m_splash;
        private CarWake m_wake;
        private CarSkids m_skids;
        private DriverArms m_arms;
        private Container m_chest;
        private bool m_lidOpen;
        private Vector3 m_velocity;   // how it is moving, in every game (from where it is)
        private int m_grounded, m_wet;   // corners on something / of them, on the water
        private float m_airTime, m_airVy, m_lastYaw, m_yawRate;
        private bool m_reversing;

        // The driver's game: trees, logs and stone in its path, each hit at most so often (the game's own damage takes a moment to land)
        private readonly Dictionary<int, float> m_smashed = new Dictionary<int, float>();   // (by instance id: Jotunn's prefab fix-up warns about Unity objects as keys)
        private float m_smashAt;

        // The lights: on at night (or in a cave) while it is driven; the tail lights brighter while braking or backing up
        private MaterialPropertyBlock m_block;
        private bool m_brakingWritten;
        private int m_lightState = -1;

        // Fuel: what the owner has burnt and not yet written down (written a little at a time), and when the driver was last told it is empty
        private float m_fuelUsed;
        private float m_fuelWarnAt;
        private float m_refuelAt;   // the owner's next look in the chest for fuel

        // The horn: held by the driver, heard by everyone (it stops by itself if the "off" never arrives)
        private bool m_hornHeld;
        private float m_hornUntil;

        // Other games' players in the seats: snapped to this game's copy of the seat, and kept from bumping the car
        private readonly HashSet<Collider> m_ignoring = new HashSet<Collider>();

        internal static IEnumerable<FlintstoneCar> All => s_all;

        /// <summary>How many seats it has (the car two, the bike one).</summary>
        internal int SeatCount => Mathf.Min(SeatKeys.Length, m_seats.Length);

        /// <summary>Where the front and back axles are, in its own space, as built.</summary>
        /// <summary>How fast it goes holding W, and with Shift: the car's settings or the bike's.</summary>
        public float CruiseSpeed => GetSettings().CruiseSpeed.Value;
        public float TopSpeed => GetSettings().RunSpeed.Value;

        /// <summary>Its own driving and building settings: the car's, the one-seat car's or the bike's. A method rather than
        /// a property, so Jotunn does not follow it into the config file (and warn about its dictionaries) when it registers the pieces.</summary>
        internal VehicleSettings GetSettings() => m_bike ? MainConfig.Bike : m_single ? MainConfig.Single : m_fourByFour ? MainConfig.FourByFour : MainConfig.Car;

        /// <summary>The item it runs on; null if it needs none (its Fuel Item setting is None, or names no item the game has).</summary>
        public ItemDrop FuelItem => FuelPrefab(GetSettings().FuelItem?.Value);

        /// <summary>How many of its fuel item it holds when full.</summary>
        public int FuelCapacity => GetSettings().FuelCapacity != null ? GetSettings().FuelCapacity.Value : 0;

        /// <summary>How much fuel is in it, in items: every game can tell.</summary>
        public float Fuel => m_nview != null && m_nview.IsValid() ? Mathf.Max(0f, m_nview.GetZDO().GetFloat(FuelKey, 0f) - m_fuelUsed) : 0f;

        /// <summary>It can drive: it has fuel, or needs none.</summary>
        internal bool Fuelled => FuelItem == null || Fuel > 0f;

        internal Vector3 FrontHub => m_frontRest;
        internal Vector3 BackHub => m_backRest;

        /// <summary>How fast it is going along its nose, in metres per second (negative backing up): every game can tell.</summary>
        public float Speed => m_speed;

        /// <summary>The car this player sits in (either seat), or null.</summary>
        internal static FlintstoneCar SatIn(Player player)
        {
            if (player == null || !player.IsAttached())
            {
                return null;
            }
            foreach (FlintstoneCar car in s_all)
            {
                if (car != null && car.m_nview.IsValid() && car.SeatOf(player) >= 0)
                {
                    return car;
                }
            }
            return null;
        }

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_body = GetComponent<Rigidbody>();
            if (m_nview == null || m_body == null || m_nview.GetZDO() == null || m_seats == null || m_seats.Length < 1)
            {
                enabled = false;   // the placement ghost
                return;
            }

            m_nview.Register<int, long>(RpcClaim, RPC_Claim);
            m_nview.Register<int, bool>(RpcClaimed, RPC_Claimed);
            m_nview.Register<int, long>(RpcRelease, RPC_Release);
            m_nview.Register(RpcRight, RPC_Right);
            m_nview.Register<bool>(RpcHorn, RPC_Horn);
            m_nview.Register<Vector3, Quaternion>(RpcMoved, RPC_Moved);
            m_nview.Register<int>(RpcAddFuel, RPC_AddFuel);

            m_colliders = GetComponentsInChildren<Collider>(true);
            m_chest = GetComponentInChildren<Container>(true);
            m_collector = m_chest != null ? new SmashCollector(this) : null;
            m_frontRest = transform.InverseTransformPoint(m_frontAxle.position);
            m_backRest = transform.InverseTransformPoint(m_backAxle.position);
            m_frontSpinRest = m_frontAxle.localRotation;
            m_backSpinRest = m_backAxle.localRotation;
            m_steeringRest = m_steeringWheel != null ? m_steeringWheel.localRotation : Quaternion.identity;
            m_leanRest = m_leanPivot != null ? m_leanPivot.localRotation : Quaternion.identity;
            m_leanRestPos = m_leanPivot != null ? m_leanPivot.localPosition : Vector3.zero;
            Piece piece = GetComponent<Piece>();
            m_name = piece != null && !string.IsNullOrEmpty(piece.m_name) ? piece.m_name : "$piece_mm_flintstone_car";
            PlaceMounts(m_travel);

            m_body.mass = m_mass;
            m_body.linearDamping = 0.02f;
            m_body.angularDamping = 2f;
            m_body.interpolation = RigidbodyInterpolation.Interpolate;
            m_body.centerOfMass = new Vector3(0f, m_wheelRadius * 0.8f, (m_frontRest.z + m_backRest.z) * 0.5f);   // low: it doesn't tip easily
            if (s_groundMask < 0)
            {
                s_groundMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain");
            }
            m_lastPos = transform.position;
            m_lastYaw = transform.eulerAngles.y;
            m_block = new MaterialPropertyBlock();
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                m_sound = new CarSound(transform, m_hornPitch, GetSettings());
                m_splash = new CarSplash(this);
                m_wake = new CarWake(this);
                m_skids = new CarSkids(this);
                m_arms = new DriverArms(this);
            }
            s_all.Add(this);
        }

        private void OnDestroy()
        {
            s_all.Remove(this);
            m_sound?.Dispose();
            m_wake?.Dispose();
            m_skids?.Dispose();
            Player me = Player.m_localPlayer;
            if (me != null && m_nview != null && m_nview.GetZDO() != null)
            {
                // Broken or taken apart under you: you get off
                if ((object)me.GetDoodadController() == this)
                {
                    me.StopDoodadControl();
                }
                if (me.IsAttached() && SeatOf(me) >= 0)
                {
                    me.AttachStop();
                }
            }
        }

        // ---- seats ---------------------------------------------------------------------------------------------------------

        internal long SeatUser(int seat) => m_nview.IsValid() ? m_nview.GetZDO().GetLong(SeatKeys[seat], 0L) : 0L;

        private static long UserOf(Player player) => player.GetZDOID().UserID;

        private int SeatOf(Player player)
        {
            long id = UserOf(player);
            for (int seat = 0; seat < SeatCount; seat++)
            {
                if (id != 0L && SeatUser(seat) == id)
                {
                    return seat;
                }
            }
            return -1;
        }

        /// <summary>Someone other than this player is at the wheel.</summary>
        internal bool DrivenByOther(Player player) => SeatUser(DriverSeat) != 0L && SeatUser(DriverSeat) != UserOf(player);

        /// <summary>Someone is in a seat (the hammer can't take it apart meanwhile).</summary>
        internal bool Occupied() => m_nview.IsValid() && (SeatUser(DriverSeat) != 0L || SeatUser(PassengerSeat) != 0L);

        private bool IsFlipped() => transform.up.y < 0.45f && !Occupied();

        public string GetHoverName() => Localization.instance.Localize(m_name);

        public string GetHoverText()
        {
            if (!m_nview.IsValid())
            {
                return "";
            }
            int seat = SeatUser(DriverSeat) == 0L || SeatCount < 2 ? DriverSeat : PassengerSeat;
            return SeatHoverText(seat);
        }

        internal string SeatHoverText(int seat)
        {
            Player me = Player.m_localPlayer;
            if (!m_nview.IsValid() || me == null)
            {
                return "";
            }
            if (Vector3.Distance(me.transform.position, m_seats[seat].position) > UseRange)
            {
                return Localization.instance.Localize("<color=#888888>$piece_toofar</color>");
            }
            string action = IsFlipped() ? "$ydd_set_upright" : seat == DriverSeat ? m_driveText : "$ydd_ride";
            return Localization.instance.Localize(GetHoverName() + FuelHoverLine() + "\n[<color=yellow><b>$KEY_Use</b></color>] " + action + FuelAddLine() + CarMover.HoverLine(this));
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            // E on the body: the driver's seat, or the passenger's if someone is driving
            int seat = m_nview.IsValid() && SeatUser(DriverSeat) != 0L && SeatCount > 1 ? PassengerSeat : DriverSeat;
            return InteractSeat(user, hold, seat, alt);
        }

        /// <summary>A fuel item used on it from the hotbar goes in the tank.</summary>
        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => FuelItem != null && AddFuel(user, item);

        public float GetHoverOffset() => 0f;

        internal bool InteractSeat(Humanoid user, bool hold, int seat, bool alt = false)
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
            if (IsFlipped())
            {
                if (PrivateArea.CheckAccess(transform.position))
                {
                    m_nview.InvokeRPC(RpcRight);
                }
                return true;
            }
            if (Vector3.Distance(player.transform.position, m_seats[seat].position) > UseRange)
            {
                player.Message(MessageHud.MessageType.Center, "$piece_toofar");
                return true;
            }
            if (seat == DriverSeat && player.IsEncumbered())
            {
                player.Message(MessageHud.MessageType.Center, "$ydd_too_heavy");
                return true;
            }
            if (!PrivateArea.CheckAccess(transform.position))
            {
                return true;
            }
            m_claimedAt = Time.time;
            m_nview.InvokeRPC(RpcClaim, seat, UserOf(player));
            return true;
        }

        // The owner's game: the seat is free (or theirs already). Whoever takes the driver's seat is handed the car.
        private void RPC_Claim(long sender, int seat, long userId)
        {
            if (!m_nview.IsValid() || !m_nview.IsOwner() || seat < 0 || seat >= SeatCount)
            {
                return;
            }
            CheckSeats();
            long current = SeatUser(seat);
            bool free = current == 0L || current == userId || !m_seatValid[seat];
            bool alreadyInOther = SeatCount > 1 && SeatUser(1 - seat) == userId && m_seatValid[1 - seat];
            // (nor the driver's seat while someone has the chest open: it hands the car, and the chest with it, to the driver, and the
            // chest would shut on them mid-move)
            if (!free || alreadyInOther || seat == DriverSeat && ChestOpen())
            {
                m_nview.InvokeRPC(sender, RpcClaimed, seat, false);
                return;
            }
            m_nview.GetZDO().Set(SeatKeys[seat], userId);
            m_seatValid[seat] = true;
            if (seat == DriverSeat)
            {
                ResetInput();
            }
            m_nview.InvokeRPC(sender, RpcClaimed, seat, true);
            if (seat == DriverSeat)
            {
                m_nview.GetZDO().SetOwner(sender);   // the driver's game runs the physics now
            }
        }

        private void RPC_Claimed(long sender, int seat, bool granted)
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
            if (seat == DriverSeat)
            {
                me.StartDoodadControl(this);
            }
            // The car's own colliders are the "collider root": the game keeps the seated player from bumping into them
            me.AttachStart(m_seats[seat], gameObject, hideWeapons: seat == DriverSeat, isBed: false, onShip: false, AttachAnimation, DetachOffset(m_seats[seat]), null);
            if (seat == DriverSeat)
            {
                ControlsHint.Show(me, (m_wheelie ? "$ydd_bike_controls" : "$ydd_driving_controls") + (ZInput.IsGamepadActive() ? "_pad" : ""));
            }
        }

        /// <summary>
        /// Where getting out puts you: out past the rollers on the seat's side, a little up. The game applies the offset in the attach
        /// point's own space, which the bundle's SitPoints scale (0.18 high), so it is worked out from metres in the car's space.
        /// </summary>
        private Vector3 DetachOffset(Transform attach)
        {
            float side = transform.InverseTransformPoint(attach.position).x < 0f ? -1f : 1f;
            Vector3 step = new Vector3(side * (m_halfTrack / 0.8f + 0.9f - Mathf.Abs(transform.InverseTransformPoint(attach.position).x)), 0.6f, 0f);
            return attach.InverseTransformVector(transform.TransformVector(step));
        }

        /// <summary>
        /// Just after a player got out of one of its seats (any way: jump, E, walking off, the car breaking): they are put down beside
        /// it, never in it. The first clear spot of: their own side, a little further out, the other side, behind, in front; standing on
        /// the ground there (or on the water). On its roof if all of those are blocked.
        /// </summary>
        internal void PlaceOutside(Player player, Transform attach)
        {
            PutDown(player, OutsideOf(attach));
        }

        /// <summary>
        /// Where this player would step out of their seat (see <see cref="PlaceOutside"/>), without moving them: quitting the game in
        /// the car, they come back standing there rather than on the seat. Null if they aren't in a seat of this car.
        /// </summary>
        internal Vector3? LogoutSpot(Player player)
        {
            int seat = SeatOf(player);
            return seat >= 0 ? OutsideOf(m_seats[seat]) : (Vector3?)null;
        }

        private Vector3 OutsideOf(Transform attach)
        {
            const float radius = 0.45f, height = 1.9f;
            if (s_exitMask < 0)
            {
                s_exitMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
            }
            Transform t = transform;
            Vector3 seat = t.InverseTransformPoint(attach.position);
            float side = seat.x < 0f ? -1f : 1f;
            float halfWidth = Mathf.Max(Mathf.Abs(m_bodyMin.x), Mathf.Abs(m_bodyMax.x)) + 0.1f;
            float baseY = m_bodyMin.y + 0.2f;
            Vector3[] spots =
            {
                new Vector3(side * (halfWidth + radius + 0.15f), baseY, seat.z),
                new Vector3(side * (halfWidth + radius + 0.8f), baseY, seat.z),
                new Vector3(-side * (halfWidth + radius + 0.15f), baseY, seat.z),
                new Vector3(seat.x, baseY, m_bodyMin.z - radius - 0.4f),
                new Vector3(seat.x, baseY, m_bodyMax.z + radius + 0.4f),
            };
            foreach (Vector3 spot in spots)
            {
                if (Footing(t.TransformPoint(spot), radius, height, out Vector3 feet))
                {
                    return feet;
                }
            }
            return t.TransformPoint(new Vector3(0f, m_bodyMax.y + 0.1f, (m_bodyMin.z + m_bodyMax.z) * 0.5f));
        }

        /// <summary>Where someone standing at <paramref name="at"/> would have their feet (ground or water below it), if there is room for them.</summary>
        private bool Footing(Vector3 at, float radius, float height, out Vector3 feet)
        {
            feet = at;
            Vector3 from = new Vector3(at.x, at.y + 2.5f, at.z);
            float ground = float.MinValue;
            int count = Physics.RaycastNonAlloc(from, Vector3.down, s_hits, 6f, s_exitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (s_hits[i].collider.attachedRigidbody != m_body && s_hits[i].point.y > ground)
                {
                    ground = s_hits[i].point.y;   // (the highest that isn't the car: the top of whatever is there)
                }
            }
            float water = Floating.GetWaterLevel(at, ref m_water);
            if (water > ground && water < at.y + 3f)
            {
                ground = water - 0.2f;   // on the water: they swim
            }
            if (ground == float.MinValue)
            {
                return false;   // a drop: no
            }
            feet = new Vector3(at.x, ground + 0.05f, at.z);
            Vector3 low = feet + Vector3.up * (radius + 0.05f), high = feet + Vector3.up * (height - radius);
            return !Physics.CheckCapsule(low, high, radius, s_exitMask, QueryTriggerInteraction.Ignore);
        }

        private void PutDown(Player player, Vector3 feet)
        {
            player.transform.position = feet;
            Rigidbody body = player.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = feet;
                body.linearVelocity = Vector3.zero;
            }
        }

        private void RPC_Release(long sender, int seat, long userId)
        {
            if (!m_nview.IsValid() || !m_nview.IsOwner() || seat < 0 || seat >= SeatCount || SeatUser(seat) != userId)
            {
                return;
            }
            m_nview.GetZDO().Set(SeatKeys[seat], 0L);
            m_seatValid[seat] = false;
            if (seat == DriverSeat)
            {
                ResetInput();
            }
        }

        // The owner's game: stand it back on its rollers where it lies, a little higher so it doesn't catch the ground
        private void RPC_Right(long sender)
        {
            if (!m_nview.IsValid() || !m_nview.IsOwner() || Occupied() || m_body.isKinematic)
            {
                return;
            }
            Vector3 at = transform.position + Vector3.up * 0.8f;
            Quaternion upright = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            m_body.linearVelocity = Vector3.zero;
            m_body.angularVelocity = Vector3.zero;
            m_body.position = at;
            m_body.rotation = upright;
            transform.SetPositionAndRotation(at, upright);
        }

        // ---- moving it (CarMover) -------------------------------------------------------------------------------------------

        /// <summary>No one is in it, its chest is shut, and nothing else (another mod) is holding it still.</summary>
        internal bool CanBeMoved() => m_nview.IsValid() && !Occupied() && !m_lidOpen && !m_body.isKinematic;

        /// <summary>
        /// This game takes the car (no one is in it) and puts it down there, still; every other game moves its copy at once instead of
        /// sliding it across.
        /// </summary>
        internal void MoveTo(Vector3 position, Quaternion rotation)
        {
            if (!CanBeMoved())
            {
                return;
            }
            m_nview.ClaimOwnership();
            m_nview.InvokeRPC(ZNetView.Everybody, RpcMoved, position, rotation);
        }

        private void RPC_Moved(long sender, Vector3 position, Quaternion rotation)
        {
            if (!m_nview.IsValid())
            {
                return;
            }
            if (!m_body.isKinematic)
            {
                m_body.linearVelocity = Vector3.zero;
                m_body.angularVelocity = Vector3.zero;
            }
            m_body.position = position;
            m_body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            if (m_nview.IsOwner())
            {
                m_nview.GetZDO().SetPosition(position);
                m_nview.GetZDO().SetRotation(rotation);
                ResetInput();
            }
            Physics.SyncTransforms();

            // Nothing that follows how it moves takes the jump for a burst of speed (the rollers, the splash, the wake, the engine)
            m_lastPos = position;
            m_lastYaw = rotation.eulerAngles.y;
            m_velocity = Vector3.zero;
            m_speed = 0f;
            m_yawRate = 0f;
            m_airTime = 0f;
            m_airVy = 0f;
            m_wake?.Clear();
            m_skids?.Break();
        }

        internal bool IsSmall(Collider part) => Small(part);

        private void Release(Player player, int seat)
        {
            if (m_nview.IsValid() && seat >= 0)
            {
                m_nview.InvokeRPC(RpcRelease, seat, UserOf(player));
            }
        }

        /// <summary>
        /// That player (by the user id their character's ZDO has) is in this game and within range of there. From the players this game has
        /// loaded, which are all those anywhere near it: on a dedicated server a client's own connections are the server's only, so the
        /// game's list of characters (ZNet.GetAllCharacterZDOS) lacks every other client, and a passenger would be taken for gone.
        /// </summary>
        internal static bool PlayerNear(long userId, Vector3 at, float range)
        {
            foreach (Player player in Player.GetAllPlayers())
            {
                if (player != null && player.GetZDOID().UserID == userId)
                {
                    return (player.transform.position - at).sqrMagnitude < range * range;
                }
            }
            return false;
        }

        /// <summary>
        /// Someone has its chest open: asked in the owner's game (where the seats are claimed), which is always theirs, as opening a chest
        /// hands it to whoever opens it. (Not the saved "in use", which a game that quit with the chest open can leave behind.)
        /// </summary>
        private bool ChestOpen() => m_chest != null && m_chest.IsInUse();

        /// <summary>The owner's game: the people in the seats are players still near the car (not logged out or gone).</summary>
        private void CheckSeats()
        {
            for (int seat = 0; seat < SeatCount; seat++)
            {
                long id = SeatUser(seat);
                m_seatValid[seat] = id != 0L && PlayerNear(id, transform.position, 15f);
                if (id != 0L && !m_seatValid[seat])
                {
                    m_nview.GetZDO().Set(SeatKeys[seat], 0L);   // gone: the seat is free again
                }
            }
        }

        /// <summary>
        /// Where the four springs hang from, in its own space: over each end of each axle, half their travel up, so at rest (half
        /// pressed in) it rides at the same height however long the travel is.
        /// </summary>
        private void PlaceMounts(float travel)
        {
            Vector3 lift = Vector3.up * (travel * 0.5f);
            m_mounts = new[]
            {
                m_frontRest + Vector3.right * m_halfTrack + lift,
                m_frontRest - Vector3.right * m_halfTrack + lift,
                m_backRest + Vector3.right * m_halfTrack + lift,
                m_backRest - Vector3.right * m_halfTrack + lift,
            };
        }

        // ---- fuel -----------------------------------------------------------------------------------------------------------

        /// <summary>The item a Fuel Item setting names (null for None, or a name the game doesn't know: then it needs no fuel).</summary>
        internal static ItemDrop FuelPrefab(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || name.Equals("None", StringComparison.OrdinalIgnoreCase) || ObjectDB.instance == null)
            {
                return null;
            }
            if (s_fuelItems.TryGetValue(name, out ItemDrop known))
            {
                return known;
            }
            ItemDrop drop = ObjectDB.instance.GetItemPrefab(name)?.GetComponent<ItemDrop>();
            if (drop == null)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Unknown fuel item: " + name + " (the vehicles set to it drive without fuel).");
            }
            s_fuelItems[name] = drop;
            return drop;
        }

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
        /// The owner's, every couple of seconds: the tank topped up from its fuel item in its own chest, as many whole ones as fit.
        ///
        /// Multiplayer: only the owner of the chest's ZDO (the car's own) does it, and never while the chest is open, in this game or any
        /// other (opening it hands the ownership to whoever opens it, and the car marks it in use for everyone). It works on the chest's
        /// saved contents, not this game's copy of them, which can be a moment behind just after the ownership changes hands: it reads
        /// them from the ZDO, takes the fuel out, and writes them back with the tank in the same step. Every game's chest then reloads
        /// from the ZDO, as it does after any change.
        /// </summary>
        private void RefuelFromChest()
        {
            ItemDrop fuel = FuelItem;
            if (fuel == null || m_chest == null || GetSettings().RefuelFromChest == null || !GetSettings().RefuelFromChest.Value)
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
            if (me != null && SatIn(me) == this)
            {
                me.Message(MessageHud.MessageType.TopLeft, "$msg_added " + fuelName + (take > 1 ? " x" + take : ""));
            }
        }

        /// <summary>The owner's: fuel burnt over this distance, written to the ZDO a hundredth of an item at a time.</summary>
        private void BurnFuel(float metres)
        {
            if (FuelItem == null || GetSettings().FuelDistance == null)
            {
                return;
            }
            m_fuelUsed += metres / Mathf.Max(1f, GetSettings().FuelDistance.Value);
            if (m_fuelUsed >= 0.01f || Fuel <= 0f)
            {
                float left = Fuel;
                m_fuelUsed = 0f;
                m_nview.GetZDO().Set(FuelKey, left);
            }
        }

        // ( Fuel 3.2/20 Resin )
        private string FuelHoverLine()
        {
            ItemDrop fuel = FuelItem;
            return fuel == null ? "" : "\n( $piece_fire_fuel " + Fuel.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "/" + FuelCapacity + " " + fuel.m_itemData.m_shared.m_name + " )";
        }

        // [Shift + E] Add Resin
        private string FuelAddLine()
        {
            ItemDrop fuel = FuelItem;
            return fuel == null ? "" : "\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] $piece_smelter_add " + fuel.m_itemData.m_shared.m_name;
        }

        // ---- IDoodadController: the driver's keys ---------------------------------------------------------------------------

        public void OnUseStop(Player player)
        {
            if (!m_nview.IsValid())
            {
                return;
            }
            Release(player, DriverSeat);
            if (player.IsAttached())
            {
                player.AttachStop();
            }
        }

        public void ApplyControlls(Vector3 moveDir, Vector3 lookDir, bool run, bool autoRun, bool block)
        {
            m_inputAt = Time.time;
            m_throttle = Mathf.Clamp(moveDir.z, -1f, 1f);
            m_steerIn = Mathf.Clamp(moveDir.x, -1f, 1f);
            m_run = run;
            m_brake = block;
            m_padHorn = !Typing() && ZInput.IsGamepadActive() && ZInput.GetButton("JoyDPadDown");   // (the horn on a controller: down on the d-pad)
            m_handbrake = !Typing() && (ZInput.GetButton("Jump") || ZInput.GetButton("JoyJump"));   // (the jump itself is kept from getting them out)
            if (Mathf.Abs(m_throttle) > 0.1f && !Fuelled && Time.time >= m_fuelWarnAt)
            {
                m_fuelWarnAt = Time.time + 4f;
                Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "$msg_outof " + FuelItem.m_itemData.m_shared.m_name);
            }
        }

        public Component GetControlledComponent() => this;

        public Vector3 GetPosition() => m_seats != null && m_seats[DriverSeat] != null ? m_seats[DriverSeat].position : transform.position;

        public bool IsValid() => this != null;

        private void ResetInput()
        {
            m_throttle = 0f;
            m_steerIn = 0f;
            m_steer = 0f;
            m_run = false;
            m_brake = false;
            m_handbrake = false;
            m_padHorn = false;
            m_slide = 0f;
        }

        // ---- the owner's game: springs, drive, turning ---------------------------------------------------------------------

        private void FixedUpdate()
        {
            if (!m_nview.IsValid() || !m_nview.IsOwner() || m_body.isKinematic)
            {
                return;   // (frozen: another mod is moving it about, Easy Relocate say; it gets it back as it was)
            }
            float dt = Time.fixedDeltaTime;
            Transform t = transform;
            if (Time.time >= m_seatCheckAt)
            {
                m_seatCheckAt = Time.time + 0.5f;
                CheckSeats();
            }
            if (Time.time >= m_refuelAt)
            {
                m_refuelAt = Time.time + 2f;
                RefuelFromChest();
            }
            m_collector?.Tick(m_nview, m_chest);
            bool driven = m_seatValid[DriverSeat] && Time.time - m_inputAt < 0.4f;
            float throttle = driven ? m_throttle : 0f;
            float steerIn = driven ? m_steerIn : 0f;
            bool run = driven && m_run;
            bool brake = driven && m_brake;
            bool jumpHeld = driven && m_handbrake;
            bool handbrake = jumpHeld && !m_wheelie;   // (on the bike the key pulls a wheelie instead: see Update)
            bool fuelled = Fuelled;   // (out of fuel it only rolls and brakes)

            // The steering eases toward the keys (quicker back to the middle); everyone else's steering wheel follows it
            float easing = Mathf.Abs(steerIn) < Mathf.Abs(m_steer) || steerIn * m_steer < 0f ? 9f : 5f;
            m_steer = Mathf.MoveTowards(m_steer, steerIn, easing * dt);
            if (Mathf.Abs(m_steer - m_steerWritten) > 0.02f && Time.time - m_steerWrittenAt > 0.15f || m_steer == 0f && m_steerWritten != 0f)
            {
                m_steerWritten = m_steer;
                m_steerWrittenAt = Time.time;
                m_nview.GetZDO().Set(SteerKey, m_steer);
            }
            bool braking = driven && (throttle < -0.1f || brake || handbrake);
            if (braking != m_brakingWritten)
            {
                m_brakingWritten = braking;
                m_nview.GetZDO().Set(BrakeKey, braking);   // so everyone's tail lights show it
            }
            if (jumpHeld != m_handbrakeWritten)
            {
                m_handbrakeWritten = jumpHeld;
                m_nview.GetZDO().Set(HandbrakeKey, jumpHeld);   // so everyone's rollers stop turning (or the bike's front comes up)
            }

            // In deep water it floats and stalls, unless it may drive on the water (then only if it ends up well under, rolled over say:
            // it bobs back up)
            bool waterDriving = GetSettings().DriveOnWater != null && GetSettings().DriveOnWater.Value;   // (the bike and the one-seat car have no such setting)
            Vector3 com = m_body.worldCenterOfMass;
            float depth = Floating.GetWaterLevel(com, ref m_water) - com.y;
            if (depth > (waterDriving ? 1.5f : 0.3f))
            {
                m_body.AddForce(Vector3.up * (m_body.mass * -Physics.gravity.y * Mathf.Clamp(depth * 1.5f, 0f, 1.6f)));
                m_body.linearVelocity *= Mathf.Exp(-1.5f * dt);
                m_body.angularVelocity *= Mathf.Exp(-1f * dt);
                m_grounded = 0;
                m_airTime = 0f;
                return;
            }

            // Each corner of the rollers: a spring and a damper along a sphere cast from above its travel, so on a slope that rises
            // above the top of the travel the cast still starts in the air and finds the ground
            const float lift = 0.45f;
            float travel = m_travel, rise = m_springRise;
            int n = m_mounts.Length, grounded = 0, wet = 0;
            float sphere = Mathf.Min(0.18f, m_wheelRadius * 0.5f);
            float length = lift + travel + m_wheelRadius;
            float k = m_body.mass * -Physics.gravity.y / (n * travel * 0.5f);   // each corner holds its share at half travel
            float c = 2f * m_damping * Mathf.Sqrt(k * m_body.mass / n);
            float feel = m_feelRadius > m_wheelRadius ? m_feelRadius : m_wheelRadius;
            ClearSmallThings();
            float maxForce = m_body.mass * -Physics.gravity.y * 2.5f;
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 origin = t.TransformPoint(m_mounts[i]) + t.up * lift;
                float reach = float.MaxValue;
                Vector3 surfaceNormal = Vector3.up;
                bool onWater = false;
                if (CastToGround(origin, sphere, -t.up, length - sphere, out RaycastHit hit))
                {
                    reach = hit.distance + sphere;
                    surfaceNormal = hit.normal;
                }

                // A roller is round: ground rising just ahead of it (or behind, backing up) lifts it before it gets there, by as much
                // as its curve meets it. A kerb or a step up to over half its height rolls up instead of stopping it dead.
                for (int s = 0; s < s_rollerProfile.Length; s++)
                {
                    float dx = s_rollerProfile[s] * feel;
                    float drop = feel - Mathf.Sqrt(feel * feel - dx * dx);
                    if (CastToGround(origin + t.forward * dx, sphere, -t.up, length - sphere, out RaycastHit ahead)
                        && ahead.distance + sphere + drop < reach
                        && (reach == float.MaxValue || reach - (ahead.distance + sphere + drop) < m_wheelRadius * 0.9f))   // (not a wall it couldn't climb)
                    {
                        reach = ahead.distance + sphere + drop;
                        surfaceNormal = ahead.normal;
                    }
                }
                if (waterDriving)
                {
                    // The water is a soft floor the rollers ride half sunk in (it rises and falls with the waves, so the car bobs).
                    // Whichever is higher under this corner carries it, the bottom or the water: shallows to open sea without a seam.
                    float surface = Floating.GetWaterLevel(origin, ref m_water) - m_wheelRadius * 0.5f;
                    float water = (origin.y - surface) / Mathf.Max(0.3f, t.up.y);
                    if (water < reach && water < length)
                    {
                        reach = water;
                        surfaceNormal = Vector3.up;
                        onWater = true;
                    }
                }
                if (reach < length)
                {
                    float compress = Mathf.Clamp(length - reach, 0f, travel + lift);
                    if (compress > m_compress[i] && m_compress[i] > 0f)
                    {
                        compress = Mathf.Min(compress, m_compress[i] + rise * dt);   // (from the air it takes the whole hit: no sinking in)
                    }
                    m_compress[i] = compress;
                    Vector3 hub = origin - t.up * (reach - m_wheelRadius);
                    float vUp = Vector3.Dot(m_body.GetPointVelocity(hub), t.up);
                    float force = Mathf.Clamp(k * compress - c * vUp, 0f, maxForce);
                    m_body.AddForceAtPosition(t.up * force, hub);
                    grounded++;
                    normal += surfaceNormal;
                    if (onWater)
                    {
                        wet++;
                    }
                }
                else
                {
                    m_compress[i] = 0f;
                }
            }

            // Wedged on a rock with the pedals going: a small hop up and forward frees it
            m_stuckFor = driven && fuelled && throttle > 0.1f && m_body.linearVelocity.sqrMagnitude < 0.09f ? m_stuckFor + dt : 0f;
            if (m_stuckFor > 1.2f)
            {
                m_stuckFor = 0f;
                m_body.position += Vector3.up * 0.35f;
                m_body.linearVelocity = t.forward * 1.5f + Vector3.up * 1.5f;
            }

            // Rolled over with the driver in it: they let go rather than being pinned
            m_flippedFor = t.up.y < 0.1f && driven ? m_flippedFor + dt : 0f;
            if (m_flippedFor > 0.6f && Player.m_localPlayer != null && (object)Player.m_localPlayer.GetDoodadController() == this)
            {
                m_flippedFor = 0f;
                Player.m_localPlayer.StopDoodadControl();
            }

            Vector3 up = grounded > 0 ? normal.normalized : Vector3.up;

            // It rights itself a little about its long axis
            {
                Vector3 axis = t.forward;
                float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(up, axis), t.up, axis) * Mathf.Deg2Rad;
                float rolling = Vector3.Dot(m_body.angularVelocity, axis);
                const float gain = 1.2f;
                m_body.angularVelocity += axis * (Mathf.MoveTowards(rolling, -roll * 5f * gain, 14f * gain * dt) - rolling);
            }
            m_grounded = grounded;
            m_wet = wet;
            bool afloat = wet > 0 && wet == grounded;   // every corner that carries it is on the water
            if (grounded == 0)
            {
                m_airTime += dt;
                m_airVy = m_body.linearVelocity.y;
                return;   // in the air: gravity and what it has
            }
            if (m_airTime > 0.25f && driven && Mathf.Abs(m_airVy) > 2.5f)
            {
                m_sound?.Thud(Mathf.Abs(m_airVy) / 12f);   // back down after a jump
            }
            m_airTime = 0f;

            Vector3 forward = Vector3.ProjectOnPlane(t.forward, up).normalized;
            Vector3 right = Vector3.Cross(up, forward);
            Vector3 v = m_body.linearVelocity;
            float along = Vector3.Dot(v, forward);
            float side = Vector3.Dot(v, right);
            if (driven && fuelled && Mathf.Abs(throttle) > 0.1f)
            {
                BurnFuel(Mathf.Abs(along) * dt);   // driving under power burns it, by the distance
            }
            float share = grounded / (float)n;
            if (driven)
            {
                Smash(along);
            }

            // Forward and back: W to go (Shift for more), S to brake and then back up, nothing held and it rolls to a stop
            float cruise = CruiseSpeed * (afloat ? WaterSpeed : 1f);
            float top = TopSpeed * (afloat ? WaterSpeed : 1f);
            float accel = GetSettings().Acceleration.Value;
            float target, rate;
            if (!driven) { target = 0f; rate = 12f; }   // parked: held where it stands
            else if (handbrake) { target = 0f; rate = HandbrakeStop * (afloat ? WaterGrip : 1f); }   // the rollers locked: no drive, it skids to a stop
            else if (throttle > 0.1f && fuelled) { target = (run ? top : cruise) * throttle; rate = along < target ? accel : accel * 1.5f; }
            else if (throttle < -0.1f || brake) { target = along > 1f || !fuelled ? 0f : -GetSettings().ReverseSpeed.Value * Mathf.Max(0.3f, -throttle); rate = along > 0f ? accel * 2f : accel * 0.6f; }
            else { target = 0f; rate = GetSettings().Coasting.Value; }

            // Hills: what the slope takes off it (or adds, heading down) is given back while it drives or brakes against it, so it
            // climbs much as it goes on the flat. Not on the steepest slopes: past those it slides back as before.
            float pull = Vector3.Dot(Physics.gravity, forward);   // m/s^2 along its nose: below 0 heading uphill
            float against = -pull * Mathf.Sign(target - along);    // above 0: the slope works against where it is going
            if (driven && against > 0f && !afloat)
            {
                float slope = Vector3.Angle(up, Vector3.up);
                float fade = 1f - Mathf.Clamp01((slope - SteepestClimb) / (SteepestClimb * 0.5f));
                rate += against * GetSettings().HillPower.Value * fade;
            }
            float newAlong = Mathf.MoveTowards(along, target, rate * dt * share);
            float cap = Mathf.Max(Mathf.Abs(along), Mathf.Abs(target));
            newAlong = Mathf.Clamp(newAlong, -cap, cap);

            // The handbrake at speed: the locked rollers lose their grip and it slides. It comes on quickly and eases off after letting
            // go, so it doesn't snap back into line.
            float planar = Mathf.Sqrt(along * along + side * side);
            float slideTo = handbrake ? Mathf.Clamp01((planar - SlideFrom) / SlideFull) : 0f;
            m_slide = Mathf.MoveTowards(m_slide, slideTo, (slideTo > m_slide ? 4f : 1.5f) * dt);

            // Turning: the rollers never steer, the whole car yaws. A wider circle at speed, and it can shuffle round on the spot.
            // Sliding, the tail swings out: a tighter turn, from how fast it is going whichever way that is.
            float speed = Mathf.Lerp(Mathf.Abs(along), planar, m_slide);
            float radius = Mathf.Lerp(MinRadius, MinRadius * 2.5f, Mathf.Clamp01(speed / Mathf.Max(1f, top)));
            radius = Mathf.Lerp(radius, MinRadius * 0.8f, m_slide);
            float maxRate = Mathf.Min(speed / radius, GetSettings().TurnRate.Value * Mathf.Deg2Rad * (1f + 0.5f * m_slide));
            if (fuelled)
            {
                maxRate = Mathf.Max(maxRate, GetSettings().TurnInPlace.Value * Mathf.Deg2Rad);   // (the engine turns it on the spot: not out of fuel)
            }
            if (m_slide < 0.1f)
            {
                m_turnSign = along < -0.5f ? -1f : 1f;   // (not mid-slide: spun past sideways, the steering would flip)
            }
            float wanted = m_steer * maxRate * m_turnSign;
            float yawNow = Vector3.Dot(m_body.angularVelocity, up);
            float yawNew = Mathf.MoveTowards(yawNow, wanted, (Mathf.Abs(wanted) < Mathf.Abs(yawNow) ? 6f : 4f) * dt);   // (eases into a turn, a little quicker out)
            m_body.angularVelocity += up * (yawNew - yawNow);

            // The slide is taken out, and the velocity turns with the heading, so it follows its nose instead of drifting. Sliding on
            // the handbrake, much less of either: it carries on the way it was going while its nose comes round.
            float gripNow = GetSettings().SlideGrip != null ? Mathf.Lerp(GetSettings().Grip.Value, GetSettings().SlideGrip.Value, m_slide) : GetSettings().Grip.Value;
            float newSide = side * Mathf.Exp(-gripNow * (afloat ? WaterGrip : 1f) * dt * share * (driven ? 1f : 4f));
            Vector3 newV = v + forward * (newAlong - along) + right * (newSide - side);

            // Parked: its rollers held, it grips the ground against the slope's pull downhill (which otherwise crept it a little further
            // down every step, between the steps that stop it) as far as it could climb it, and once it has all but stopped it stands still.
            // With someone at the wheel too, while it is all but stopped and they press neither W nor S: it waits where it is (rolling, it
            // still coasts as before).
            bool waiting = driven && Mathf.Abs(throttle) <= 0.1f && Vector3.ProjectOnPlane(v, up).sqrMagnitude < 0.5f * 0.5f;
            if ((!driven || waiting) && !afloat)
            {
                float slope = Vector3.Angle(up, Vector3.up);
                float hold = 1f - Mathf.Clamp01((slope - SteepestClimb) / (SteepestClimb * 0.5f));
                m_body.AddForce(-Vector3.ProjectOnPlane(Physics.gravity, up) * (hold * share), ForceMode.Acceleration);
                Vector3 flat = Vector3.ProjectOnPlane(newV, up);
                if (flat.sqrMagnitude < 0.5f * 0.5f)
                {
                    newV -= flat * share;
                }
            }
            float follow = Mathf.Lerp(1f, 0.15f, m_slide);
            m_body.linearVelocity = Quaternion.AngleAxis(yawNew * Mathf.Rad2Deg * dt * follow, up) * newV;
        }

        /// <summary>
        /// The driver's game, while it moves fast enough: standing trees, logs, stumps and stone in a box just ahead of it (behind, backing
        /// up) take a hit no axe or pickaxe could match, through the game's own damage, so they fall, split and drop wood and stone as
        /// usual. Anything else (buildings, creatures, the car itself) is left alone. Each thing it smashes costs it a little speed.
        /// The bike smashes nothing (it has no such settings), but can still run creatures over.
        /// </summary>
        private void Smash(float along)
        {
            Player driver = Player.m_localPlayer;
            bool trees = GetSettings().Smash != null && GetSettings().Smash.Value;
            bool creatures = GetSettings().SmashCreatures.Value;
            float from = GetSettings().SmashSpeed != null ? GetSettings().SmashSpeed.Value : RunOverSpeed;
            if (!trees && !creatures || Mathf.Abs(along) < from || Time.time < m_smashAt
                || driver == null || (object)driver.GetDoodadController() != this)
            {
                return;
            }
            m_smashAt = Time.time + 0.1f;
            if (s_smashMask < 0)
            {
                s_smashMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "item");
            }

            Transform t = transform;
            float dir = along > 0f ? 1f : -1f;
            float reach = 0.8f + Mathf.Abs(along) * 0.25f;   // further ahead the faster it goes: the hit lands before the car does
            float bottom = m_bodyMin.y + 0.25f;               // (not the ground under it)
            Vector3 size = new Vector3(m_bodyMax.x - m_bodyMin.x + 0.4f, Mathf.Max(0.5f, m_bodyMax.y - bottom), reach);
            float z = dir > 0f ? m_bodyMax.z + reach * 0.5f - 0.3f : m_bodyMin.z - reach * 0.5f + 0.3f;
            Vector3 centre = t.TransformPoint(new Vector3((m_bodyMin.x + m_bodyMax.x) * 0.5f, bottom + size.y * 0.5f, z));

            int count = trees ? Physics.OverlapBoxNonAlloc(centre, size * 0.5f, s_smashHits, t.rotation, s_smashMask, QueryTriggerInteraction.Ignore) : 0;
            int smashed = 0;
            for (int i = 0; i < count; i++)
            {
                Collider part = s_smashHits[i];
                if (part == null || part.attachedRigidbody == m_body)
                {
                    continue;
                }
                IDestructible target = part.GetComponentInParent<IDestructible>();
                Component thing = target as Component;
                if (thing == null || !Smashable(thing))
                {
                    continue;
                }
                int key = thing is MineRock ? part.GetInstanceID() : thing.GetInstanceID();   // (an old-style rock breaks a piece at a time)
                if (m_smashed.TryGetValue(key, out float until) && Time.time < until)
                {
                    continue;
                }
                m_smashed[key] = Time.time + 0.5f;

                HitData hit = new HitData();
                hit.m_damage.m_chop = SmashDamage;
                hit.m_damage.m_pickaxe = SmashDamage;
                hit.m_toolTier = 100;   // any tree, any stone
                hit.m_point = part.bounds.ClosestPoint(centre);
                hit.m_dir = t.forward * dir;
                hit.m_pushForce = Mathf.Abs(along) * 20f;
                hit.m_attacker = driver.GetZDOID();
                hit.m_hitCollider = part;
                if (thing is MineRock5)
                {
                    // A boulder or a deposit is many pieces: every one within reach of the path breaks
                    hit.m_point = centre;
                    hit.m_radius = Mathf.Max(size.x, size.y, size.z) * 0.6f;
                }
                target.Damage(hit);
                m_collector?.Note(hit.m_point, SmashCollector.Window);
                smashed++;
            }
            if (creatures)
            {
                smashed += RunOver(driver, centre, size, t.rotation, t.forward * dir, Mathf.Abs(along));
            }
            if (smashed > 0)
            {
                m_body.linearVelocity *= Mathf.Pow(0.94f, Mathf.Min(smashed, 3));
            }
            if (m_smashed.Count > 64)
            {
                s_expired.Clear();   // (one list for all of them: this runs every look while it remembers many)
                foreach (KeyValuePair<int, float> entry in m_smashed)
                {
                    if (Time.time > entry.Value)
                    {
                        s_expired.Add(entry.Key);
                    }
                }
                foreach (int gone in s_expired)
                {
                    m_smashed.Remove(gone);
                }
                s_expired.Clear();
            }
        }

        /// <summary>
        /// The driver's game, with "Run Over Creatures" on: creatures in the same box that are smaller than the car (shorter and narrower)
        /// are killed outright, credited to the driver so they drop as usual. Players, tamed animals and bosses are never hurt; anything as
        /// big as the car or bigger (a troll) is not either. Returns how many it hit.
        /// </summary>
        private int RunOver(Player driver, Vector3 centre, Vector3 size, Quaternion rotation, Vector3 dir, float speed)
        {
            if (s_creatureMask < 0)
            {
                s_creatureMask = LayerMask.GetMask("character", "character_net", "character_noenv");
            }
            Vector3 scale = transform.lossyScale;
            float carHeight = (m_bodyMax.y - m_bodyMin.y) * scale.y;
            float carWidth = (m_bodyMax.x - m_bodyMin.x) * scale.x;

            int hits = 0;
            int count = Physics.OverlapBoxNonAlloc(centre, size * 0.5f, s_smashHits, rotation, s_creatureMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Character creature = s_smashHits[i] != null ? s_smashHits[i].GetComponentInParent<Character>() : null;
                if (creature == null || creature.IsPlayer() || creature.IsDead() || creature.IsTamed() || creature.IsBoss())
                {
                    continue;
                }
                Collider body = creature.GetCollider();
                if (body != null)
                {
                    Vector3 extent = body.bounds.size;
                    if (extent.y >= carHeight || Mathf.Max(extent.x, extent.z) >= carWidth)
                    {
                        continue;   // as big as the car or bigger: it bounces off
                    }
                }
                if (m_smashed.TryGetValue(creature.GetInstanceID(), out float until) && Time.time < until)
                {
                    continue;
                }
                m_smashed[creature.GetInstanceID()] = Time.time + 0.5f;

                HitData hit = new HitData();
                hit.m_damage.m_damage = Mathf.Max(1000f, creature.GetMaxHealth() * 10f);   // (untyped: no resistance stops it)
                hit.m_point = creature.GetCenterPoint();
                hit.m_dir = (dir + Vector3.up * 0.3f).normalized;
                hit.m_pushForce = speed * 30f;
                hit.m_attacker = driver.GetZDOID();
                creature.Damage(hit);
                m_collector?.Note(creature.transform.position, SmashCollector.CreatureWindow);
                hits++;
            }
            return hits;
        }

        /// <summary>Trees, logs and stone: standing trees, fallen logs, boulders and deposits, and the stumps, rocks and bushes among the small things.</summary>
        private static bool Smashable(Component thing)
        {
            if (thing is TreeBase || thing is TreeLog || thing is MineRock || thing is MineRock5)
            {
                return true;
            }
            if (thing is Destructible destructible)
            {
                if (destructible.m_destructibleType == DestructibleType.Tree)
                {
                    return true;   // stumps
                }
                // (by name too: vanilla calls its stumps "_Stub"/"stubbe", mods such as RtDBiomes "Stump", and not every one is typed Tree)
                string name = Utils.GetPrefabName(destructible.gameObject).ToLowerInvariant();
                return name.Contains("rock") || name.Contains("stone") || name.Contains("boulder") || name.Contains("stub")
                    || name.Contains("stump") || name.Contains("bush") || name.Contains("shrub");
            }
            return false;
        }

        /// <summary>The nearest ground under a corner: anything solid that isn't part of the car itself.</summary>
        private bool CastToGround(Vector3 origin, float radius, Vector3 direction, float distance, out RaycastHit nearest)
        {
            nearest = default;
            bool found = false;
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, s_hits, distance, s_groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = s_hits[i];
                if (hit.collider.attachedRigidbody == m_body || hit.distance <= 0f && hit.point == Vector3.zero || Small(hit.collider))
                {
                    continue;   // the car's own parts, something the cast started inside, or a pebble it rolls over
                }
                if (!found || hit.distance < nearest.distance)
                {
                    nearest = hit;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// Small loose things (rocks, stumps, bushes, branches: shorter than <see cref="SmallHeight"/> and narrower than
        /// <see cref="SmallWidth"/>) that the car rolls over as if they weren't there. Never the ground, a building, or anything that
        /// moves (a creature, a cart).
        /// </summary>
        private bool Small(Collider part)
        {
            if (part == null)
            {
                return false;
            }
            if (s_small.TryGetValue(part, out bool small))
            {
                return small;
            }
            if (s_small.Count > 2048)
            {
                s_small.Clear();
            }
            Vector3 size = part.bounds.size;
            float scale = Mathf.Max(0.1f, transform.lossyScale.y);
            small = !(part is TerrainCollider) && part.attachedRigidbody == null && size.y < SmallHeight * scale
                && Mathf.Max(size.x, size.z) < SmallWidth * scale && part.GetComponentInParent<Heightmap>() == null
                && part.GetComponentInParent<Piece>() == null;
            s_small[part] = small;
            return small;
        }

        /// <summary>
        /// The owner's game, a few times a second: small things around the car (and where it is heading) are told not to collide with
        /// it before it reaches them, so the body and rollers pass over them instead of knocking against them.
        /// </summary>
        private void ClearSmallThings()
        {
            if (Time.time < m_clearAt)
            {
                return;
            }
            m_clearAt = Time.time + 0.1f;
            Transform t = transform;
            Vector3 ahead = m_body.linearVelocity * 0.3f;
            Vector3 half = (m_bodyMax - m_bodyMin) * 0.5f;
            Vector3 extents = Vector3.Scale(half, t.lossyScale) + Vector3.one * (0.6f + ahead.magnitude * 0.5f);
            Vector3 centre = t.TransformPoint((m_bodyMin + m_bodyMax) * 0.5f) + ahead * 0.5f;
            int count = Physics.OverlapBoxNonAlloc(centre, extents, s_smashHits, t.rotation, s_groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider thing = s_smashHits[i];
                if (thing != null && thing.attachedRigidbody != m_body && Small(thing))
                {
                    Ignore(thing, true);
                }
            }
        }

        // (one that got past the look-ahead: the first touch still lands, the rest don't)
        private void OnCollisionEnter(Collision collision)
        {
            if (m_nview != null && m_nview.IsValid() && Small(collision.collider))
            {
                Ignore(collision.collider, true);
            }
        }

        // ---- every game: rollers, seats -------------------------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || !m_nview.IsValid())
            {
                return;
            }

            // The rollers turn with how far it has rolled (from where it is, so every game can tell)
            Vector3 pos = transform.position;
            Vector3 moved = (pos - m_lastPos) / dt;
            float along = Vector3.Dot(moved, transform.forward);
            m_lastPos = pos;
            m_velocity = Vector3.Lerp(m_velocity, moved, Mathf.Clamp01(dt * 8f));
            m_speed = Mathf.Lerp(m_speed, along, Mathf.Clamp01(dt * 8f));
            bool jumpKey = SeatUser(DriverSeat) != 0L && m_nview.GetZDO().GetBool(HandbrakeKey, false);
            bool locked = jumpKey && !m_wheelie;   // (on the handbrake they skid)
            if (!locked)
            {
                m_spin = (m_spin + m_speed / Mathf.Max(0.05f, m_wheelRadius) * Mathf.Rad2Deg * dt) % 360f;
            }
            Quaternion spin = Quaternion.Euler(m_spin, 0f, 0f);
            m_frontAxle.localRotation = m_frontSpinRest * spin;
            m_backAxle.localRotation = m_backSpinRest * spin;

            // The engine runs while someone is in the driver's seat; the rollers rumble, and squeal in a hard corner
            float yaw = transform.eulerAngles.y;
            m_yawRate = Mathf.Lerp(m_yawRate, Mathf.DeltaAngle(m_lastYaw, yaw) * Mathf.Deg2Rad / dt, Mathf.Clamp01(dt * 8f));
            m_lastYaw = yaw;
            if (m_leanPivot != null)
            {
                // A bike leans into a turn as far as the turn calls for (its speed times how fast it turns), and stands up out of it.
                // Every game works it out from how it moves, so nothing is sent. (Not in the air: it holds what it had.)
                if (m_grounded > 0 || !m_nview.IsOwner())
                {
                    float lean = Mathf.Clamp(-Mathf.Atan(m_speed * m_yawRate / 9.81f) * Mathf.Rad2Deg, -m_leanMax, m_leanMax);
                    m_lean = Mathf.Lerp(m_lean, lean, Mathf.Clamp01(dt * 5f));
                }
                Quaternion leaned = Quaternion.AngleAxis(m_lean, Vector3.forward);

                // The wheelie: the jump key held while it goes forward faster than a walk brings the front up (wobbling a little at the
                // top, held on its balance point) about where the back wheel meets the ground; let go, or slow down, and it comes back
                // down with a thump. Only what you see tips back: the body stays level, so it can't flip over. Every game shows it from
                // the key, which the rider's game writes for everyone.
                if (m_wheelie)
                {
                    bool up = jumpKey && m_speed > 2f;
                    float target = up ? m_wheelieMax + Mathf.Sin(Time.time * 2.7f) * 3f : 0f;
                    float was = m_wheelieAngle;
                    m_wheelieAngle = Mathf.MoveTowards(m_wheelieAngle, target, (target > m_wheelieAngle ? 60f : 110f) * dt);
                    m_wheeliePeak = Mathf.Max(m_wheeliePeak, m_wheelieAngle);
                    if (was > 0f && m_wheelieAngle <= 0f)
                    {
                        if (m_wheeliePeak > 10f)
                        {
                            m_sound?.Thud(Mathf.Clamp01(m_wheeliePeak / 60f));   // the front wheel back on the ground
                        }
                        m_wheeliePeak = 0f;
                    }
                }
                Quaternion pitch = Quaternion.AngleAxis(-m_wheelieAngle, Vector3.right);
                Vector3 contact = new Vector3(0f, m_backRest.y - m_wheelRadius, m_backRest.z);
                m_leanPivot.localRotation = pitch * leaned * m_leanRest;
                m_leanPivot.localPosition = contact + pitch * (m_leanRestPos - contact);
            }
            if (m_sound != null)
            {
                const float lateralGrip = 14f;   // the sideways acceleration (m/s^2) where the squeal is at its loudest
                float slip = Mathf.Clamp01((Mathf.Abs(m_speed * m_yawRate) - 0.5f * lateralGrip) / (0.5f * lateralGrip));
                float sideways = Mathf.Abs(Vector3.Dot(m_velocity, transform.right));
                slip = Mathf.Max(slip, Mathf.Clamp01((sideways - 1.5f) / 3f));   // sliding sideways
                if (locked)
                {
                    slip = Mathf.Max(slip, Mathf.Clamp01((Vector3.ProjectOnPlane(m_velocity, transform.up).magnitude - 1.5f) / 5f));   // skidding on locked rollers
                }
                float speedFraction = Mathf.Clamp01(Mathf.Abs(m_speed) / Mathf.Max(1f, TopSpeed));
                m_sound.Tick(SeatUser(DriverSeat) != 0L && Fuelled, speedFraction, !m_nview.IsOwner() || m_grounded > m_wet, slip);   // (no rolling or squeal afloat; no engine out of fuel)

                // Backing up with someone at the wheel: it beeps (a little either way of the line, so creeping doesn't stutter it)
                m_reversing = SeatUser(DriverSeat) != 0L && (m_reversing ? m_speed < -0.1f : m_speed < -0.3f);
                m_sound.TickBeep(m_reversing && !m_bike);   // (the bike backs up quietly)
            }

            // The steering wheel turns with the steering (to the right for right)
            if (m_steeringWheel != null)
            {
                float steer = m_nview.IsOwner() ? m_steer : m_nview.GetZDO().GetFloat(SteerKey, 0f);
                m_steerShown = Mathf.MoveTowards(m_steerShown, steer, 6f * dt);
                m_steeringWheel.localRotation = m_steeringRest * Quaternion.AngleAxis(m_steerShown * m_steeringTurn, m_steeringAxis);
            }

            m_splash?.Tick(m_velocity, m_speed, m_sound);
            m_wake?.Tick(m_velocity, m_speed);
            m_skids?.Tick(m_velocity, locked);
            SnapSeated();
            UpdateLights();
            UpdateHorn();
            UpdateChestLid();

            // This game's player left a seat (jump, E, or knocked off): the seat is free again. Not just after asking for a seat:
            // the answer and the seat's new user can arrive in either order, so for a moment the two can disagree.
            Player me = Player.m_localPlayer;
            if (me != null && Time.time - m_claimedAt > 2f)
            {
                int seat = SeatOf(me);
                if (seat >= 0)
                {
                    bool seated = me.IsAttached() && Vector3.Distance(me.transform.position, m_seats[seat].position) < 1f;
                    if (!seated)
                    {
                        if ((object)me.GetDoodadController() == this)
                        {
                            me.StopDoodadControl();   // (OnUseStop releases the seat)
                        }
                        else
                        {
                            Release(me, seat);
                        }
                    }
                }
                else if ((object)me.GetDoodadController() == this)
                {
                    me.StopDoodadControl();   // lost the seat (the owner gave it away after a disconnect)
                }
            }
        }

        // The driver's game: the horn key, sent to everyone. Any game: the horn stops if no "off" came in time.
        private void UpdateHorn()
        {
            Player me = Player.m_localPlayer;
            bool driving = me != null && (object)me.GetDoodadController() == this;
            bool held = driving && !Typing() && (MainConfig.Held(MainConfig.hornKey.Value) || m_padHorn);
            if (held != m_hornHeld || held && Time.time > m_hornUntil - 3f)
            {
                m_hornHeld = held;
                m_nview.InvokeRPC(ZNetView.Everybody, RpcHorn, held);   // (also again every few seconds while held: the others' safety stop)
            }
            if (m_sound != null)
            {
                if (Time.time > m_hornUntil)
                {
                    m_sound.Horn(false);
                }
                m_sound.TickHorn();
            }
        }

        private void RPC_Horn(long sender, bool on)
        {
            m_hornUntil = on ? Time.time + 5f : 0f;
            m_sound?.Horn(on);
        }

        /// <summary>
        /// Every game: the chest's lid is open while someone has the chest open. The game's own chest only looks again for the other
        /// games when what is in it changes, so they would see it shut (or left open); and the car changing hands (someone taking the
        /// wheel) can leave its "in use" behind. The owner's game writes whether it really is open; every game shows that.
        /// </summary>
        private void UpdateChestLid()
        {
            if (m_chest == null || (m_chest.m_open == null && m_chest.m_closed == null))
            {
                return;
            }
            ZDO zdo = m_nview.GetZDO();
            bool open;
            if (m_nview.IsOwner())
            {
                open = m_chest.IsInUse();
                if ((zdo.GetInt(ZDOVars.s_inUse) == 1) != open)
                {
                    zdo.Set(ZDOVars.s_inUse, open ? 1 : 0);
                }
            }
            else
            {
                open = zdo.GetInt(ZDOVars.s_inUse) == 1;
            }
            if (open == m_lidOpen && (m_chest.m_open == null || m_chest.m_open.activeSelf == open))
            {
                return;
            }
            m_lidOpen = open;
            if (m_chest.m_open != null)
            {
                m_chest.m_open.SetActive(open);
            }
            if (m_chest.m_closed != null)
            {
                m_chest.m_closed.SetActive(!open);
            }
        }

        private static bool Typing()
        {
            return (Chat.instance != null && Chat.instance.HasFocus()) || Console.IsVisible() || TextInput.IsVisible() || Menu.IsVisible() || InventoryGui.IsVisible();
        }

        private void UpdateLights()
        {
            if (m_headLights == null || m_tailLights == null)
            {
                return;
            }
            ApplyHeadlightBeam();
            bool driven = SeatUser(DriverSeat) != 0L;
            bool dark = !EnvMan.IsDaylight() || (Player.m_localPlayer != null && Player.m_localPlayer.InInterior());
            bool braking = driven && m_nview.GetZDO().GetBool(BrakeKey, false);
            int state = (driven ? 1 : 0) | (dark ? 2 : 0) | (braking ? 4 : 0);
            if (state == m_lightState)
            {
                return;   // nothing changed: the lights and lenses stay as they are
            }
            m_lightState = state;
            bool on = driven && dark;
            bool tail = driven && (dark || braking);
            if (m_headSwitch != null && m_tailSwitch != null)
            {
                // The model's own lights: switched on and off whole; the tail lamps brighter while it brakes
                if (m_tailIntensity == null)
                {
                    m_tailIntensity = new float[m_tailLights.Length];
                    for (int i = 0; i < m_tailLights.Length; i++)
                    {
                        m_tailIntensity[i] = m_tailLights[i] != null ? m_tailLights[i].intensity : 1f;
                    }
                }
                m_headSwitch.SetActive(on);
                m_tailSwitch.SetActive(tail);
                for (int i = 0; i < m_tailLights.Length; i++)
                {
                    if (m_tailLights[i] != null)
                    {
                        m_tailLights[i].intensity = m_tailIntensity[i] * (braking ? 1.6f : 1f);
                    }
                }
                Glow(m_headLenses, on ? 1f : 0f, m_headGlow);
                Glow(m_tailLenses, driven ? (braking ? 1.6f : (dark ? 1f : 0.35f)) : 0f, m_tailGlow);
                return;
            }
            foreach (Light light in m_headLights)
            {
                if (light != null)
                {
                    light.enabled = on;
                }
            }
            foreach (Light light in m_tailLights)
            {
                if (light != null)
                {
                    light.enabled = tail;
                    light.intensity = braking ? 1.6f : 0.5f;
                }
            }
            Glow(m_headLenses, on ? 1f : 0f, m_headGlow);
            Glow(m_tailLenses, driven ? (braking ? 3f : (dark ? 1f : 0.35f)) : 0f, m_tailGlow);
        }

        /// <summary>The headlights' spot lights given the range and beam angle from the settings, whenever those change.</summary>
        private void ApplyHeadlightBeam()
        {
            VehicleSettings settings = GetSettings();
            if (m_headSpots == null || settings.HeadlightRange == null || settings.HeadlightAngle == null)
            {
                return;
            }
            float range = settings.HeadlightRange.Value, angle = settings.HeadlightAngle.Value;
            if (range == m_spotRange && angle == m_spotAngle)
            {
                return;
            }
            m_spotRange = range;
            m_spotAngle = angle;
            if (m_spotInner == null)
            {
                m_spotInner = new float[m_headSpots.Length];
                for (int i = 0; i < m_headSpots.Length; i++)
                {
                    m_spotInner[i] = m_headSpots[i] != null ? m_headSpots[i].innerSpotAngle : 0f;
                }
            }
            for (int i = 0; i < m_headSpots.Length; i++)
            {
                Light spot = m_headSpots[i];
                if (spot != null)
                {
                    spot.range = range;
                    spot.spotAngle = angle;
                    spot.innerSpotAngle = Mathf.Min(m_spotInner[i], angle);   // (the bright core never wider than the beam)
                }
            }
        }

        private static readonly List<Material> s_lensMaterials = new List<Material>();

        private void Glow(Renderer[] lenses, float strength, Color colour)
        {
            if (lenses == null)
            {
                return;
            }
            foreach (Renderer lens in lenses)
            {
                if (lens == null)
                {
                    continue;
                }
                // A lamp that shares its mesh with other materials (the one-seat car's lamps and their wooden holders) lights only its
                // lantern material, not the wood
                bool lanternOnly = false;
                lens.GetSharedMaterials(s_lensMaterials);
                if (s_lensMaterials.Count > 1)
                {
                    for (int i = 0; i < s_lensMaterials.Count; i++)
                    {
                        if (s_lensMaterials[i] != null && s_lensMaterials[i].name.StartsWith("Lantern"))
                        {
                            lanternOnly = true;
                            lens.GetPropertyBlock(m_block, i);
                            m_block.SetColor(EmissionId, colour * strength);
                            lens.SetPropertyBlock(m_block, i);
                        }
                    }
                }
                if (!lanternOnly)
                {
                    lens.GetPropertyBlock(m_block);
                    m_block.SetColor(EmissionId, colour * strength);
                    lens.SetPropertyBlock(m_block);
                }
            }
        }

        private void LateUpdate()
        {
            if (!m_nview.IsValid())
            {
                return;
            }
            // Other games' players in the seats: their place reaches this game late, so they would trail behind a moving car
            // and their bodies would bump into it. They are put on this game's copy of the seat.
            HashSet<Collider> seatedNow = null;
            for (int seat = 0; seat < SeatCount; seat++)
            {
                long id = SeatUser(seat);
                if (id == 0L)
                {
                    continue;
                }
                foreach (Player p in Player.GetAllPlayers())
                {
                    if (p == null || UserOf(p) != id || Vector3.Distance(p.transform.position, m_seats[seat].position) > 8f)
                    {
                        continue;
                    }
                    if (p != Player.m_localPlayer || p.IsAttached())
                    {
                        p.transform.SetPositionAndRotation(m_seats[seat].position, m_seats[seat].rotation);
                    }
                    Collider body = p.GetCollider();
                    if (body != null)
                    {
                        (seatedNow ??= new HashSet<Collider>()).Add(body);
                    }
                }
            }
            if (seatedNow != null)
            {
                foreach (Collider body in seatedNow)
                {
                    if (m_ignoring.Add(body))
                    {
                        Ignore(body, true);
                    }
                }
            }
            UpdateDriverArms();
            if (m_ignoring.Count > (seatedNow?.Count ?? 0))
            {
                m_ignoring.RemoveWhere(body =>
                {
                    if (seatedNow != null && seatedNow.Contains(body))
                    {
                        return false;
                    }
                    if (body != null)
                    {
                        Ignore(body, false);
                    }
                    return true;
                });
            }
        }

        /// <summary>
        /// Every frame, every game: the players in the seats are put on them. The game only does it for its own player in the physics
        /// step, and the car is drawn smoothly between those, so they (and the camera behind them) would judder against it.
        /// </summary>
        private void SnapSeated()
        {
            for (int seat = 0; seat < SeatCount; seat++)
            {
                long id = SeatUser(seat);
                if (id == 0L)
                {
                    continue;
                }
                foreach (Player p in Player.GetAllPlayers())
                {
                    if (p != null && UserOf(p) == id && (p != Player.m_localPlayer || p.IsAttached())
                        && Vector3.Distance(p.transform.position, m_seats[seat].position) < 8f)
                    {
                        p.transform.SetPositionAndRotation(m_seats[seat].position, m_seats[seat].rotation);
                    }
                }
            }
        }

        // Every game: whoever is at the wheel holds it
        private void UpdateDriverArms()
        {
            if (m_arms == null)
            {
                return;
            }
            Player driver = null;
            long id = SeatUser(DriverSeat);
            if (id != 0L)
            {
                foreach (Player p in Player.GetAllPlayers())
                {
                    if (p != null && UserOf(p) == id && (p != Player.m_localPlayer || p.IsAttached())
                        && Vector3.Distance(p.transform.position, m_seats[DriverSeat].position) < 3f)
                    {
                        driver = p;
                        break;
                    }
                }
            }
            m_arms.Tick(driver, m_seats[DriverSeat]);
        }

        private void Ignore(Collider body, bool ignore)
        {
            foreach (Collider part in m_colliders)
            {
                if (part != null)
                {
                    Physics.IgnoreCollision(body, part, ignore);
                }
            }
        }
    }
}
