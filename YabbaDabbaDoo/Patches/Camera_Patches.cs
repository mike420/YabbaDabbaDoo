using HarmonyLib;
using UnityEngine;
using YabbaDabbaDoo.Vehicles;

namespace YabbaDabbaDoo.Patches
{
    /// <summary>
    /// The game's camera tilt (on in its settings) tilts the camera with the player's model while they sit on something, and the bike
    /// leans its rider into the turns. With Lean Camera On Bike off, the camera is kept level on the bike instead: the same smoothing as
    /// the game's, aimed at straight up, so getting on and off eases in and out as it always did.
    /// </summary>
    [HarmonyPatch(typeof(GameCamera), "ApplyCameraTilt")]
    internal static class GameCamera_ApplyCameraTilt_Patch
    {
        private static readonly AccessTools.FieldRef<GameCamera, Vector3> SmoothedUp = AccessTools.FieldRefAccess<GameCamera, Vector3>("m_smoothedCameraUp");
        private static readonly AccessTools.FieldRef<GameCamera, Vector3> SmoothedUpVel = AccessTools.FieldRefAccess<GameCamera, Vector3>("m_smoothedCameraUpVel");
        private static readonly AccessTools.FieldRef<GameCamera, float> Distance = AccessTools.FieldRefAccess<GameCamera, float>("m_distance");

        private static bool Prefix(GameCamera __instance, Player player, float dt, ref Quaternion rot)
        {
            if (MainConfig.bikeCameraLean.Value || player == null || player.InIntro() || player.GetStandingOnShip() != null)
            {
                return true;
            }
            FlintstoneCar car = FlintstoneCar.SatIn(player);
            if (car == null || car.m_leanPivot == null)
            {
                return true;   // (not on a bike: the game's own)
            }
            float f = Mathf.Clamp01((Distance(__instance) - __instance.m_minDistance) / (__instance.m_maxDistanceBoat - __instance.m_minDistance));
            float smoothTime = Mathf.Lerp(__instance.m_tiltSmoothnessShipMin, __instance.m_tiltSmoothnessShipMax, f * f);
            SmoothedUp(__instance) = Vector3.SmoothDamp(SmoothedUp(__instance), Vector3.up, ref SmoothedUpVel(__instance), smoothTime, 99f, dt);
            rot = Quaternion.LookRotation(player.m_eye.transform.forward, SmoothedUp(__instance));
            return false;
        }
    }
}
