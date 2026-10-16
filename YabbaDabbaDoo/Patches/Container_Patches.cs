using HarmonyLib;
using YabbaDabbaDoo.Vehicles;

namespace YabbaDabbaDoo.Patches
{
    /// <summary>
    /// The car's chest can't be opened while someone else drives. Opening a chest hands the whole object to whoever opens it, and the
    /// car is that object: it would take the car from its driver mid-drive (and the driver's keys with it).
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
            if (car == null || !car.enabled || !car.DrivenByOther(player))
            {
                return true;
            }
            player.Message(MessageHud.MessageType.Center, "$msg_inuse");
            __result = true;
            return false;
        }
    }
}
