using HarmonyLib;
using YabbaDabbaDoo.Vehicles;

namespace YabbaDabbaDoo.Patches
{
    /// <summary>The hammer can't take the car (or the airship) apart with someone sitting in it.</summary>
    [HarmonyPatch(typeof(Piece), nameof(Piece.CanBeRemoved))]
    internal static class Piece_CanBeRemoved_Patch
    {
        private static void Postfix(Piece __instance, ref bool __result)
        {
            if (!__result)
            {
                return;
            }
            FlintstoneCar car = __instance.GetComponent<FlintstoneCar>();
            if (car != null && car.enabled && car.Occupied())
            {
                __result = false;
            }
            FlintstoneAirship airship = __instance.GetComponent<FlintstoneAirship>();
            if (airship != null && airship.enabled && airship.Occupied())
            {
                __result = false;
            }
        }
    }
}
