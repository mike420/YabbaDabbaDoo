using HarmonyLib;
using YabbaDabbaDoo.Vehicles;

namespace YabbaDabbaDoo.Patches
{
    /// <summary>
    /// The car's chest can't be opened while someone else drives. Opening a chest hands the whole object to whoever opens it, and the
    /// car is that object: it would take the car from its driver mid-drive (and the driver's keys with it). The same for the airship
    /// while someone else flies it.
    /// </summary>
    [HarmonyPatch(typeof(Container), nameof(Container.Interact))]
    internal static class Container_Interact_Patch
    {
        private static bool Prefix(Container __instance, Humanoid character, bool hold, ref bool __result)
        {
            if (hold || !(character is Player player))
            {
                return true;
            }
            FlintstoneCar car = __instance.GetComponentInParent<FlintstoneCar>();
            FlintstoneAirship airship = car == null ? __instance.GetComponentInParent<FlintstoneAirship>() : null;
            bool takenByOther = car != null ? car.enabled && car.DrivenByOther(player) : airship != null && airship.enabled && airship.PilotedByOther(player);
            if (!takenByOther)
            {
                return true;
            }
            player.Message(MessageHud.MessageType.Center, "$msg_inuse");
            __result = true;
            return false;
        }
    }

    /// <summary>A car's chest made the size its settings give, before its inventory is made from it.</summary>
    [HarmonyPatch(typeof(Container), nameof(Container.Awake))]
    internal static class Container_Awake_Patch
    {
        private static void Prefix(Container __instance)
        {
            VehicleSettings settings = ChestSize.SettingsOf(__instance);
            if (settings != null)
            {
                __instance.m_width = settings.ChestWidth.Value;
                __instance.m_height = settings.ChestHeight.Value;
            }
        }
    }

    /// <summary>
    /// A car's chest loaded wide enough for anything saved in it (the game drops what lies in a column the chest no longer has), then
    /// fitted back to its size with nothing lost (see ChestSize).
    /// </summary>
    [HarmonyPatch(typeof(Container), nameof(Container.Load))]
    internal static class Container_Load_Patch
    {
        // (__state: the width it had before, or -1 when it is not a car's chest. Load is called every second and mostly finds nothing new.)
        private static void Prefix(Container __instance, out int __state)
        {
            Inventory inventory = __instance.GetInventory();
            __state = inventory != null && ChestSize.SettingsOf(__instance) != null ? inventory.m_width : -1;
            if (__state >= 0)
            {
                inventory.m_width = System.Math.Max(inventory.m_width, ChestSize.LoadWidth);
            }
        }

        private static void Postfix(Container __instance, bool __result, int __state)
        {
            if (__state < 0)
            {
                return;
            }
            Inventory inventory = __instance.GetInventory();
            inventory.m_width = __state;   // (as it was, in case nothing loaded)
            // Fitted when it loaded, and while it has rows beyond its size, once no one here has it open (what was taken out
            // makes room in the rows it should have)
            if (__result || (inventory.m_height > __instance.m_height && !__instance.IsInUse()))
            {
                ChestSize.Fit(__instance, inventory);
            }
        }
    }
}
