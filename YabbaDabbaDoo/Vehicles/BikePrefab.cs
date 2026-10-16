using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using static YabbaDabbaDoo.Vehicles.CarPrefab;
using static YabbaDabbaDoo.PieceAssets;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// Turns the bundle's mm_flintstone_bike (a static piece: ZNetView, Piece, WearNTear, one Chair seat, mesh colliders) into a vehicle
    /// and puts it in the hammer menu: the car's own FlintstoneCar, with one seat, handlebars that turn, its two wheels one behind the
    /// other, and everything you see of it (rider and lamps included) leaning into the turns and tipping back in a wheelie (the jump key). Done on a clone at load time, like the car.
    /// </summary>
    internal static class BikePrefab
    {
        internal const string PrefabName = "mm_flintstone_bike";
        private const float Mass = 250f;           // kg: lighter than the car (the springs are worked out from it, so it rides the same)
        private const float HandlebarTurn = 35f;   // degrees the handlebars turn at full lock
        private const float LeanMax = 30f;         // degrees it leans at most
        private const float WheelieMax = 35f;      // degrees the front comes up in a wheelie
        // Its springs, against the car's (0.35 m, 0.45, 4 m/s): longer and softer, pushed in more gently, and feeling an edge coming
        // from as far off as the car's rollers do (its own wheels are half their size, so on their own it would take each one sharp)
        private const float Travel = 0.5f;          // metres each spring can move
        private const float Damping = 0.5f;         // of their bounce (a little more than the car: the softer springs mustn't bob)
        private const float SpringRise = 2.5f;      // metres per second a spring can be pushed in at most
        private const float FeelRadius = 0.55f;     // metres: the edge-feeling size of its wheels
        private const float HornPitch = 1.5f;      // its horn and reversing beep, against the car's (higher, and the beeps quicker)

        internal static void Register()
        {
            GameObject source = YabbaDabbaDooMod.ydd.LoadAsset<GameObject>(PrefabName);
            if (source == null)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] " + PrefabName + " is not in the asset bundle: no bike.");
                return;
            }
            if (PieceManager.Instance.GetPiece(PrefabName) != null)
            {
                return;   // (already added)
            }

            // (cloned by hand, as the car is: the bundle's model has the same name)
            GameObject bike = AssetManager.Instance.ClonePrefab(source, PrefabName, Holder());
            if (bike == null || !Prepare(bike))
            {
                return;
            }

            CustomPiece piece = new CustomPiece(bike, fixReference: false, new PieceConfig
            {
                Name = "$piece_mm_flintstone_bike",
                Description = "$piece_mm_flintstone_bike_desc",
                PieceTable = "_HammerPieceTable",
                CraftingStation = StationName(MainConfig.Bike.Station.Value),
                Requirements = MainConfig.ParseCost(MainConfig.Bike.Cost.Value, MainConfig.Bike.DefaultCost)
            });

            PieceAssets.Init();
            Piece placed = bike.GetComponent<Piece>();
            if (placed != null && buildWood != null)
            {
                placed.m_placeEffect = buildWood;
            }
            WearNTear wear = bike.GetComponent<WearNTear>();
            if (wear != null)
            {
                if (hitWood != null)
                {
                    wear.m_hitEffect = hitWood;
                }
                if (breakWood != null)
                {
                    wear.m_destroyedEffect = breakWood;
                }
            }
            PieceManager.Instance.AddPiece(piece);
        }

        private static bool Prepare(GameObject bike)
        {
            Transform root = bike.transform;

            // A moving Rigidbody can't use concave mesh colliders: the model's go, and it gets boxes and round wheels of its own
            foreach (MeshCollider mc in bike.GetComponentsInChildren<MeshCollider>(true))
            {
                Object.DestroyImmediate(mc);
            }
            foreach (Transform empty in root.Cast<Transform>().Where(t => t.name.StartsWith("meshcollider")).ToList())
            {
                Object.DestroyImmediate(empty.gameObject);
            }

            // Everything you see goes under one pivot on the ground between the wheels: the bike leans about it. The model faces back
            // (its front wheel on -z), so the pivot is also turned round to face it forward as the car code expects.
            Transform lean = new GameObject("lean").transform;
            lean.SetParent(root, false);
            foreach (Transform child in root.Cast<Transform>().Where(c => c != lean).ToList())
            {
                child.SetParent(lean, true);
            }

            Transform frame = Part(root, "bike_frame");
            Transform wheelFront = Part(root, "bike_wheel_front");
            Transform wheelBack = Part(root, "bike_wheel_back");
            Transform bars = Part(root, "bike_handlebars");
            if (frame == null || wheelFront == null || wheelBack == null || bars == null)
            {
                Jotunn.Logger.LogError("[YabbaDabbaDoo] " + PrefabName + " needs children named bike_frame, bike_wheel_front, bike_wheel_back and bike_handlebars.");
                return false;
            }
            if (LocalBounds(root, wheelFront).center.z < LocalBounds(root, wheelBack).center.z)
            {
                lean.localRotation = Quaternion.Euler(0f, 180f, 0f);   // (a model already facing forward is left as it is)
            }

            // Sizes come from the meshes, so a reworked model in the bundle still fits
            Bounds frameBounds = LocalBounds(root, frame);
            Bounds frontBounds = LocalBounds(root, wheelFront);
            Bounds backBounds = LocalBounds(root, wheelBack);
            Bounds barsBounds = LocalBounds(root, bars);

            int layer = LayerMask.NameToLayer("vehicle");
            if (layer < 0)
            {
                layer = LayerMask.NameToLayer("piece");
            }

            // The colliders stay on the body, upright (only what you see leans): the frame, and the two wheels kept clear of the ground
            AddBox(root, "hull", new Vector3(frameBounds.center.x, frameBounds.min.y + 0.25f, frameBounds.center.z), new Vector3(frameBounds.size.x, 0.5f, frameBounds.size.z), layer);
            AddRoller(root, "wheel_front_collider", frontBounds, layer);
            AddRoller(root, "wheel_back_collider", backBounds, layer);

            // Each wheel turns about its own axle, leaning with the rest
            Transform frontAxle = MakeAxle(root, lean, "axle_front", wheelFront, frontBounds.center);
            Transform backAxle = MakeAxle(root, lean, "axle_back", wheelBack, backBounds.center);

            // The handlebars turn about the upright through their middle; the rider's hands hold their two ends
            Transform barsPivot = new GameObject("handlebar_pivot").transform;
            barsPivot.SetParent(lean, false);
            barsPivot.SetPositionAndRotation(root.TransformPoint(barsBounds.center), root.rotation);
            bars.SetParent(barsPivot, true);
            float inset = Mathf.Min(0.06f, barsBounds.extents.x * 0.2f);
            Vector3[] grips =
            {
                barsPivot.InverseTransformPoint(root.TransformPoint(new Vector3(barsBounds.min.x + inset, barsBounds.center.y, barsBounds.center.z))),
                barsPivot.InverseTransformPoint(root.TransformPoint(new Vector3(barsBounds.max.x - inset, barsBounds.center.y, barsBounds.center.z))),
            };

            Chair[] chairs = bike.GetComponentsInChildren<Chair>(true);
            if (chairs.Length < 1)
            {
                Jotunn.Logger.LogError("[YabbaDabbaDoo] " + PrefabName + " needs a seat (a SitPoint with a Chair).");
                return false;
            }
            Chair chair = chairs[0];
            Transform attach = chair.m_attachPoint != null ? chair.m_attachPoint : chair.transform;
            GameObject seatObject = chair.gameObject;
            foreach (Chair c in chairs)
            {
                Object.DestroyImmediate(c);
            }

            Rigidbody body = bike.AddComponent<Rigidbody>();
            body.mass = Mass;
            body.useGravity = true;
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            ZSyncTransform sync = bike.AddComponent<ZSyncTransform>();
            sync.m_syncPosition = true;
            sync.m_syncRotation = true;
            sync.m_syncBodyVelocity = true;

            WearNTear wear = bike.GetComponent<WearNTear>();
            if (wear != null)
            {
                wear.m_supports = false;
                wear.m_staticPosition = false;
                wear.m_noSupportWear = false;   // (back to front: false turns the wear off; see the car)
                wear.m_noRoofWear = false;
            }

            Piece piece = bike.GetComponent<Piece>();
            if (piece != null)
            {
                piece.m_canBeRemoved = true;
                piece.m_noInWater = true;
                piece.m_waterPiece = false;
            }

            FlintstoneCar vehicle = bike.AddComponent<FlintstoneCar>();
            vehicle.m_seats = new[] { attach };
            vehicle.m_frontAxle = frontAxle;
            vehicle.m_backAxle = backAxle;
            vehicle.m_wheelRadius = (frontBounds.extents.y + frontBounds.extents.z + backBounds.extents.y + backBounds.extents.z) * 0.25f;
            vehicle.m_halfTrack = Mathf.Max(0.2f, Mathf.Min(frontBounds.extents.x, backBounds.extents.x) * 0.8f);   // (its springs: across the wide stone wheels)
            Bounds whole = frameBounds;
            whole.Encapsulate(frontBounds);
            whole.Encapsulate(backBounds);
            whole.Encapsulate(barsBounds);
            vehicle.m_bodyMin = whole.min;
            vehicle.m_bodyMax = whole.max;
            vehicle.m_steeringWheel = barsPivot;
            vehicle.m_steeringAxis = Vector3.up;
            vehicle.m_steeringRim = barsBounds.extents.x;
            vehicle.m_steeringTurn = HandlebarTurn;
            vehicle.m_grips = grips;
            vehicle.m_leanPivot = lean;
            vehicle.m_leanMax = LeanMax;
            vehicle.m_singleTrack = true;
            vehicle.m_driveText = "$ydd_ride_bike";
            vehicle.m_mass = Mass;
            vehicle.m_hornPitch = HornPitch;
            vehicle.m_travel = Travel;
            vehicle.m_damping = Damping;
            vehicle.m_springRise = SpringRise;
            vehicle.m_feelRadius = FeelRadius;
            vehicle.m_bike = true;
            vehicle.m_wheelie = true;
            vehicle.m_wheelieMax = WheelieMax;
            if (!AddModelLights(root, vehicle, "bike_front_light", "bike_rear_light"))
            {
                vehicle.m_headLights = vehicle.m_tailLights = new Light[0];
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] " + PrefabName + " has no bike_front_light and bike_rear_light with an \"enabled\" child: no lights.");
            }

            // What solid parts are left (the seat) go on the vehicle layer, so its own suspension never stands on them
            foreach (Collider part in bike.GetComponentsInChildren<Collider>(true))
            {
                if (!part.isTrigger && part.gameObject.layer == 0)
                {
                    part.gameObject.layer = layer;
                }
            }

            AddSeat(seatObject, vehicle, FlintstoneCar.DriverSeat);
            return true;
        }
    }
}
