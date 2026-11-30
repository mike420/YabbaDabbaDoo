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
    /// Turns the bundle's mm_flintstone_airship (a static piece: ZNetView, Piece, WearNTear, a Chair seat, two ladders, a chest, mesh
    /// colliders) into a flying vehicle (see FlintstoneAirship) and puts it in the hammer menu, at the cost and station its settings give.
    /// </summary>
    internal static class AirshipPrefab
    {
        internal const string PrefabName = "mm_flintstone_airship";
        private const float Wall = 0.2f;   // metres thick: the hull's sides, as colliders
        private const float DefaultDraft = 0.3f;   // metres of the hull under the water afloat, if the model has no FloatCollider to say

        internal static void Register()
        {
            GameObject source = YabbaDabbaDooMod.ydd.LoadAsset<GameObject>(PrefabName);
            if (source == null)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] " + PrefabName + " is not in the asset bundle: no airship.");
                return;
            }
            if (PieceManager.Instance.GetPiece(PrefabName) != null)
            {
                return;   // (already added)
            }

            // (cloned by hand, as the car is: the bundle's model has the same name)
            GameObject airship = AssetManager.Instance.ClonePrefab(source, PrefabName, Holder());
            if (airship == null || !Prepare(airship))
            {
                return;
            }

            CustomPiece piece = new CustomPiece(airship, fixReference: false, new PieceConfig
            {
                Name = "$piece_mm_flintstone_airship",
                Description = "$piece_mm_flintstone_airship_desc",
                PieceTable = "_HammerPieceTable",
                CraftingStation = StationName(MainConfig.Airship.Station.Value),
                Requirements = MainConfig.ParseCost(MainConfig.Airship.Cost.Value, MainConfig.Airship.DefaultCost)
            });

            PieceAssets.Init();
            UseGameWaterMask(airship);
            Piece placed = airship.GetComponent<Piece>();
            if (placed != null && buildWood != null)
            {
                placed.m_placeEffect = buildWood;
            }
            WearNTear wear = airship.GetComponent<WearNTear>();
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
            Container chest = airship.GetComponentInChildren<Container>(true);
            if (chest != null)
            {
                chest.m_openEffects = chestOpen;
                chest.m_closeEffects = chestClose;
            }
            PieceManager.Instance.AddPiece(piece);
        }

        /// <summary>
        /// The model's watermask (what keeps the sea out of the hull, afloat) given the game's own water-mask material, from one of its
        /// ships: the bundle's has a plain one, which would show as a grey sheet across the deck. If no ship has one, it is hidden.
        /// </summary>
        private static void UseGameWaterMask(GameObject airship)
        {
            Renderer[] masks = airship.GetComponentsInChildren<Renderer>(true).Where(r => r.name.IndexOf("watermask", System.StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            if (masks.Length == 0)
            {
                return;
            }
            Material material = null;
            foreach (string ship in new[] { "Karve", "VikingShip", "Raft" })
            {
                GameObject prefab = PrefabManager.Instance.GetPrefab(ship);
                // (its mask: by the shader it uses, or failing that by its name)
                Renderer[] parts = prefab != null ? prefab.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                Renderer mask = parts.FirstOrDefault(r => r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name.IndexOf("WaterMask", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    ?? parts.FirstOrDefault(r => r.name.IndexOf("watermask", System.StringComparison.OrdinalIgnoreCase) >= 0);
                if (mask != null && mask.sharedMaterial != null)
                {
                    material = mask.sharedMaterial;
                    break;
                }
            }
            foreach (Renderer mask in masks)
            {
                if (material != null)
                {
                    mask.sharedMaterial = material;
                }
                else
                {
                    mask.enabled = false;
                }
            }
            if (material == null)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] No ship's water mask found for the airship: its watermask is hidden (the sea may show inside the hull).");
            }
        }

        /// <summary>
        /// The propeller (a part named propeller, if the model has one) put under a pivot of its own at its origin (the model's hub),
        /// turned so the pivot's forward is the axis it spins about: the blades' thinnest way. (Not the middle of the blades' bounds:
        /// with an odd number of blades that is off the hub, and it would swing round in a circle.) Null if there is none.
        /// </summary>
        private static Transform MakePropellerSpin(Transform root)
        {
            Transform propeller = Part(root, "propeller");
            if (propeller == null || propeller.GetComponent<MeshFilter>()?.sharedMesh == null)
            {
                return null;
            }
            Bounds blades = LocalBounds(root, propeller);
            Vector3 size = blades.size;
            Vector3 axis = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
            Transform spin = new GameObject("propeller_spin").transform;
            spin.SetParent(propeller.parent, false);
            spin.SetPositionAndRotation(propeller.position, root.rotation * Quaternion.LookRotation(axis, axis == Vector3.up ? Vector3.forward : Vector3.up));
            propeller.SetParent(spin, true);
            return spin;
        }

        private static bool Prepare(GameObject airship)
        {
            Transform root = airship.transform;
            Transform hullPart = Part(root, "airship_hull");
            Transform balloonPart = Part(root, "airship_leather");
            // The pilot's seat is the captain's (SitPoint_Captain); any others stay the game's own chairs, for passengers
            Chair[] chairs = airship.GetComponentsInChildren<Chair>(true);
            Chair chair = chairs.FirstOrDefault(c => c.name.IndexOf("Captain", System.StringComparison.OrdinalIgnoreCase) >= 0) ?? chairs.FirstOrDefault();
            if (hullPart == null || chair == null)
            {
                Jotunn.Logger.LogError("[YabbaDabbaDoo] " + PrefabName + " needs an airship_hull and a seat (a SitPoint_Captain with a Chair).");
                return false;
            }
            Bounds hull = LocalBounds(root, hullPart);

            // A moving Rigidbody can't use concave mesh colliders: the model's go (and the chest's), and it gets simple ones of its own
            foreach (MeshCollider mc in airship.GetComponentsInChildren<MeshCollider>(true))
            {
                Object.DestroyImmediate(mc);
            }
            Transform colliders = root.Find("colliders");
            if (colliders != null)
            {
                Object.DestroyImmediate(colliders.gameObject);
            }

            int layer = LayerMask.NameToLayer("vehicle");
            if (layer < 0)
            {
                layer = LayerMask.NameToLayer("piece");
            }

            // The hull: a floor to stand on and four low walls round it (the ends a little in, where the hull narrows)
            float wallHeight = hull.size.y;
            float wallY = hull.min.y + wallHeight * 0.5f;
            AddBox(root, "deck", new Vector3(hull.center.x, hull.min.y, hull.center.z), new Vector3(hull.size.x - Wall, 0.2f, hull.size.z - Wall), layer);
            AddBox(root, "side_left", new Vector3(hull.min.x + Wall * 0.5f, wallY, hull.center.z), new Vector3(Wall, wallHeight, hull.size.z * 0.85f), layer);
            AddBox(root, "side_right", new Vector3(hull.max.x - Wall * 0.5f, wallY, hull.center.z), new Vector3(Wall, wallHeight, hull.size.z * 0.85f), layer);
            AddBox(root, "end_back", new Vector3(hull.center.x, wallY, hull.min.z + Wall), new Vector3(hull.size.x * 0.6f, wallHeight, Wall), layer);
            AddBox(root, "end_front", new Vector3(hull.center.x, wallY, hull.max.z - Wall), new Vector3(hull.size.x * 0.6f, wallHeight, Wall), layer);

            // The balloon: its own shape, made convex (it is round already)
            Mesh balloonMesh = balloonPart != null ? balloonPart.GetComponent<MeshFilter>()?.sharedMesh : null;
            if (balloonMesh != null)
            {
                GameObject balloon = new GameObject("balloon_collider") { layer = layer };
                balloon.transform.SetParent(balloonPart, false);
                MeshCollider mc = balloon.AddComponent<MeshCollider>();
                mc.sharedMesh = balloonMesh;
                mc.convex = true;
            }

            // The chest: a box on the Container's own object (on a moving body the game only finds what you aim at if the collider itself
            // is on the Hoverable), saving into the airship through its root override
            Container container = airship.GetComponentInChildren<Container>(true);
            if (container != null)
            {
                Renderer[] parts = container.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.name != "ship_chest_lid_open")
                    .Select(f => f.GetComponent<Renderer>()).Where(r => r != null).ToArray();
                if (parts.Length > 0 && container.GetComponent<Collider>() == null)
                {
                    Bounds chestBounds = LocalBounds(root, parts[0].transform);
                    foreach (Renderer r in parts.Skip(1))
                    {
                        chestBounds.Encapsulate(LocalBounds(root, r.transform));
                    }
                    Transform holder = container.transform;
                    holder.gameObject.layer = layer;
                    BoxCollider box = holder.gameObject.AddComponent<BoxCollider>();
                    box.center = holder.InverseTransformPoint(root.TransformPoint(chestBounds.center));
                    Vector3 size = holder.InverseTransformVector(root.TransformVector(chestBounds.size));
                    box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                }
                if (container.m_rootObjectOverride == null)
                {
                    container.m_rootObjectOverride = airship.GetComponent<ZNetView>();
                }
            }

            // The ladders: something to aim at, on each ladder's own object (no collider in the bundle), that nobody bumps into
            int nonSolid = LayerMask.NameToLayer("piece_nonsolid");
            foreach (Ladder ladder in airship.GetComponentsInChildren<Ladder>(true))
            {
                Mesh mesh = ladder.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh != null && ladder.GetComponent<Collider>() == null)
                {
                    if (nonSolid >= 0)
                    {
                        ladder.gameObject.layer = nonSolid;
                    }
                    BoxCollider box = ladder.gameObject.AddComponent<BoxCollider>();
                    box.center = mesh.bounds.center;
                    box.size = mesh.bounds.size;
                }
                // The game measures how near you are from the ladder's own position, which the model puts at the hull's middle (the
                // ladder itself is out at the side): its reach is made long enough to count from the ladder, wherever that is
                if (mesh != null)
                {
                    float offset = Vector3.Distance(ladder.transform.position, ladder.transform.TransformPoint(mesh.bounds.center));
                    ladder.m_useDistance = Mathf.Max(ladder.m_useDistance, offset + 2.5f);
                }
            }

            // The pilot's seat: the airship's own, in place of the Chair
            Transform attach = chair.m_attachPoint != null ? chair.m_attachPoint : chair.transform;
            Vector3 detach = chair.m_detachOffset;
            GameObject seatObject = chair.gameObject;
            Object.DestroyImmediate(chair);
            foreach (Chair passenger in chairs.Where(c => c != chair))
            {
                passenger.m_inShip = true;   // (sat on something that moves: the player rides it, as on a ship)
            }

            Rigidbody body = airship.AddComponent<Rigidbody>();
            body.mass = FlintstoneAirship.Mass;
            body.useGravity = true;
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            ZSyncTransform sync = airship.AddComponent<ZSyncTransform>();
            sync.m_syncPosition = true;
            sync.m_syncRotation = true;
            sync.m_syncBodyVelocity = true;

            WearNTear wear = airship.GetComponent<WearNTear>();
            if (wear != null)
            {
                wear.m_supports = false;        // nothing can be built resting on it
                wear.m_staticPosition = false;  // it moves
                wear.m_noSupportWear = false;   // (back to front: false turns the wear off; see the car)
                wear.m_noRoofWear = false;
            }
            Piece piece = airship.GetComponent<Piece>();
            if (piece != null)
            {
                piece.m_canBeRemoved = true;
                piece.m_waterPiece = false;
            }

            FlintstoneAirship vehicle = airship.AddComponent<FlintstoneAirship>();
            vehicle.m_seat = attach;
            vehicle.m_detachOffset = detach;
            vehicle.m_hullMin = hull.min;
            vehicle.m_hullMax = hull.max;
            vehicle.m_propeller = MakePropellerSpin(root);

            // Its waterline, afloat: the middle of the FloatCollider (as on the game's ships), or a little up the hull if it has none. The
            // box is only a measure: a trigger, as on the ships (solid, and wider than the hull, it would push people off the deck)
            vehicle.m_waterline = hull.min.y + DefaultDraft;
            Transform floatPart = Part(root, "FloatCollider");
            BoxCollider floatBox = floatPart != null ? floatPart.GetComponent<BoxCollider>() : null;
            if (floatBox != null)
            {
                floatBox.isTrigger = true;
                vehicle.m_waterline = root.InverseTransformPoint(floatBox.transform.TransformPoint(floatBox.center)).y;
            }

            // What solid parts are left on the default layer go on the vehicle layer, like the boxes
            foreach (Collider part in airship.GetComponentsInChildren<Collider>(true))
            {
                if (!part.isTrigger && part.gameObject.layer == 0)
                {
                    part.gameObject.layer = layer;
                }
            }

            AirshipSeat seat = seatObject.AddComponent<AirshipSeat>();
            seat.m_airship = vehicle;
            return true;
        }
    }
}
