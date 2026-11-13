using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using static YabbaDabbaDoo.Vehicles.CarPrefab;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// The Flintstone glider as something to wear. The bundle's flintstone_glider is only a model (the glider with its hand and leg grips),
    /// so the item is made from a clone of it at load time: it gets the components of a dropped item, and a copy of the glider under an
    /// attach_Spine2 child, which is what the game puts on the player's back when the item is worn in the shoulder (cape) slot.
    /// Flying with it comes later; the grips are kept in the worn copy for that.
    /// </summary>
    internal static class GliderItem
    {
        internal const string PrefabName = "mm_flintstone_glider";
        private const string ModelName = "flintstone_glider";   // the prefab in the bundle
        private const string WornJoint = "attach_Spine2";       // the game's attach_<bone>: parented to that bone of the player

        private const float Weight = 4f;
        private const float DropSize = 0.5f;   // metres: the longest side of the glider lying on the ground, whatever the model's size

        internal static void Register()
        {
            GameObject source = YabbaDabbaDooMod.ydd.LoadAsset<GameObject>(ModelName);
            if (source == null)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] " + ModelName + " is not in the asset bundle: no glider.");
                return;
            }
            if (ItemManager.Instance.GetItem(PrefabName) != null)
            {
                return;   // (already added)
            }

            // (cloned by hand, as the car is: the bundle's model has another name than the item, but the check is the same)
            GameObject glider = AssetManager.Instance.ClonePrefab(source, PrefabName, Holder());
            if (glider == null || !Prepare(glider))
            {
                return;
            }

            PieceAssets.Init();
            Sprite icon = YabbaDabbaDooMod.ydd.LoadAsset<Sprite>("flintstone_glider") ?? RenderIcon(glider);   // (the bundle's icon; drawn from the model if it has none)
            ItemDrop drop = glider.GetComponent<ItemDrop>();
            if (icon != null && drop != null)
            {
                drop.m_itemData.m_shared.m_icons = new[] { icon };
            }

            ItemManager.Instance.AddItem(new CustomItem(glider, fixReference: false, new ItemConfig
            {
                Name = "$item_mm_flintstone_glider",
                Description = "$item_mm_flintstone_glider_desc",
                CraftingStation = StationName(MainConfig.GliderStation.Value),
                Amount = 1,
                Requirements = MainConfig.ParseCost(MainConfig.GliderCost.Value, MainConfig.DefaultGliderCost)
            }));
        }

        /// <summary>
        /// Puts a glider the game has just put on a player in place: its shoulder markers on the player's shoulder bones, upright and
        /// facing the way the player does. The game puts the attach child at the spine bone, with that bone's turn, so this is done here.
        /// </summary>
        internal static void Align(VisEquipment equipment, GameObject worn)
        {
            Transform mount = worn.transform.Find("mount");
            if (mount == null)
            {
                return;   // (done already)
            }
            GameObject visual = Traverse.Create(equipment).Field("m_visual").GetValue<GameObject>();
            mount.name = "mount_placed";
            if (mount.GetComponent<GliderPose>() == null)
            {
                mount.gameObject.AddComponent<GliderPose>();   // (the player's arms and legs in flight)
            }
            GliderFit.Apply(mount);   // (where it sits on the spine bone it hangs from: it rides that bone, rigidly)

            // The leg strings (each with its ring) and the hand strings, if the model has them as parts of their own, follow the calves
            // and the hands
            Transform gripLeft = mount.Find("leg_grip_left");
            Transform gripRight = mount.Find("leg_grip_right");
            Transform calfLeft = Calf(visual, true);
            Transform calfRight = Calf(visual, false);
            if (calfLeft != null && calfRight != null)
            {
                GliderLeg.Attach(mount, "leg_string_left", gripLeft, calfLeft, calf: true);
                GliderLeg.Attach(mount, "leg_string_right", gripRight, calfRight, calf: true);
            }
            Transform handLeft = Limb(visual, HumanBodyBones.LeftHand, "LeftHand");
            Transform handRight = Limb(visual, HumanBodyBones.RightHand, "RightHand");
            if (handLeft != null && handRight != null)
            {
                GliderLeg.Attach(mount, "hand_string_left", mount.Find("hand_grip_left"), handLeft, calf: false);
                GliderLeg.Attach(mount, "hand_string_right", mount.Find("hand_grip_right"), handRight, calf: false);
            }
        }

        // The middle of a calf: between the knee bone it starts at and the ankle bone it ends at
        internal static Vector3 CalfMiddle(Transform knee) => knee.childCount > 0 ? (knee.position + knee.GetChild(0).position) * 0.5f : knee.position;

        // The knee bone (the calf hangs from it): from the humanoid rig if it is one, else by the bone names the game's player uses
        private static Transform Calf(GameObject visual, bool left) => Limb(visual, left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, left ? "LeftLeg" : "RightLeg");

        internal static Transform Limb(GameObject visual, HumanBodyBones humanoid, string boneName)
        {
            Animator animator = visual.GetComponentInChildren<Animator>();
            Transform bone = animator != null && animator.isHuman ? animator.GetBoneTransform(humanoid) : null;
            return bone != null ? bone : Find(visual.transform, boneName);
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }
            return null;
        }

        private static bool Prepare(GameObject item)
        {
            Transform root = item.transform;
            Transform model = root.Find("glider");
            if (model == null)
            {
                Jotunn.Logger.LogError("[YabbaDabbaDoo] " + ModelName + " needs a child named glider (the model).");
                return false;
            }

            // The worn copy: attach_Spine2 > mount (the offset: the game puts the attach child itself at the bone) > the glider and its grips
            Transform worn = new GameObject(WornJoint).transform;
            worn.SetParent(root, false);
            Transform mount = new GameObject("mount").transform;
            mount.SetParent(worn, false);
            foreach (Transform part in root.Cast<Transform>().Where(t => t != worn).ToList())
            {
                Transform copy = Object.Instantiate(part.gameObject, mount, false).transform;
                copy.name = part.name;
            }

            // What lies on the ground: just the glider, at a size you can pick up (the grips are only for the worn copy)
            foreach (Transform grip in root.Cast<Transform>().Where(t => t.name.EndsWith("_grip_left") || t.name.EndsWith("_grip_right")).ToList())
            {
                Object.DestroyImmediate(grip.gameObject);
            }
            Bounds bounds = MeshBounds(root, model, null);
            float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            Jotunn.Logger.LogInfo("[YabbaDabbaDoo] " + ModelName + " is " + bounds.size.x.ToString("0.00") + " x " + bounds.size.y.ToString("0.00") + " x " + bounds.size.z.ToString("0.00") + " m.");
            if (longest > 0.001f)
            {
                model.localScale *= DropSize / longest;
                model.localPosition -= MeshBounds(root, model, null).center;   // (the glider's middle on the item's origin; the model's parent has no offset)
            }

            int layer = LayerMask.NameToLayer("item");
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t != root && t.gameObject.layer == 10)
                {
                    t.gameObject.layer = layer >= 0 ? layer : 0;   // (the model's own layer is the character one)
                }
            }
            root.gameObject.layer = layer >= 0 ? layer : 0;

            // A dropped item: it falls, lies and is picked up like any other
            ZNetView view = item.GetComponent<ZNetView>() ?? item.AddComponent<ZNetView>();
            view.m_persistent = true;
            view.m_distant = false;

            Bounds drop = MeshBounds(root, root, worn);
            BoxCollider box = item.AddComponent<BoxCollider>();
            box.center = drop.center;
            box.size = new Vector3(Mathf.Max(0.05f, drop.size.x), Mathf.Max(0.05f, drop.size.y), Mathf.Max(0.05f, drop.size.z));
            Rigidbody body = item.GetComponent<Rigidbody>() ?? item.AddComponent<Rigidbody>();
            body.mass = 1f;

            ItemDrop drop2 = item.GetComponent<ItemDrop>() ?? item.AddComponent<ItemDrop>();
            if (drop2.m_itemData == null)
            {
                drop2.m_itemData = new ItemDrop.ItemData();
            }
            if (drop2.m_itemData.m_shared == null)
            {
                drop2.m_itemData.m_shared = new ItemDrop.ItemData.SharedData();   // (a prefab's is saved with it; an added component has none)
            }
            ItemDrop.ItemData.SharedData shared = drop2.m_itemData.m_shared;
            shared.m_name = "$item_mm_flintstone_glider";
            shared.m_description = "$item_mm_flintstone_glider_desc";
            shared.m_itemType = ItemDrop.ItemData.ItemType.Shoulder;   // worn on the back, in the cape's slot
            shared.m_maxStackSize = 1;
            shared.m_maxQuality = 1;
            shared.m_weight = Weight;
            shared.m_value = 0;
            shared.m_teleportable = true;
            shared.m_useDurability = false;
            shared.m_armor = 0f;
            drop2.m_itemData.m_dropPrefab = item;
            return true;
        }

        /// <summary>The icon: the glider as a picture, taken from its model.</summary>
        private static Sprite RenderIcon(GameObject glider)
        {
            try
            {
                return RenderManager.Instance.Render(new RenderManager.RenderRequest(glider)
                {
                    Rotation = Quaternion.Euler(20f, 160f, 0f),
                    FieldOfView = 20f,
                    DistanceMultiplier = 1.1f,
                    UseCache = false
                });
            }
            catch (System.Exception ex)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not draw the glider's icon: " + ex.Message);
                return null;
            }
        }

        // The bounds, in the root's space, of the meshes under a part (not the worn copy: it is the same glider again)
        private static Bounds MeshBounds(Transform root, Transform part, Transform skip)
        {
            Bounds all = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            foreach (MeshFilter filter in part.GetComponentsInChildren<MeshFilter>(true))
            {
                if (skip != null && filter.transform.IsChildOf(skip))
                {
                    continue;
                }
                Bounds one = LocalBounds(root, filter.transform);
                if (first)
                {
                    all = one;
                    first = false;
                }
                else
                {
                    all.Encapsulate(one);
                }
            }
            return all;
        }
    }

    /// <summary>When the game dresses a player in the glider, put it in place (see GliderItem.Align).</summary>
    [HarmonyPatch(typeof(VisEquipment), "SetShoulderEquipped")]
    internal static class GliderWornPatch
    {
        private static void Postfix(VisEquipment __instance, int hash)
        {
            if (hash != GliderItem.PrefabName.GetStableHashCode())
            {
                return;
            }
            List<GameObject> worn = Traverse.Create(__instance).Field("m_shoulderItemInstances").GetValue<List<GameObject>>();
            if (worn == null)
            {
                return;
            }
            foreach (GameObject instance in worn)
            {
                if (instance != null)
                {
                    GliderItem.Align(__instance, instance);
                }
            }
        }
    }
}

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// A leg or hand string on a worn glider (the leg's with its ring): a part of the model that hangs from the frame down to the grip
    /// marker, where the ring or the hold is. Each frame it is turned, and stretched, about the end tied to the frame, so that end stays
    /// around the calf or in the hand.
    /// The tied end is worked out from the part's size and the marker (the part's own pivot can be anywhere), as the far end of the part
    /// from the ring.
    /// </summary>
    internal class GliderLeg : MonoBehaviour
    {
        private Transform m_rope, m_bone;
        private bool m_calf;                // the bone is a knee (the ring goes to the middle of the calf), else a hand
        private Vector3 m_anchor;          // the tied end, in the rope's parent's space
        private Vector3 m_restDirection;   // from the tied end to the ring, in the same space
        private float m_restLength;        // in the same space
        private Vector3 m_restPosition, m_restScale;
        private Quaternion m_restRotation;

        internal static void Attach(Transform mount, string ropeName, Transform grip, Transform bone, bool calf)
        {
            Transform rope = null;
            foreach (Transform t in mount.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == ropeName)
                {
                    rope = t;
                    break;
                }
            }
            if (rope == null || grip == null || rope.parent == null)
            {
                return;
            }
            Renderer[] renderers = rope.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return;
            }
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers)
            {
                bounds.Encapsulate(r.bounds);
            }
            Vector3 toCentre = bounds.center - grip.position;
            if (toCentre.sqrMagnitude < 1e-6f)
            {
                return;   // (the ring is in the middle of the part: no way to tell which end is tied)
            }
            Vector3 direction = toCentre.normalized;
            float reach = Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.y) * bounds.extents.y + Mathf.Abs(direction.z) * bounds.extents.z;
            Vector3 anchor = bounds.center + direction * reach;   // (where the part ends, on the far side of the ring)

            Transform parent = rope.parent;
            GliderLeg leg = rope.gameObject.AddComponent<GliderLeg>();
            leg.m_rope = rope;
            leg.m_bone = bone;
            leg.m_calf = calf;
            leg.m_anchor = parent.InverseTransformPoint(anchor);
            Vector3 along = parent.InverseTransformPoint(grip.position) - leg.m_anchor;
            leg.m_restLength = along.magnitude;
            leg.m_restDirection = along.normalized;
            leg.m_restPosition = rope.localPosition;
            leg.m_restRotation = rope.localRotation;
            leg.m_restScale = rope.localScale;
            Jotunn.Logger.LogInfo("[YabbaDabbaDoo] " + ropeName + " is tied at " + leg.m_anchor.ToString("0.00") + ", its ring " + leg.m_restLength.ToString("0.00") + " m away.");
        }

        // A hand bone is the wrist: the hold is out along the hand from there (the way the forearm points), around the palm
        private const float PalmReach = 0.08f;   // metres

        private static Vector3 Palm(Transform hand)
        {
            if (hand.parent == null)
            {
                return hand.position;
            }
            Vector3 along = hand.position - hand.parent.position;
            return along.sqrMagnitude > 1e-8f ? hand.position + along.normalized * PalmReach : hand.position;
        }

        private void LateUpdate()
        {
            if (m_rope == null || m_bone == null)
            {
                return;
            }
            Transform parent = m_rope.parent;
            Vector3 anchor = parent.TransformPoint(m_anchor);
            Vector3 to = (m_calf ? GliderItem.CalfMiddle(m_bone) : Palm(m_bone)) - anchor;
            float length = to.magnitude;
            if (length < 0.01f || m_restLength < 1e-4f)
            {
                return;
            }
            float stretch = length / (m_restLength * parent.lossyScale.x);
            Quaternion turn = Quaternion.FromToRotation(parent.TransformDirection(m_restDirection), to);
            Vector3 restPosition = parent.TransformPoint(m_restPosition);
            m_rope.SetPositionAndRotation(anchor + turn * ((restPosition - anchor) * stretch), turn * parent.rotation * m_restRotation);
            m_rope.localScale = m_restScale * stretch;
        }
    }
}
