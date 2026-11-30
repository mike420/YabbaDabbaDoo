using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using static YabbaDabbaDoo.PieceAssets;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// Turns the bundle's mm_flintstone_car (a static piece: ZNetView, Piece, WearNTear, two Chair seats, mesh colliders) into a vehicle
    /// and puts it in the hammer menu; mm_flintstone_car_single the same way, with one seat in the middle, and mm_flintstone_4x4 (two seats, settings of its own). Done on a
    /// clone at load time, so the bundle stays a plain model you can keep editing in Unity.
    /// </summary>
    internal static class CarPrefab
    {
        internal const string PrefabName = "mm_flintstone_car";
        internal const string SinglePrefabName = "mm_flintstone_car_single";
        internal const string FourByFourPrefabName = "mm_flintstone_4x4";
        private static Transform s_holder;

        /// <summary>What tells one car model from the other: the names of its parts, how many seats it has, and its settings.</summary>
        private sealed class Model
        {
            internal string PrefabName, Frame, WheelFront, WheelBack, Steering, FrontLights, RearLights;
            internal int Seats;
            internal bool Single, FourByFour;
            internal VehicleSettings Settings;
        }

        private static Model TwoSeater => new Model
        {
            PrefabName = PrefabName, Frame = "car_frame", WheelFront = "wheel_front", WheelBack = "wheel_back", Steering = "steering_wheel",
            FrontLights = "front_lights", RearLights = "rear_lights", Seats = 2, Settings = MainConfig.Car,
        };

        private static Model OneSeater => new Model
        {
            PrefabName = SinglePrefabName, Frame = "car_body", WheelFront = "car_wheel_front", WheelBack = "car_wheel_back", Steering = "car_steering_wheel",
            FrontLights = "car_front_lights", RearLights = "car_rear_lights", Seats = 1, Single = true, Settings = MainConfig.Single,
        };

        private static Model FourByFour => new Model
        {
            PrefabName = FourByFourPrefabName, Frame = "car_frame_4x4", WheelFront = "car_wheel_front_4x4", WheelBack = "car_wheel_back_4x4", Steering = "car_steering_wheel_4x4",
            FrontLights = "front_lights", RearLights = "rear_lights", Seats = 2, FourByFour = true, Settings = MainConfig.FourByFour,
        };

        internal static void Register() => Register(TwoSeater, required: true);

        /// <summary>The 4x4 (left out, with a warning, if the bundle has no such model).</summary>
        internal static void RegisterFourByFour() => Register(FourByFour, required: false);

        /// <summary>The one-seat car (left out, with a warning, if the bundle has no such model).</summary>
        internal static void RegisterSingle() => Register(OneSeater, required: false);

        private static void Register(Model model, bool required)
        {
            string prefabName = model.PrefabName;
            GameObject source = YabbaDabbaDooMod.ydd.LoadAsset<GameObject>(prefabName);
            if (source == null)
            {
                if (required)
                {
                    Jotunn.Logger.LogError("[YabbaDabbaDoo] " + prefabName + " is not in the asset bundle.");
                }
                else
                {
                    Jotunn.Logger.LogWarning("[YabbaDabbaDoo] " + prefabName + " is not in the asset bundle: no " + model.Settings.What + ".");
                }
                return;
            }

            if (PieceManager.Instance.GetPiece(prefabName) != null)
            {
                return;   // (already added)
            }

            // Cloned here rather than with PrefabManager.CreateClonedPrefab: that refuses a name it finds anywhere in memory, and the
            // bundle's own model (just loaded, same name) can be found there, depending on what other mods asked of Jotunn before. The
            // clone has to keep the name: cars already built are saved under it. (AddPiece moves it into Jotunn's own holder.)
            GameObject car = AssetManager.Instance.ClonePrefab(source, prefabName, Holder());
            if (car == null || !Prepare(car, model))
            {
                return;
            }

            CustomPiece piece = new CustomPiece(car, fixReference: false, new PieceConfig
            {
                Name = "$piece_" + prefabName,
                Description = "$piece_" + prefabName + "_desc",
                PieceTable = "_HammerPieceTable",
                CraftingStation = StationName(model.Settings.Station.Value),
                Requirements = MainConfig.ParseCost(model.Settings.Cost.Value, model.Settings.DefaultCost)
            });

            PieceAssets.Init();
            Container container = car.GetComponentInChildren<Container>(true);
            if (container != null)
            {
                container.m_openEffects = chestOpen;
                container.m_closeEffects = chestClose;
            }
            PieceManager.Instance.AddPiece(piece);
        }

        /// <summary>
        /// The costs and the crafting stations from the settings, put on the hammer's pieces again (the config file was edited, the settings
        /// window closed, or the server's settings came in). Cars and bikes already built keep what they cost when they were built.
        /// </summary>
        internal static void ApplyCost()
        {
            ApplyCost(PrefabName, MainConfig.Car);
            ApplyCost(SinglePrefabName, MainConfig.Single);
            ApplyCost(FourByFourPrefabName, MainConfig.FourByFour);
            ApplyCost(BikePrefab.PrefabName, MainConfig.Bike);
            ApplyCost(AirshipPrefab.PrefabName, MainConfig.Airship);
        }

        private static void ApplyCost(string prefabName, VehicleSettings settings)
        {
            string what = settings.What, stationSetting = settings.Station.Value;
            Piece piece = PieceManager.Instance.GetPiece(prefabName)?.Piece;
            if (piece == null || ObjectDB.instance == null)
            {
                return;   // (not registered yet: it takes the cost from the settings when it is)
            }
            List<Piece.Requirement> requirements = new List<Piece.Requirement>();
            foreach (RequirementConfig cost in MainConfig.ParseCost(settings.Cost.Value, settings.DefaultCost))
            {
                GameObject item = ObjectDB.instance.GetItemPrefab(cost.Item);
                ItemDrop drop = item != null ? item.GetComponent<ItemDrop>() : null;
                if (drop == null)
                {
                    Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Unknown item in the " + what + "'s cost: " + cost.Item);
                    continue;
                }
                requirements.Add(new Piece.Requirement { m_resItem = drop, m_amount = cost.Amount, m_amountPerLevel = cost.AmountPerLevel, m_recover = cost.Recover });
            }
            if (requirements.Count > 0)
            {
                piece.m_resources = requirements.ToArray();
            }

            string station = StationName(stationSetting);
            if (station.Length == 0)
            {
                piece.m_craftingStation = null;   // built anywhere
                return;
            }
            CraftingStation found = PrefabManager.Instance.GetPrefab(station)?.GetComponent<CraftingStation>();
            if (found == null)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Unknown crafting station for the " + what + ": " + stationSetting + " (it keeps " + (piece.m_craftingStation != null ? piece.m_craftingStation.name : "none") + ").");
                return;
            }
            piece.m_craftingStation = found;
        }

        /// <summary>
        /// The prefab name of the crafting station in the settings (empty: none): the game's own stations by name, any case (Workbench,
        /// Forge...), anything else taken as a prefab name as it is (a modded station).
        /// </summary>
        internal static string StationName(string setting)
        {
            string wanted = (setting ?? "").Trim();
            foreach (KeyValuePair<string, string> known in CraftingStations.GetNames())
            {
                if (known.Key.Equals(wanted, System.StringComparison.OrdinalIgnoreCase) || known.Value.Length > 0 && known.Value.Equals(wanted, System.StringComparison.OrdinalIgnoreCase))
                {
                    return known.Value;
                }
            }
            return wanted;
        }

        /// <summary>An inactive object kept across scenes, for the clone to sit under until Jotunn takes it (so it never wakes up in the world).</summary>
        internal static Transform Holder()
        {
            if (s_holder == null)
            {
                GameObject holder = new GameObject("YabbaDabbaDoo_Prefabs");
                holder.SetActive(false);
                Object.DontDestroyOnLoad(holder);
                s_holder = holder.transform;
            }
            return s_holder;
        }

        private static bool Prepare(GameObject car, Model model)
        {
            Transform root = car.transform;
            Transform frame = Part(root, model.Frame);
            Transform wheelFront = Part(root, model.WheelFront);
            Transform wheelBack = Part(root, model.WheelBack);
            if (frame == null || wheelFront == null || wheelBack == null)
            {
                Jotunn.Logger.LogError("[YabbaDabbaDoo] " + model.PrefabName + " needs children named " + model.Frame + ", " + model.WheelFront + " and " + model.WheelBack + ".");
                return false;
            }

            // Sizes come from the meshes, so a reworked model in the bundle still fits
            Bounds frameBounds = LocalBounds(root, frame);
            Bounds frontBounds = LocalBounds(root, wheelFront);
            Bounds backBounds = LocalBounds(root, wheelBack);

            // A moving Rigidbody can't use concave mesh colliders, so the model's are swapped for boxes on the raft's "vehicle" layer
            foreach (MeshCollider mc in car.GetComponentsInChildren<MeshCollider>(true))
            {
                Object.DestroyImmediate(mc);
            }
            foreach (Transform empty in root.Cast<Transform>().Where(t => t.name.StartsWith("meshcollider")).ToList())
            {
                Object.DestroyImmediate(empty.gameObject);
            }

            int layer = LayerMask.NameToLayer("vehicle");
            if (layer < 0)
            {
                layer = LayerMask.NameToLayer("piece");
            }

            // The hull: the floor of the car, under the seats
            AddBox(root, "hull", new Vector3(frameBounds.center.x, frameBounds.min.y + 0.25f, frameBounds.center.z), new Vector3(frameBounds.size.x, 0.5f, frameBounds.size.z), layer);
            // The rollers, kept clear of the ground: the suspension rays carry the car, not these
            AddRoller(root, "roller_front", frontBounds, layer);
            AddRoller(root, "roller_back", backBounds, layer);

            // The chest: a box of its own to aim at (its mesh collider went with the others), on the Container's own object (the bundle's
            // Chest, saving into the car through its root override). It must be that very object: on a moving body the game only picks
            // out the part you aim at if the collider itself is Hoverable, otherwise it takes the whole car (which opens nothing).
            Transform chest = Part(root, "car_chest");
            Bounds chestBounds = chest != null ? LocalBounds(root, chest) : default;
            if (chest != null)
            {
                foreach (string lid in new[] { "car_chest_lid_closed", "car_chest_lockhinge" })
                {
                    Transform extra = Part(root, lid);
                    if (extra != null)
                    {
                        chestBounds.Encapsulate(LocalBounds(root, extra));
                    }
                }
                Container chestContainer = car.GetComponentInChildren<Container>(true);
                if (chestContainer != null && chestContainer.GetComponent<Collider>() == null)
                {
                    Transform holder = chestContainer.transform;
                    holder.gameObject.layer = layer;
                    BoxCollider box = holder.gameObject.AddComponent<BoxCollider>();
                    box.center = holder.InverseTransformPoint(root.TransformPoint(chestBounds.center));
                    box.size = holder.InverseTransformVector(root.TransformVector(chestBounds.size));
                    box.size = new Vector3(Mathf.Abs(box.size.x), Mathf.Abs(box.size.y), Mathf.Abs(box.size.z));
                }
                else if (chestContainer == null)
                {
                    AddBox(root, "chest_box", chestBounds.center, chestBounds.size, layer);
                }
            }

            // Each roller turns about its own axle, so it gets a pivot at its centre
            Transform frontAxle = MakeAxle(root, root, "axle_front", wheelFront, frontBounds.center);
            Transform backAxle = MakeAxle(root, root, "axle_back", wheelBack, backBounds.center);

            // The driver sits by the steering wheel; the other seat (if it has two) is the passenger's
            Chair[] chairs = car.GetComponentsInChildren<Chair>(true);
            if (chairs.Length < model.Seats)
            {
                Jotunn.Logger.LogError("[YabbaDabbaDoo] " + model.PrefabName + " needs " + (model.Seats > 1 ? model.Seats + " seats" : "a seat") + " (SitPoints with a Chair).");
                return false;
            }
            Transform steering = Part(root, model.Steering);
            float steeringX = steering != null ? LocalBounds(root, steering).center.x : 0f;
            Vector3 steeringAxis = Vector3.up;
            float steeringRim = 0.25f;
            Transform steeringPivot = steering != null ? MakeSteeringPivot(root, steering, out steeringAxis, out steeringRim) : null;
            Chair driverChair = chairs.OrderBy(c => Mathf.Abs(root.InverseTransformPoint(c.transform.position).x - steeringX)).First();
            Chair passengerChair = model.Seats > 1 ? chairs.First(c => c != driverChair) : null;
            Transform driverAttach = driverChair.m_attachPoint != null ? driverChair.m_attachPoint : driverChair.transform;
            Transform passengerAttach = passengerChair == null ? null : passengerChair.m_attachPoint != null ? passengerChair.m_attachPoint : passengerChair.transform;
            GameObject driverObject = driverChair.gameObject;
            GameObject passengerObject = passengerChair != null ? passengerChair.gameObject : null;
            foreach (Chair chair in chairs)
            {
                Object.DestroyImmediate(chair);
            }

            Rigidbody body = car.AddComponent<Rigidbody>();
            body.mass = FlintstoneCar.Mass;
            body.useGravity = true;
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.interpolation = RigidbodyInterpolation.Interpolate;   // drawn smoothly between the physics steps, not in jumps

            ZSyncTransform sync = car.AddComponent<ZSyncTransform>();
            sync.m_syncPosition = true;
            sync.m_syncRotation = true;
            sync.m_syncBodyVelocity = true;

            WearNTear wear = car.GetComponent<WearNTear>();
            if (wear != null)
            {
                wear.m_supports = false;        // nothing can be built resting on it
                wear.m_staticPosition = false;  // it moves
                // (the game's names are back to front: true turns the wear ON.) A moving body never counts as supported, so with
                // support wear on it took full damage and broke as soon as it was built; rain wear would wear it down in the open.
                wear.m_noSupportWear = false;
                wear.m_noRoofWear = false;
            }

            Piece piece = car.GetComponent<Piece>();
            if (piece != null)
            {
                piece.m_canBeRemoved = true;
                piece.m_noInWater = true;
                piece.m_waterPiece = false;
            }

            FlintstoneCar vehicle = car.AddComponent<FlintstoneCar>();
            vehicle.m_seats = passengerAttach != null ? new[] { driverAttach, passengerAttach } : new[] { driverAttach };
            vehicle.m_single = model.Single;
            vehicle.m_fourByFour = model.FourByFour;
            vehicle.m_frontAxle = frontAxle;
            vehicle.m_backAxle = backAxle;
            vehicle.m_wheelRadius = (frontBounds.extents.y + frontBounds.extents.z + backBounds.extents.y + backBounds.extents.z) * 0.25f;
            vehicle.m_halfTrack = Mathf.Min(frontBounds.extents.x, backBounds.extents.x) * 0.8f;
            Bounds whole = frameBounds;
            whole.Encapsulate(frontBounds);
            whole.Encapsulate(backBounds);
            if (chest != null)
            {
                whole.Encapsulate(chestBounds);   // (it sticks out at the back)
            }
            vehicle.m_bodyMin = whole.min;
            vehicle.m_bodyMax = whole.max;
            if (steeringPivot != null)
            {
                vehicle.m_steeringWheel = steeringPivot;
                vehicle.m_steeringAxis = steeringAxis;
                vehicle.m_steeringRim = steeringRim;
            }
            AddLights(root, vehicle, frameBounds, model);

            // The model's own solid parts that are left (the light holders...) go on the vehicle layer like the boxes: on the default
            // layer the car's own suspension would find them and stand on them. The seats keep theirs (nothing bumps into those).
            foreach (Collider part in car.GetComponentsInChildren<Collider>(true))
            {
                if (!part.isTrigger && part.gameObject.layer == 0)
                {
                    part.gameObject.layer = layer;
                }
            }

            AddSeat(driverObject, vehicle, FlintstoneCar.DriverSeat);
            if (passengerObject != null)
            {
                AddSeat(passengerObject, vehicle, FlintstoneCar.PassengerSeat);
            }
            return true;
        }

        internal static void AddSeat(GameObject go, FlintstoneCar car, int seat)
        {
            CarSeat carSeat = go.AddComponent<CarSeat>();
            carSeat.m_car = car;
            carSeat.m_seat = seat;
        }

        /// <summary>
        /// The model's own lights: front_lights and rear_lights (or the names given), each with an "enabled" object holding its lamps and
        /// glow (the car switches those on and off), and the lanterns themselves glowing while they are on.
        /// </summary>
        internal static bool AddModelLights(Transform root, FlintstoneCar car, string frontName = "front_lights", string rearName = "rear_lights")
        {
            Transform front = Part(root, frontName);
            Transform rear = Part(root, rearName);
            Transform frontOn = front != null ? front.Find("enabled") : null;
            Transform rearOn = rear != null ? rear.Find("enabled") : null;
            if (frontOn == null || rearOn == null)
            {
                return false;
            }
            frontOn.gameObject.SetActive(false);
            rearOn.gameObject.SetActive(false);
            car.m_headSwitch = frontOn.gameObject;
            car.m_tailSwitch = rearOn.gameObject;
            car.m_headLights = new Light[0];
            car.m_headSpots = frontOn.GetComponentsInChildren<Light>(true).Where(light => light.type == LightType.Spot).ToArray();   // (the beams; the glow beside them stays)
            car.m_tailLights = rearOn.GetComponentsInChildren<Light>(true);   // (brighter while it brakes)
            car.m_headLenses = front.GetComponents<Renderer>();
            car.m_tailLenses = rear.GetComponents<Renderer>();
            car.m_headGlow = Emission(car.m_headLenses, new Color(2f, 1.76f, 1.41f));
            car.m_tailGlow = Emission(car.m_tailLenses, new Color(1.96f, 0.6f, 0.66f));
            return true;
        }

        /// <summary>The glow a lantern's material gives (what it shows while on), or the one given if it has none.</summary>
        private static Color Emission(Renderer[] lanterns, Color otherwise)
        {
            foreach (Renderer lantern in lanterns)
            {
                Material material = lantern.sharedMaterial;
                if (material != null && material.HasProperty("_EmissionColor") && material.IsKeywordEnabled("_EMISSION"))
                {
                    return material.GetColor("_EmissionColor");
                }
            }
            return otherwise;
        }

        /// <summary>
        /// Without the model's own lights (an older model): headlights at each end of the model's front_light_holder and tail lights at each end of its rear_light_holder: a glass lens each
        /// (it glows) and the light itself (FlintstoneCar switches them on at night while the car is driven), as Quad's Four Wheelers does.
        /// A model without the holders gets them on the front of the dashboard and low on the back of the frame.
        /// </summary>
        private static void AddLights(Transform root, FlintstoneCar car, Bounds frame, Model model)
        {
            if (AddModelLights(root, car, model.FrontLights, model.RearLights))
            {
                return;
            }
            Transform frontHolder = Part(root, "front_light_holder");
            Transform rearHolder = Part(root, "rear_light_holder");
            Transform dashboard = Part(root, "dashboard");
            Bounds dash = dashboard != null ? LocalBounds(root, dashboard) : frame;

            Material headGlass = LensMaterial(new Color(0.95f, 0.92f, 0.8f));
            Material tailGlass = LensMaterial(new Color(0.6f, 0.05f, 0.04f));
            Color beam = new Color(1f, 0.95f, 0.8f);
            Color red = new Color(1f, 0.1f, 0.05f);

            car.m_headLenses = new Renderer[2];
            car.m_tailLenses = new Renderer[2];
            car.m_headLights = new Light[2];
            car.m_tailLights = new Light[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                string suffix = i == 0 ? "_L" : "_R";

                Vector3 head;
                if (frontHolder != null)
                {
                    Bounds holder = LocalBounds(root, frontHolder);
                    head = new Vector3(holder.center.x + side * holder.extents.x * 0.8f, holder.center.y, holder.max.z + 0.02f);
                }
                else
                {
                    head = new Vector3(dash.center.x + side * dash.extents.x * 0.75f, dash.max.y - 0.25f, dash.max.z + 0.03f);
                }
                car.m_headLenses[i] = Lens(root, PrimitiveType.Sphere, "lens_head" + suffix, head, new Vector3(0.2f, 0.15f, 0.07f), headGlass);
                car.m_headLights[i] = Lamp(root, "headlight" + suffix, head + Vector3.forward * 0.06f, new Vector3(side * 0.04f, -0.12f, 1f), LightType.Spot, 34f, 62f, 2.3f, beam);

                Vector3 tail;
                if (rearHolder != null)
                {
                    Bounds holder = LocalBounds(root, rearHolder);
                    tail = new Vector3(holder.center.x + side * holder.extents.x * 0.8f, holder.center.y, holder.min.z - 0.02f);
                }
                else
                {
                    tail = new Vector3(frame.center.x + side * frame.extents.x * 0.8f, frame.min.y + 0.15f, frame.min.z - 0.01f);
                }
                car.m_tailLenses[i] = Lens(root, PrimitiveType.Cube, "lens_tail" + suffix, tail, new Vector3(0.14f, 0.06f, 0.035f), tailGlass);
                car.m_tailLights[i] = Lamp(root, "taillight" + suffix, tail - Vector3.forward * 0.06f, Vector3.back, LightType.Point, 3.5f, 0f, 0.5f, red);
            }
            car.m_headSpots = car.m_headLights;   // (their range and beam from the settings too)
        }

        private static Renderer Lens(Transform root, PrimitiveType shape, string name, Vector3 at, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(shape);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            Renderer renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        private static Light Lamp(Transform root, string name, Vector3 at, Vector3 aim, LightType type, float range, float angle, float intensity, Color colour)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.LookRotation(aim);
            Light light = go.AddComponent<Light>();
            light.type = type;
            light.range = range;
            light.spotAngle = angle;
            light.intensity = intensity;
            light.color = colour;
            light.shadows = LightShadows.None;
            light.enabled = false;   // the car switches them on
            return light;
        }

        /// <summary>
        /// A plain glass colour that can glow. Made from a material the game already has (the matte metal of the cauldron's chain, as Quad's
        /// Four Wheelers does), since the game strips shaders it doesn't use; the car's own material if that isn't found.
        /// </summary>
        private static Material LensMaterial(Color colour)
        {
            Material basis = null;
            GameObject cauldron = PrefabManager.Cache.GetPrefab<GameObject>("piece_cauldron");
            if (cauldron != null)
            {
                foreach (Renderer r in cauldron.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (basis == null && m != null && m.name == "cauldron_chain")
                        {
                            basis = m;
                        }
                    }
                }
            }
            if (basis == null)
            {
                basis = YabbaDabbaDooMod.ydd.LoadAsset<Material>("flintstone_car");
            }
            Material lens = basis != null ? new Material(basis) : new Material(Shader.Find("Standard"));
            lens.name = "ydd_lens";
            lens.color = colour;
            if (lens.HasProperty("_MainTex"))
            {
                lens.mainTexture = null;
            }
            foreach (string texture in new[] { "_BumpMap", "_MetallicGlossMap", "_EmissionMap", "_DetailAlbedoMap", "_DetailNormalMap", "_OcclusionMap" })
            {
                if (lens.HasProperty(texture))
                {
                    lens.SetTexture(texture, null);
                }
            }
            if (lens.HasProperty("_Glossiness"))
            {
                lens.SetFloat("_Glossiness", 0.7f);
            }
            if (lens.HasProperty("_ValueNoise"))
            {
                lens.SetFloat("_ValueNoise", 0f);
            }
            lens.EnableKeyword("_EMISSION");   // lit by a property block when the lights are on
            return lens;
        }

        /// <summary>A pivot for a wheel at its centre (in the root's space, lined up with the root), under <paramref name="parent"/>.</summary>
        internal static Transform MakeAxle(Transform root, Transform parent, string name, Transform wheel, Vector3 centre)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.SetPositionAndRotation(root.TransformPoint(centre), root.rotation);
            wheel.SetParent(pivot, true);
            return pivot;
        }

        /// <summary>
        /// A pivot for the steering wheel on its column. The column is the direction the wheel's vertices spread least along (the wheel is
        /// a flat ring), worked out from the mesh so a reworked model still turns true; pointed up, toward the driver.
        /// </summary>
        private static Transform MakeSteeringPivot(Transform root, Transform steering, out Vector3 axis, out float rim)
        {
            axis = new Vector3(0f, 0.52f, -0.85f).normalized;   // the bundle's wheel, if the mesh can't be read
            Bounds bounds = LocalBounds(root, steering);
            Vector3 centre = bounds.center;
            rim = Mathf.Max(0.1f, Mathf.Min(bounds.extents.x, Mathf.Max(bounds.extents.y, bounds.extents.z)) * 0.9f);
            Mesh mesh = steering.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh != null && mesh.isReadable && mesh.vertexCount > 3)
            {
                Vector3[] points = mesh.vertices;
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = root.InverseTransformPoint(steering.TransformPoint(points[i]));
                }
                centre = Vector3.zero;
                foreach (Vector3 p in points)
                {
                    centre += p;
                }
                centre /= points.Length;
                axis = LeastSpreadDirection(points, centre, axis);
                float far = 0f;
                foreach (Vector3 p in points)
                {
                    far = Mathf.Max(far, Vector3.ProjectOnPlane(p - centre, axis).magnitude);
                }
                if (far > 0.05f)
                {
                    rim = far * 0.92f;   // (the hands go round the rim, a little in from its very outside)
                }
            }
            if (axis.y < 0f)
            {
                axis = -axis;
            }

            Transform pivot = new GameObject("steering_pivot").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = centre;
            steering.SetParent(pivot, true);
            return pivot;
        }

        // The smallest eigenvector of the points' covariance, by power iteration on (trace - covariance)
        private static Vector3 LeastSpreadDirection(Vector3[] points, Vector3 centre, Vector3 guess)
        {
            float xx = 0f, xy = 0f, xz = 0f, yy = 0f, yz = 0f, zz = 0f;
            foreach (Vector3 p in points)
            {
                Vector3 d = p - centre;
                xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z;
                yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
            }
            float trace = xx + yy + zz;
            Vector3 v = guess;
            for (int i = 0; i < 64; i++)
            {
                Vector3 next = new Vector3(
                    (trace - xx) * v.x - xy * v.y - xz * v.z,
                    -xy * v.x + (trace - yy) * v.y - yz * v.z,
                    -xz * v.x - yz * v.y + (trace - zz) * v.z);
                if (next.sqrMagnitude < 1e-12f)
                {
                    return guess;
                }
                v = next.normalized;
            }
            return v;
        }

        /// <summary>
        /// A roller's own collider: round like the roller (a capsule along the axle), a little above its bottom. Round, a step or a kerb
        /// it runs into meets the curve and lifts it, where a box's flat face would stop it dead.
        /// </summary>
        internal static void AddRoller(Transform root, string name, Bounds roller, int layer)
        {
            const float clearance = 0.15f;
            float radius = Mathf.Max(0.1f, (Mathf.Min(roller.size.y, roller.size.z) - clearance) * 0.5f);
            GameObject go = new GameObject(name) { layer = layer };
            go.transform.SetParent(root, false);
            CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 0;   // along x: the axle
            capsule.radius = radius;
            capsule.height = Mathf.Max(roller.size.x, radius * 2f);
            capsule.center = new Vector3(roller.center.x, roller.min.y + clearance + radius, roller.center.z);
        }

        internal static GameObject AddBox(Transform root, string name, Vector3 centre, Vector3 size, int layer)
        {
            GameObject go = new GameObject(name) { layer = layer };
            go.transform.SetParent(root, false);
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
            return go;
        }

        /// <summary>A part of the model by name, however deep it sits (the bundle groups them: Car, Chest...); null if there is none.</summary>
        internal static Transform Part(Transform root, string name)
        {
            foreach (Transform child in root)
            {
                if (child.name == name)
                {
                    return child;
                }
            }
            foreach (Transform child in root)
            {
                Transform found = Part(child, name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        // A mesh's bounds in the root's space (the clone sits at the origin, unrotated)
        internal static Bounds LocalBounds(Transform root, Transform part)
        {
            Mesh mesh = part.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null)
            {
                return new Bounds(root.InverseTransformPoint(part.position), Vector3.zero);
            }
            Bounds local = mesh.bounds;
            Bounds result = new Bounds(root.InverseTransformPoint(part.TransformPoint(local.center)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                result.Encapsulate(root.InverseTransformPoint(part.TransformPoint(corner)));
            }
            return result;
        }
    }
}
