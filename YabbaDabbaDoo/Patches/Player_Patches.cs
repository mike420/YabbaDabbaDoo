using HarmonyLib;
using UnityEngine;
using YabbaDabbaDoo.Vehicles;

namespace YabbaDabbaDoo.Patches
{
    /// <summary>
    /// Getting out of a car seat, however it happens: the game would stand the player where the seat is (inside the car, through its
    /// roof). The car puts them down beside it instead. The airship's seats (the pilot's and the passengers'): stood on its deck beside
    /// the seat, not inside the bench.
    /// </summary>
    [HarmonyPatch(typeof(Player), nameof(Player.AttachStop))]
    internal static class Player_AttachStop_Patch
    {
        private static readonly AccessTools.FieldRef<Player, Transform> AttachPoint = AccessTools.FieldRefAccess<Player, Transform>("m_attachPoint");
        private static readonly AccessTools.FieldRef<Player, bool> Attached = AccessTools.FieldRefAccess<Player, bool>("m_attached");

        private static void Prefix(Player __instance, out Transform __state)
        {
            __state = null;
            if (__instance == Player.m_localPlayer && Attached(__instance))
            {
                Transform attach = AttachPoint(__instance);
                if (attach != null && (attach.GetComponentInParent<FlintstoneCar>() != null || attach.GetComponentInParent<FlintstoneAirship>() != null))
                {
                    __state = attach;
                }
            }
        }

        private static void Postfix(Player __instance, Transform __state)
        {
            if (__state == null || Attached(__instance))
            {
                return;
            }
            FlintstoneCar car = __state.GetComponentInParent<FlintstoneCar>();
            if (car != null)
            {
                car.PlaceOutside(__instance, __state);
                return;
            }
            FlintstoneAirship airship = __state.GetComponentInParent<FlintstoneAirship>();
            if (airship != null)
            {
                airship.PlaceOnDeck(__instance, __state);
            }
        }
    }

    /// <summary>
    /// Quitting the game (or the game saving) while gliding: they would come back in the sky and fall. They are remembered on the ground
    /// below, or on the nearest land if that is the sea.
    /// Quitting the game (or the game saving) while sat in a car: the game remembers where the player is, which is the seat, and they
    /// would come back standing on it, through the roof. They are remembered beside the car instead, where they would have got out.
    /// Quitting while flying the airship: it comes down by itself without them, so they are remembered on the ground below.
    /// </summary>
    [HarmonyPatch(typeof(PlayerProfile), nameof(PlayerProfile.SaveLogoutPoint))]
    internal static class PlayerProfile_SaveLogoutPoint_Patch
    {
        private static void Postfix(PlayerProfile __instance)
        {
            Player player = Player.m_localPlayer;
            if (player == null || player.IsDead() || player.InIntro())
            {
                return;
            }
            // (in a car: beside it; gliding, or flying the airship: on the ground)
            Vector3? spot = FlintstoneCar.SatIn(player)?.LogoutSpot(player) ?? GliderFlight.LogoutSpot(player) ?? FlintstoneAirship.LogoutSpot(player);
            if (spot.HasValue)
            {
                __instance.SetLogoutPoint(spot.Value);
            }
        }
    }
}
